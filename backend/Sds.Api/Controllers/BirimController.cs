using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

public record BirimSinavi(int Id, string Tur, string Format, string Durum, int? Giren, int? Toplam, decimal? Ortalama, decimal? BasariOrani);

public record BirimDersi(
    int Id, string Kod, string Ad, string Donem, int Sinif, string OgretimTuru, List<string> Egitmenler,
    List<BirimSinavi> Sinavlar, bool DonemDegerlendirmeAcik);

public record BirimBolumu(int Id, string Ad, string Fakulte, string? Baskan, List<BirimDersi> Dersler);

public record BirimOzeti(
    string Kapsam, string Rol, string AkademikYil, List<string> Yillar,
    int DersSayisi, int TamamlananSinav, int DevamEdenSinav, List<BirimBolumu> Bolumler);

/// <summary>
/// Birim panosu: bölüm başkanı kendi bölümünün, dekanlık fakültesindeki tüm bölümlerin derslerini ve sınav sonuçlarını
/// salt okunur görür. Not girme ve değiştirme yalnızca dersin eğitmenine aittir.
/// </summary>
[ApiController]
[Route("api/birim")]
[Authorize(Policy = Yetki.Birim)]
public class BirimController(SdsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BirimOzeti>> Getir([FromQuery] string? akademikYil)
    {
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum).ThenInclude(b => b!.Fakulte).Include(x => x.Fakulte)
            .FirstAsync(x => x.Id == User.KullaniciId());

        // Kapsamdaki bölümler: bölüm başkanı için kendi bölümü, dekanlık için fakültenin tüm bölümleri
        var bolumSorgusu = k.Rol == KullaniciRolu.Dekanlik
            ? db.Bolumler.Where(b => b.FakulteId == k.FakulteId)
            : db.Bolumler.Where(b => b.Id == k.BolumId);
        var bolumler = await bolumSorgusu.AsNoTracking().Include(b => b.Fakulte).OrderBy(b => b.Ad).ToListAsync();
        if (bolumler.Count == 0)
            return BadRequest(new { mesaj = "Hesabınız bir bölüme veya fakülteye bağlı değil. Sistem yöneticisine başvurun." });
        var bolumIdleri = bolumler.Select(b => b.Id).ToList();

        var guncel = await db.AkademikDonemler.Where(d => d.Guncel).Select(d => d.AkademikYil).FirstOrDefaultAsync()
                     ?? AkademikTakvim.AkademikYil(DateTime.Now);
        var yil = akademikYil ?? guncel;
        var yillar = await db.Dersler.Where(d => bolumIdleri.Contains(d.BolumId)).Select(d => d.AkademikYil)
            .Union(db.AkademikDonemler.Select(d => d.AkademikYil)).Distinct().ToListAsync();
        if (!yillar.Contains(guncel)) yillar.Add(guncel);

        var dersler = await db.Dersler.AsNoTracking()
            .Where(d => bolumIdleri.Contains(d.BolumId) && d.AkademikYil == yil)
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici)
            .Include(d => d.Sinavlar)
            .Include(d => d.Bilesenler)
            .OrderBy(d => d.Donem).ThenBy(d => d.Sinif).ThenBy(d => d.Kod)
            .ToListAsync();
        var baskanlar = await db.Kullanicilar.AsNoTracking()
            .Where(x => x.Rol == KullaniciRolu.BolumBaskani && x.Aktif && x.BolumId != null && bolumIdleri.Contains(x.BolumId.Value))
            .ToListAsync();

        var satirlar = new Dictionary<int, BirimDersi>();
        foreach (var d in dersler)
        {
            var sinavlar = new List<BirimSinavi>();
            foreach (var s in d.Sinavlar.OrderBy(x => x.Tur))
            {
                // Özet istatistik yalnızca tamamlanmış sınavlarda gösterilir
                SinavAnaliziYaniti? a = s.Durum == SinavDurumu.Tamamlandi ? await SinavAnalizServisi.HesaplaAsync(db, s) : null;
                sinavlar.Add(new BirimSinavi(s.Id, s.Tur.ToString(), s.Format.ToString(), s.Durum.ToString(),
                    a?.Ozet.Giren, a?.Ozet.Toplam, a?.Ozet.Ortalama, a?.BasariOrani));
            }
            satirlar[d.Id] = new BirimDersi(d.Id, d.Kod, d.Ad, d.Donem.ToString(), d.Sinif, d.OgretimTuru.ToString(),
                d.Egitmenler.Select(e => e.Kullanici.TamAd).OrderBy(x => x).ToList(), sinavlar,
                DerslerController.DonemDegerlendirmeAcikMi(d.Sinavlar, d.Bilesenler));
        }

        var kapsam = k.Rol == KullaniciRolu.Dekanlik ? k.Fakulte!.Ad : $"{k.Bolum!.Ad} Bölümü";
        var tumSinavlar = dersler.SelectMany(d => d.Sinavlar).ToList();
        return new BirimOzeti(kapsam, k.Rol.ToString(), yil, yillar.OrderDescending().ToList(), dersler.Count,
            tumSinavlar.Count(s => s.Durum == SinavDurumu.Tamamlandi), tumSinavlar.Count(s => s.Durum != SinavDurumu.Tamamlandi),
            bolumler.Select(b => new BirimBolumu(b.Id, b.Ad, b.Fakulte.Ad, baskanlar.FirstOrDefault(x => x.BolumId == b.Id)?.TamAd,
                dersler.Where(d => d.BolumId == b.Id).Select(d => satirlar[d.Id]).ToList())).ToList());
    }
    /// <summary>
    /// Bölüm / fakülte raporu ve değerlendirmelerin tamamlanma takibi. Dekanlık bolumId ile tek bölümü seçebilir; bölüm başkanı
    /// yalnızca kendi bölümünü görür. donem: Guz, Bahar veya boş (ikisi).
    /// </summary>
    [HttpGet("rapor")]
    public async Task<ActionResult<BirimRaporu>> Rapor([FromQuery] string? akademikYil, [FromQuery] string? donem, [FromQuery] int? bolumId)
    {
        var (k, kapsam) = await BirimRaporServisi.KapsamAsync(db, User.KullaniciId());
        if (kapsam.Count == 0) return BadRequest(new { mesaj = BirimRaporServisi.KapsamHatasi });
        if (bolumId is not null && kapsam.All(b => b.Id != bolumId)) return NotFound(new { mesaj = "Bölüm bulunamadı veya bu bölüme erişim yetkiniz yok." });
        Donem? d = null;
        if (!string.IsNullOrEmpty(donem))
        {
            if (!Enum.TryParse<Donem>(donem, true, out var dd)) return BadRequest(new { mesaj = "Dönem Guz veya Bahar olmalıdır." });
            d = dd;
        }
        return await BirimRaporServisi.HesaplaAsync(db, k, kapsam, akademikYil, d, bolumId);
    }

    /// <summary>Bölüm / fakülte raporu (PDF, Word veya Excel; varsayılan PDF). Ekrandaki raporla aynı veriden üretilir.</summary>
    [HttpGet("rapor/indir")]
    public async Task<IActionResult> RaporIndir([FromQuery] string? akademikYil, [FromQuery] string? donem, [FromQuery] int? bolumId, [FromQuery] string? bicim)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sonuc = await Rapor(akademikYil, donem, bolumId);
        if (sonuc.Value is not { } r) return sonuc.Result!;
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporIcerikleri.Birim(r), b);
        return File(icerik, mime, ad);
    }
}

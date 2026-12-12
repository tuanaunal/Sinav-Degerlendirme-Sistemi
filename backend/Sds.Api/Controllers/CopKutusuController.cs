using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

/// <summary>Çöp kutusundaki ders veya sınav. Engel: geri almayı engelleyen durum (ör. aynı ders yeniden açılmış); yoksa null.
/// KaliciSilebilir: kalıcı silme geri alınamadığı için yalnızca dersin sorumlusuna açıktır.</summary>
public record CopOgesi(string Tur, int Id, int DersId, string DersKodu, string DersAdi, string Donem, string? Sinav, DateTime SilinmeTarihi,
    string? SilenAdi, int KalanGun, string? Engel, bool KaliciSilebilir = true);

/// <summary>
/// Çöp kutusu (işlem geri alma). Silinen dersi yalnızca sorumlusu, silinen sınavı dersin ekibi (sorumlu ve yardımcılar) görür ve
/// geri alır. Kalıcı silme yalnızca dersin sorumlu öğretim elemanına açıktır.
/// </summary>
[ApiController]
[Authorize]
[Route("api/cop-kutusu")]
public class CopKutusuController(SdsDbContext db, IConfiguration ayar) : ControllerBase
{
    [HttpGet]
    public async Task<List<CopOgesi>> Listele()
    {
        var kullanici = User.KullaniciId();
        var gun = CopKutusu.SaklamaGun(ayar);
        var dersSorgusu = db.Dersler.IgnoreQueryFilters().Include(d => d.AkademikDonem).AsNoTracking()
            .Where(d => d.Egitmenler.Any(e => e.KullaniciId == kullanici && e.Gorev == EgitmenGorevi.Sorumlu));

        var silinenDersler = await dersSorgusu.Where(d => d.SilinmeTarihi != null).ToListAsync();
        var silinenSinavlar = await db.Sinavlar.IgnoreQueryFilters().AsNoTracking().Include(s => s.Ders).ThenInclude(d => d.AkademikDonem)
            .Where(s => s.SilinmeTarihi != null && s.Ders.SilinmeTarihi == null
                        && s.Ders.Egitmenler.Any(e => e.KullaniciId == kullanici))
            .ToListAsync();
        var sorumluDersler = await db.DersEgitmenleri.Where(e => e.KullaniciId == kullanici && e.Gorev == EgitmenGorevi.Sorumlu)
            .Select(e => e.DersId).ToListAsync();

        var liste = new List<CopOgesi>();
        foreach (var d in silinenDersler)
            liste.Add(new CopOgesi("Ders", d.Id, d.Id, d.Kod, d.Ad, KuralServisi.DonemAdi(d.AkademikYil, d.Donem), null, d.SilinmeTarihi!.Value, d.SilenAdi,
                KalanGun(d.SilinmeTarihi.Value, gun), await DersEngeliAsync(d)));
        foreach (var s in silinenSinavlar)
            liste.Add(new CopOgesi("Sinav", s.Id, s.DersId, s.Ders.Kod, s.Ders.Ad, KuralServisi.DonemAdi(s.Ders.AkademikYil, s.Ders.Donem),
                DonemAnalizServisi.SinavAdi(s), s.SilinmeTarihi!.Value, s.SilenAdi, KalanGun(s.SilinmeTarihi.Value, gun), await SinavEngeliAsync(s),
                sorumluDersler.Contains(s.DersId)));
        return liste.OrderByDescending(x => x.SilinmeTarihi).ToList();
    }

    [HttpPost("dersler/{id:int}/geri-al")]
    [Islem(IslemKategorisi.Ders, "Ders çöp kutusundan geri alındı", IslemHedefi.Ders)]
    public async Task<IActionResult> DersGeriAl(int id)
    {
        var d = await db.Dersler.IgnoreQueryFilters().Include(x => x.AkademikDonem).FirstOrDefaultAsync(x => x.Id == id && x.SilinmeTarihi != null);
        if (d is null || !await YetkiliMiAsync(d.Id)) return NotFound(new { mesaj = "Çöp kutusunda böyle bir ders yok." });
        if (await DersEngeliAsync(d) is { } engel) return Conflict(new { mesaj = engel });
        d.SilinmeTarihi = null;
        d.SilenAdi = null;
        await db.SaveChangesAsync();
        return Ok(new { mesaj = $"{d.Kod} {d.Ad} geri alındı." });
    }

    [HttpPost("sinavlar/{id:int}/geri-al")]
    [Islem(IslemKategorisi.Sinav, "Sınav çöp kutusundan geri alındı", IslemHedefi.Sinav)]
    public async Task<IActionResult> SinavGeriAl(int id)
    {
        var s = await db.Sinavlar.IgnoreQueryFilters().Include(x => x.Ders).ThenInclude(d => d.AkademikDonem)
            .FirstOrDefaultAsync(x => x.Id == id && x.SilinmeTarihi != null);
        if (s is null || !await db.EgitmenMiAsync(s.DersId, User.KullaniciId())) return NotFound(new { mesaj = "Çöp kutusunda böyle bir sınav yok." });
        if (await SinavEngeliAsync(s) is { } engel) return Conflict(new { mesaj = engel });
        s.SilinmeTarihi = null;
        s.SilenAdi = null;
        await db.SaveChangesAsync();
        return Ok(new { mesaj = $"{s.Ders.Kod} {DonemAnalizServisi.SinavAdi(s)} sınavı geri alındı." });
    }

    /// <summary>Kaydı saklama süresini beklemeden kalıcı olarak siler (geri alınamaz).</summary>
    [HttpDelete("{tur}/{id:int}")]
    [Islem(IslemKategorisi.Ders, "Çöp kutusundaki kayıt kalıcı olarak silindi")]
    public async Task<IActionResult> KaliciSil(string tur, int id)
    {
        if (tur == "dersler")
        {
            var d = await db.Dersler.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id && x.SilinmeTarihi != null);
            if (d is null || !await YetkiliMiAsync(d.Id)) return NotFound(new { mesaj = "Çöp kutusunda böyle bir ders yok." });
            HttpContext.IslemHedefAdi($"{d.Kod} {d.Ad} ({d.AkademikYil})");
            await CopKutusu.DersKaliciSilAsync(db, id);
        }
        else if (tur == "sinavlar")
        {
            var s = await db.Sinavlar.IgnoreQueryFilters().Include(x => x.Ders).FirstOrDefaultAsync(x => x.Id == id && x.SilinmeTarihi != null);
            if (s is null || !await db.EgitmenMiAsync(s.DersId, User.KullaniciId())) return NotFound(new { mesaj = "Çöp kutusunda böyle bir sınav yok." });
            if (!await YetkiliMiAsync(s.DersId)) return StatusCode(403, new { mesaj = BirimErisimi.SorumluHatasi });
            HttpContext.IslemHedefAdi($"{s.Ders.Kod} {s.Ders.Ad} / {DonemAnalizServisi.SinavAdi(s)}");
            await CopKutusu.SinavKaliciSilAsync(db, id);
        }
        else return NotFound(new { mesaj = "Tür dersler veya sinavlar olmalıdır." });
        return NoContent();
    }

    private static int KalanGun(DateTime silinme, int gun) => Math.Max(0, (int)Math.Ceiling((silinme.AddDays(gun) - DateTime.UtcNow).TotalDays));

    private async Task<bool> YetkiliMiAsync(int dersId) =>
        await db.DersEgitmenleri.AnyAsync(e => e.DersId == dersId && e.KullaniciId == User.KullaniciId() && e.Gorev == EgitmenGorevi.Sorumlu);

    private static bool Arsivde(Ders d) => d.AkademikDonem?.Durum == DonemDurumu.Arsiv;

    private async Task<string?> DersEngeliAsync(Ders d)
    {
        if (Arsivde(d)) return "Dersin dönemi arşivlendiği için geri alınamaz.";
        if (await db.Dersler.AnyAsync(x => x.Kod == d.Kod && x.AkademikYil == d.AkademikYil && x.Donem == d.Donem && x.OgretimTuru == d.OgretimTuru))
            return "Aynı ders bu dönem için yeniden açılmış; önce o dersi silin.";
        return null;
    }

    private async Task<string?> SinavEngeliAsync(Sinav s)
    {
        if (Arsivde(s.Ders)) return "Dersin dönemi arşivlendiği için geri alınamaz.";
        if (s.Tur == SinavTuru.Bilesen)
        {
            if (s.BilesenId is not { } bid || !await db.DegerlendirmeBilesenleri.AnyAsync(b => b.Id == bid))
                return $"{DonemAnalizServisi.SinavAdi(s)} bileşeni değerlendirme planından çıkarılmış; sınav geri alınamaz.";
            if (await db.Sinavlar.AnyAsync(x => x.BilesenId == bid))
                return $"{DonemAnalizServisi.SinavAdi(s)} için yeni bir sınav girilmiş; önce onu silin.";
            if (await db.BilesenNotlari.AnyAsync(n => n.BilesenId == bid))
                return $"{DonemAnalizServisi.SinavAdi(s)} için Excel'den not girilmiş; önce o notları silin.";
            return null;
        }
        if (await db.Sinavlar.AnyAsync(x => x.DersId == s.DersId && x.Tur == s.Tur && x.BilesenId == null))
            return $"Derste yeni bir {DonemAnalizServisi.SinavAdi(s)} sınavı girilmiş; önce onu silin.";
        return null;
    }
}

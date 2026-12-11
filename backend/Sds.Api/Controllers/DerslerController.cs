using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

/// <summary>Yol: adres anahtarı ("vize" veya "bilesen-12"); Ad: görünen ad; BilesenId: bileşen sınavında plan bileşeni.</summary>
public record SinavOzeti(int Id, string Tur, string Format, string Durum, int TamamlananAdim, DateTime GuncellemeTarihi,
    string Yol = "", string Ad = "", int? BilesenId = null, string RaporDurumu = "Taslak");

/// <summary>Gorevim: kullanıcının bu dersteki görevi ("Sorumlu" / "Yardimci"); dersin eğitmeni değilse null.</summary>
public record DersKarti(
    int Id, string Kod, string Ad, string AkademikYil, string Donem, string OgretimTuru, int Sinif,
    List<string> Egitmenler, List<SinavOzeti> Sinavlar, string Bolum = "", string Fakulte = "", string? Gorevim = null, string DonemDurumu = "Acik");

public record DersEgitmeni(int Id, string TamAd, string Gorev);
public record YardimciAtama(List<int> KullaniciIdleri);
public record YardimciAdayi(int Id, string TamAd, string? Bolum);

public record DersDetayi(
    int Id, string Kod, string Ad, string AkademikYil, string Donem, string OgretimTuru, int Sinif,
    List<string> Egitmenler, List<SinavOzeti> Sinavlar, bool DonemDegerlendirmeAcik, string Bolum = "", string Fakulte = "",
    bool Duzenleyebilir = true, string? Gorevim = null, List<DersEgitmeni>? Ekip = null, string DonemDurumu = "Acik",
    string DonemRaporDurumu = "Taslak");

/// <summary>BolumId verilmezse dersi açan öğretim elemanının bölümü kullanılır.</summary>
public record YeniDers(string Kod, string Ad, string AkademikYil, Donem Donem, OgretimTuru OgretimTuru, int Sinif, int? BolumId = null);

public record AkademikYillar(string Guncel, List<string> Yillar);

/// <summary>
/// Öğretim üyesinin ders panosu ve ders detayı. Bir öğretim üyesi yalnızca eğitmen olarak atandığı derslere erişir.
/// </summary>
[ApiController]
[Route("api/dersler")]
[Authorize(Policy = Yetki.Okuyucu)]
public class DerslerController(SdsDbContext db) : ControllerBase
{
    /// <summary>Panodaki akademik yıl seçimi: yöneticinin tanımladığı dönemlerin yılları + öğretim üyesinin dersi olan yıllar.</summary>
    [HttpGet("akademik-yillar")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    public async Task<AkademikYillar> Yillar()
    {
        var guncel = await GuncelYil();
        var yillar = await db.DersEgitmenleri
            .Where(e => e.KullaniciId == User.KullaniciId())
            .Select(e => e.Ders.AkademikYil)
            .Union(db.AkademikDonemler.Select(d => d.AkademikYil))
            .Distinct()
            .ToListAsync();
        if (!yillar.Contains(guncel)) yillar.Add(guncel);
        return new AkademikYillar(guncel, yillar.OrderDescending().ToList());
    }

    /// <summary>Yöneticinin "güncel" işaretlediği dönemin yılı; tanımlı değilse bugünün akademik yılı.</summary>
    private async Task<string> GuncelYil() =>
        await db.AkademikDonemler.Where(d => d.Guncel).Select(d => d.AkademikYil).FirstOrDefaultAsync()
        ?? AkademikTakvim.AkademikYil(DateTime.Now);

    [HttpGet]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    public async Task<List<DersKarti>> Listele([FromQuery] string? akademikYil)
    {
        var yil = akademikYil ?? await GuncelYil();
        var dersler = await DerslerimSorgusu()
            .Where(d => d.AkademikYil == yil)
            .Include(d => d.Bolum).ThenInclude(b => b.Fakulte)
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici)
            .Include(d => d.Sinavlar)
            .Include(d => d.AkademikDonem)
            .OrderBy(d => d.Donem).ThenBy(d => d.Sinif).ThenBy(d => d.Ad)
            .ToListAsync();

        return dersler.Select(d => new DersKarti(
            d.Id, d.Kod, d.Ad, d.AkademikYil, d.Donem.ToString(), d.OgretimTuru.ToString(), d.Sinif,
            Egitmenler(d), Sinavlar(d), d.Bolum.Ad, d.Bolum.Fakulte.Ad, Gorevim(d), (d.AkademikDonem?.Durum ?? Domain.DonemDurumu.Acik).ToString())).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DersDetayi>> Detay(int id)
    {
        // Ders detayını eğitmen, bölüm başkanı ve dekanlık görür; düzenleme yalnızca eğitmene açıktır
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        var d = await gorulebilir
            .Include(x => x.Bolum).ThenInclude(b => b.Fakulte)
            .Include(x => x.Egitmenler).ThenInclude(e => e.Kullanici)
            .Include(x => x.Sinavlar)
            .Include(x => x.Bilesenler)
            .Include(x => x.AkademikDonem)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (d is null) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });

        // Arşivdeki dönemin dersi kimse tarafından düzenlenemez (salt okunur)
        return new DersDetayi(
            d.Id, d.Kod, d.Ad, d.AkademikYil, d.Donem.ToString(), d.OgretimTuru.ToString(), d.Sinif,
            Egitmenler(d), Sinavlar(d), DonemDegerlendirmeAcikMi(d.Sinavlar, d.Bilesenler), d.Bolum.Ad, d.Bolum.Fakulte.Ad,
            d.AkademikDonem?.Durum != Domain.DonemDurumu.Arsiv && d.Egitmenler.Any(e => e.KullaniciId == User.KullaniciId()), Gorevim(d),
            d.Egitmenler.OrderBy(e => e.Gorev).ThenBy(e => e.Kullanici.Ad)
                .Select(e => new DersEgitmeni(e.KullaniciId, e.Kullanici.TamAd, e.Gorev.ToString())).ToList(), (d.AkademikDonem?.Durum ?? Domain.DonemDurumu.Acik).ToString(),
            d.DonemRaporDurumu.ToString());
    }

    /// <summary>"Yeni Ders Ekle": dersi oluşturan öğretim üyesi otomatik olarak eğitmeni olur.</summary>
    [HttpPost]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Ders oluşturuldu")]
    public async Task<ActionResult<DersKarti>> Ekle(YeniDers istek)
    {
        // Dekan ders verebilir ama ders açmaz: dersler bölümde (Bologna aktarımı veya öğretim elemanı) açılır, dekan ekibe atanır
        if (User.IsInRole(nameof(KullaniciRolu.Dekanlik)))
            return StatusCode(403, new { mesaj = "Dekanlık ders açamaz; dersler bölümden açılır ve bölüm başkanı ders ekibine atar." });
        var kod = (istek.Kod ?? "").Trim().ToUpperInvariant();
        var ad = (istek.Ad ?? "").Trim();
        if (kod.Length is < 2 or > 20 || !kod.All(char.IsLetterOrDigit))
            return BadRequest(new { mesaj = "Ders kodu 2-20 karakter olmalı ve yalnızca harf/rakam içermelidir." });
        if (ad.Length is < 2 or > 150)
            return BadRequest(new { mesaj = "Ders adı 2-150 karakter olmalıdır." });
        if (!AkademikTakvim.GecerliMi(istek.AkademikYil))
            return BadRequest(new { mesaj = "Akademik yıl \"2026-2027\" biçiminde olmalıdır." });
        if (istek.Sinif is < 1 or > 6)
            return BadRequest(new { mesaj = "Sınıf 1 ile 6 arasında olmalıdır." });
        if (!Enum.IsDefined(istek.Donem) || !Enum.IsDefined(istek.OgretimTuru))
            return BadRequest(new { mesaj = "Dönem veya öğretim türü geçersiz." });
        var akademikDonem = await db.AkademikDonemler.FirstOrDefaultAsync(d => d.AkademikYil == istek.AkademikYil && d.Donem == istek.Donem);
        if (akademikDonem is null)
            return BadRequest(new { mesaj = $"{istek.AkademikYil} {(istek.Donem == Donem.Guz ? "Güz" : "Bahar")} dönemi sistemde tanımlı değil. Dönemleri sistem yöneticisi tanımlar." });
        if (akademikDonem.Durum != Domain.DonemDurumu.Acik)
            return BadRequest(new { mesaj = $"{TanimlarController.DonemAdi(akademikDonem)} dönemi {(akademikDonem.Durum == Domain.DonemDurumu.Arsiv ? "arşivlendi" : "kapatıldı")}; bu döneme yeni ders açılamaz." });
        var kullanici = await db.Kullanicilar.FindAsync(User.KullaniciId());
        var (bolumId, bolumHatasi) = await TanimlarController.BolumSec(db, istek.BolumId, kullanici?.BolumId);
        if (bolumHatasi is not null) return BadRequest(new { mesaj = bolumHatasi });

        var mevcut = await db.Dersler.Include(d => d.Egitmenler).FirstOrDefaultAsync(d =>
            d.Kod == kod && d.AkademikYil == istek.AkademikYil && d.Donem == istek.Donem && d.OgretimTuru == istek.OgretimTuru);
        if (mevcut is not null)
        {
            var benimMi = mevcut.Egitmenler.Any(e => e.KullaniciId == User.KullaniciId());
            return Conflict(new
            {
                mesaj = benimMi
                    ? "Bu ders bu dönem için zaten panonuzda tanımlı."
                    : "Bu ders bu dönem için başka bir öğretim üyesi tarafından tanımlanmış. Eğitmen olarak eklenmek için sistem yöneticisine başvurun."
            });
        }

        var ders = new Ders
        {
            Kod = kod, Ad = ad, AkademikYil = istek.AkademikYil, Donem = istek.Donem,
            OgretimTuru = istek.OgretimTuru, Sinif = istek.Sinif, BolumId = bolumId!.Value,
        };
        ders.Egitmenler.Add(new DersEgitmen { KullaniciId = User.KullaniciId() });
        db.Dersler.Add(ders);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi($"{ders.Kod} {ders.Ad} ({ders.AkademikYil} {(ders.Donem == Donem.Guz ? "Güz" : "Bahar")})");
        HttpContext.IslemDersi(ders.Id);

        await db.Entry(ders).Collection(d => d.Egitmenler).Query().Include(e => e.Kullanici).LoadAsync();
        await db.Entry(ders).Reference(d => d.Bolum).Query().Include(b => b.Fakulte).LoadAsync();
        return new DersKarti(ders.Id, ders.Kod, ders.Ad, ders.AkademikYil, ders.Donem.ToString(),
            ders.OgretimTuru.ToString(), ders.Sinif, Egitmenler(ders), [], ders.Bolum.Ad, ders.Bolum.Fakulte.Ad, Gorevim(ders), akademikDonem.Durum.ToString());
    }

    /// <summary>
    /// Dersi çöp kutusuna taşır (yalnızca sorumlu öğretim elemanı): ders ve tüm sınavları gizlenir, saklama süresi içinde çöp
    /// kutusundan geri alınabilir; süre dolunca tüm verileriyle kalıcı olarak silinir.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Ders çöp kutusuna taşındı", IslemHedefi.Ders)]
    public async Task<IActionResult> Sil(int id, [FromServices] IConfiguration ayar)
    {
        var ders = await DerslerimSorgusu().FirstOrDefaultAsync(d => d.Id == id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });
        if (!await db.SorumluMuAsync(id, User.KullaniciId())) return StatusCode(403, new { mesaj = BirimErisimi.SorumluHatasi });
        ders.SilinmeTarihi = DateTime.UtcNow;
        ders.SilenAdi = (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd;
        await db.SaveChangesAsync();
        return Ok(new { mesaj = $"Ders çöp kutusuna taşındı; {CopKutusu.SaklamaGun(ayar)} gün içinde geri alabilirsiniz." });
    }

    /// <summary>
    /// Dönem değerlendirme final (veya bütünleme) ile vize tamamlanınca açılır. Değerlendirme planı olan derste vize ancak
    /// planda varsa gerekir; sınav dışı bileşenlerin notları eksik olsa da açılır (eksik not 0 sayılır ve işaretlenir).
    /// </summary>
    public static bool DonemDegerlendirmeAcikMi(IEnumerable<Sinav> sinavlar, IEnumerable<DegerlendirmeBileseni>? plan = null)
    {
        var tamam = sinavlar.Where(s => s.Durum == SinavDurumu.Tamamlandi).Select(s => s.Tur).ToHashSet();
        var bilesenler = plan?.ToList() ?? [];
        var vizeGerekli = bilesenler.Count == 0 || bilesenler.Any(b => b.Tur == BilesenTuru.Vize);
        return (!vizeGerekli || tamam.Contains(SinavTuru.Vize)) && (tamam.Contains(SinavTuru.Final) || tamam.Contains(SinavTuru.Butunleme));
    }

    private IQueryable<Ders> DerslerimSorgusu()
    {
        var kullaniciId = User.KullaniciId();
        return db.Dersler.Where(d => d.Egitmenler.Any(e => e.KullaniciId == kullaniciId));
    }

    /// <summary>Sorumlu önce, ardından yardımcılar ("(yardımcı)" ekiyle).</summary>
    private static List<string> Egitmenler(Ders d) => d.Egitmenler
        .OrderBy(e => e.Gorev).ThenBy(e => e.Kullanici.Ad)
        .Select(e => e.Gorev == EgitmenGorevi.Yardimci ? $"{e.Kullanici.TamAd} (yardımcı)" : e.Kullanici.TamAd).ToList();

    private string? Gorevim(Ders d) => d.Egitmenler.FirstOrDefault(e => e.KullaniciId == User.KullaniciId())?.Gorev.ToString();

    /// <summary>Sorumlunun derse yardımcı olarak ekleyebileceği öğretim elemanları (aktif, ders veren; kendisi hariç).</summary>
    [HttpGet("{id:int}/yardimci-adaylari")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    public async Task<ActionResult<List<YardimciAdayi>>> YardimciAdaylari(int id)
    {
        if (!await db.SorumluMuAsync(id, User.KullaniciId())) return StatusCode(403, new { mesaj = BirimErisimi.SorumluHatasi });
        var ben = User.KullaniciId();
        return await db.Kullanicilar.AsNoTracking()
            .Where(k => k.Aktif && k.Id != ben && (k.Rol == KullaniciRolu.OgretimUyesi || k.Rol == KullaniciRolu.BolumBaskani || k.Rol == KullaniciRolu.Dekanlik))
            .OrderBy(k => k.Ad).ThenBy(k => k.Soyad)
            .Select(k => new YardimciAdayi(k.Id, (k.Unvan + " " + k.Ad + " " + k.Soyad).Trim(), k.Bolum != null ? k.Bolum.Ad : null))
            .ToListAsync();
    }

    /// <summary>Sorumlu öğretim elemanı dersin yardımcılarını belirler (liste tamamen değiştirilir; sorumlu değişmez).</summary>
    [HttpPut("{id:int}/yardimcilar")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Ders yardımcıları değiştirildi", IslemHedefi.Ders)]
    public async Task<IActionResult> YardimcilariKaydet(int id, YardimciAtama istek)
    {
        if (!await db.SorumluMuAsync(id, User.KullaniciId())) return StatusCode(403, new { mesaj = BirimErisimi.SorumluHatasi });
        var ben = User.KullaniciId();
        var idler = (istek.KullaniciIdleri ?? []).Distinct().Where(x => x != ben).ToList();
        var gecerli = await db.Kullanicilar
            .Where(k => idler.Contains(k.Id) && k.Aktif && (k.Rol == KullaniciRolu.OgretimUyesi || k.Rol == KullaniciRolu.BolumBaskani || k.Rol == KullaniciRolu.Dekanlik))
            .Select(k => k.Id).ToListAsync();
        if (gecerli.Count != idler.Count)
            return BadRequest(new { mesaj = "Yardımcı olarak yalnızca aktif öğretim elemanları eklenebilir." });

        var ders = await db.Dersler.Include(d => d.Egitmenler).FirstAsync(d => d.Id == id);
        var eskiIdler = ders.Egitmenler.Where(e => e.Gorev == EgitmenGorevi.Yardimci).Select(e => e.KullaniciId).ToList();
        ders.Egitmenler.RemoveAll(e => e.Gorev == EgitmenGorevi.Yardimci && !idler.Contains(e.KullaniciId));
        foreach (var kid in idler.Where(kid => ders.Egitmenler.All(e => e.KullaniciId != kid)))
            ders.Egitmenler.Add(new DersEgitmen { DersId = id, KullaniciId = kid, Gorev = EgitmenGorevi.Yardimci });
        await db.SaveChangesAsync();
        var adlar = await db.Kullanicilar.Where(k => idler.Contains(k.Id)).Select(k => (k.Unvan + " " + k.Ad + " " + k.Soyad).Trim()).ToListAsync();
        HttpContext.IslemAyrintisi(adlar.Count == 0 ? "Yardımcı yok" : $"Yardımcılar: {string.Join(", ", adlar)}");
        var eskiAdlar = await db.Kullanicilar.Where(k => eskiIdler.Contains(k.Id)).Select(k => (k.Unvan + " " + k.Ad + " " + k.Soyad).Trim()).ToListAsync();
        static string Liste(List<string> l) => l.Count == 0 ? "Yardımcı yok" : string.Join(", ", l.Order());
        HttpContext.IslemDegisimi(Liste(eskiAdlar), Liste(adlar));
        return Ok(new { mesaj = idler.Count == 0 ? "Dersin yardımcısı kalmadı." : $"{idler.Count} yardımcı kaydedildi." });
    }

    private static List<SinavOzeti> Sinavlar(Ders d) => d.Sinavlar
        .OrderBy(s => s.Tur).ThenBy(s => s.BilesenAdi)
        .Select(s => new SinavOzeti(s.Id, s.Tur.ToString(), s.Format.ToString(), s.Durum.ToString(), s.TamamlananAdim, s.GuncellemeTarihi,
            SinavAnahtari.Yol(s), SinavAnahtari.Ad(s), s.BilesenId, s.RaporDurumu.ToString()))
        .ToList();
}

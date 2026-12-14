using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Altyapi;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record YedeklemeDurumu(bool Kullanilabilir, string? KullanilamamaNedeni, bool OtomatikAcik, int OtomatikSaat, int SaklanacakOtomatik,
    string GuncelSurum, List<YedekDosyasi> Yedekler);

public record GeriYuklemeIstegi(string Teyit, string Gerekce);

public record DogrulamaYaniti(bool Basarili, string? SonSurum, bool SurumUyumlu, Dictionary<string, long> Tablolar, string? Hata,
    List<YedekIcerigi>? Icerik = null, string? Uyari = null);

/// <summary>
/// Yedekleme ve veri kurtarma. Yönerge: "yedekleme, veri kurtarma ve işlem geri alma mekanizmaları bulunur." Yönetici yedek alır,
/// indirir, dışarıdan yedek yükler ve yedeği geçici bir veritabanına açarak doğrular (canlı veriye dokunmadan). Canlı geri yükleme
/// yazılı teyit ve gerekçe ister; önce otomatik bir güvenlik yedeği alınır ve geri yükleme tek işlemde yapılır (hata olursa hiçbir
/// değişiklik kalmaz). Her işlem işlem kaydına yazılır.
/// </summary>
[ApiController]
[Route("api/yonetim/yedekler")]
[Authorize(Policy = Yetki.Yonetici)]
public class YedeklemeController(SdsDbContext db, IYedekSaglayici saglayici, YedekDeposu depo, IslemGunlugu gunluk) : ControllerBase
{
    public const string TeyitMetni = "GERİ YÜKLE";

    private string GuncelSurum => db.Database.IsRelational() ? db.Database.GetMigrations().LastOrDefault() ?? "" : "";

    [HttpGet]
    public YedeklemeDurumu Durum() => new(saglayici.KullanilamamaNedeni is null, saglayici.KullanilamamaNedeni, depo.OtomatikAcik, depo.OtomatikSaat,
        depo.SaklanacakOtomatik, GuncelSurum, depo.Listele());

    [HttpPost]
    [Islem(IslemKategorisi.Sistem, "Yedek alındı")]
    public async Task<ActionResult<YedekDosyasi>> Al(CancellationToken iptal)
    {
        if (saglayici.KullanilamamaNedeni is { } neden) return BadRequest(new { mesaj = neden });
        var ad = depo.YeniAd("elle");
        try { await saglayici.AlAsync(Path.Combine(depo.Klasor, ad), iptal); }
        catch (InvalidOperationException e) { return BadRequest(new { mesaj = e.Message }); }
        HttpContext.IslemHedefAdi(ad);
        return depo.Listele().First(y => y.Ad == ad);
    }

    [HttpGet("{ad}/indir")]
    public async Task<IActionResult> Indir(string ad)
    {
        if (depo.Yol(ad) is not { } yol) return NotFound(new { mesaj = "Yedek bulunamadı." });
        await gunluk.YazAsync(IslemKategorisi.Sistem, "Yedek indirildi", ad);
        return PhysicalFile(yol, "application/octet-stream", ad);
    }

    /// <summary>
    /// Yedeğin okunabilir içerik raporu (PDF, Word veya Excel): yedek bilgileri ve bilgi türlerine göre kayıt sayıları. Rapordan geri
    /// yükleme yapılamaz; kişisel veri ve not yazılmaz (bilgi işlem bunları görmez). Sayılar yedek geçici veritabanına açılarak alınır.
    /// </summary>
    [HttpGet("{ad}/rapor")]
    public async Task<IActionResult> Rapor(string ad, [FromQuery] string? bicim, CancellationToken iptal)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        if (saglayici.KullanilamamaNedeni is { } neden) return BadRequest(new { mesaj = neden });
        if (depo.Yol(ad) is not { } yol) return NotFound(new { mesaj = "Yedek bulunamadı." });
        var s = await saglayici.DogrulaAsync(yol, iptal);
        if (!s.Basarili) return BadRequest(new { mesaj = $"Yedek okunamadı; rapor hazırlanamadı. {s.Hata}" });
        var kim = (await db.Kullanicilar.AsNoTracking().FirstAsync(k => k.Id == User.KullaniciId(), iptal)).TamAd;
        var (icerik, mime, dosyaAdi) = RaporCizici.Ciz(RaporEkBelgeleri.YedekRaporu(depo.Listele().First(y => y.Ad == ad), s, s.SonSurum == GuncelSurum, kim), b);
        await gunluk.YazAsync(IslemKategorisi.Sistem, "Yedek içerik raporu indirildi", ad, RaporBicimleri.Uzanti(b).ToUpperInvariant());
        return File(icerik, mime, dosyaAdi);
    }

    /// <summary>Dışarıdan (ör. başka bir sunucudaki kopya) yedek yükler; geçerli bir SDS yedeği değilse reddedilir.</summary>
    [HttpPost("yukle")]
    [RequestSizeLimit(1L << 30)]
    [Islem(IslemKategorisi.Sistem, "Yedek dosyası yüklendi")]
    public async Task<ActionResult<YedekDosyasi>> Yukle(IFormFile dosya, CancellationToken iptal)
    {
        if (saglayici.KullanilamamaNedeni is { } neden) return BadRequest(new { mesaj = neden });
        if (dosya is null || dosya.Length == 0 || !dosya.FileName.EndsWith(".dump", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { mesaj = "Sistemden alınmış bir .dump yedek dosyası yükleyin." });
        var ad = depo.YeniAd("yuklenen");
        var yol = Path.Combine(depo.Klasor, ad);
        await using (var akis = System.IO.File.Create(yol)) await dosya.CopyToAsync(akis, iptal);
        if (!await saglayici.GecerliMiAsync(yol, iptal))
        {
            System.IO.File.Delete(yol);
            return BadRequest(new { mesaj = "Dosya geçerli bir SDS yedeği değil." });
        }
        HttpContext.IslemHedefAdi(ad);
        HttpContext.IslemAyrintisi(dosya.FileName);
        return depo.Listele().First(y => y.Ad == ad);
    }

    [HttpDelete("{ad}")]
    [Islem(IslemKategorisi.Sistem, "Yedek silindi")]
    public IActionResult Sil(string ad)
    {
        if (depo.Yol(ad) is not { } yol) return NotFound(new { mesaj = "Yedek bulunamadı." });
        System.IO.File.Delete(yol);
        HttpContext.IslemHedefAdi(ad);
        return NoContent();
    }

    /// <summary>Yedeği geçici bir veritabanına açıp tablo sayılarını ve veritabanı sürümünü raporlar; canlı veriyi değiştirmez.</summary>
    [HttpPost("{ad}/dogrula")]
    [Islem(IslemKategorisi.Sistem, "Yedek doğrulandı")]
    public async Task<ActionResult<DogrulamaYaniti>> Dogrula(string ad, CancellationToken iptal)
    {
        if (saglayici.KullanilamamaNedeni is { } neden) return BadRequest(new { mesaj = neden });
        if (depo.Yol(ad) is not { } yol) return NotFound(new { mesaj = "Yedek bulunamadı." });
        var s = await saglayici.DogrulaAsync(yol, iptal);
        HttpContext.IslemHedefAdi(ad);
        HttpContext.IslemAyrintisi(s.Basarili ? $"Başarılı; sürüm {s.SonSurum}" : $"Başarısız: {s.Hata}");
        return new DogrulamaYaniti(s.Basarili, s.SonSurum, s.SonSurum == GuncelSurum, s.Tablolar, s.Hata, YedekIcerigi.Olustur(s.Tablolar), YedekIcerigi.Uyari(s.Tablolar));
    }

    /// <summary>
    /// Canlı veritabanını yedeğe döndürür. Teyit "GERİ YÜKLE" olmalı, gerekçe en az 10 karakter. Önce güvenlik yedeği alınır; yedekten
    /// sonra yapılan tüm değişiklikler kaybolur (güvenlik yedeğinden geri dönülebilir).
    /// </summary>
    [HttpPost("{ad}/geri-yukle")]
    public async Task<IActionResult> GeriYukle(string ad, GeriYuklemeIstegi istek, CancellationToken iptal)
    {
        if (saglayici.KullanilamamaNedeni is { } neden) return BadRequest(new { mesaj = neden });
        if (depo.Yol(ad) is not { } yol) return NotFound(new { mesaj = "Yedek bulunamadı." });
        if (istek.Teyit?.Trim() != TeyitMetni) return BadRequest(new { mesaj = $"Onaylamak için \"{TeyitMetni}\" yazın." });
        var gerekce = istek.Gerekce?.Trim() ?? "";
        if (gerekce.Length < 10) return BadRequest(new { mesaj = "Geri yükleme gerekçesini yazın (en az 10 karakter)." });

        var dogrulama = await saglayici.DogrulaAsync(yol, iptal);
        if (!dogrulama.Basarili) return BadRequest(new { mesaj = $"Yedek doğrulanamadı; geri yükleme yapılmadı. {dogrulama.Hata}" });

        var guvenlik = depo.YeniAd("oncesi");
        try { await saglayici.AlAsync(Path.Combine(depo.Klasor, guvenlik), iptal); }
        catch (InvalidOperationException e) { return BadRequest(new { mesaj = $"Güvenlik yedeği alınamadığı için geri yükleme yapılmadı: {e.Message}" }); }

        var kullanici = (await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == User.KullaniciId()))?.TamAd;
        try { await saglayici.GeriYukleAsync(yol, iptal); }
        catch (InvalidOperationException e) { return BadRequest(new { mesaj = e.Message, guvenlikYedegi = guvenlik }); }

        // Kayıt geri yüklenen veritabanına yazılır (yedekteki kayıtlar korunur, bu işlem en sona eklenir)
        db.ChangeTracker.Clear();
        await gunluk.YazAsync(IslemKategorisi.Sistem, "Veritabanı yedekten geri yüklendi", ad,
            $"Gerekçe: {gerekce}. Güvenlik yedeği: {guvenlik}. İşlemi yapan: {kullanici}");
        return Ok(new { mesaj = $"Veritabanı {ad} yedeğine döndürüldü. Önceki hâlin güvenlik yedeği: {guvenlik}.", guvenlikYedegi = guvenlik });
    }
}

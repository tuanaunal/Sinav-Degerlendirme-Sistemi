using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Api.Controllers.Yonetim;

/// <summary>
/// Bir sağlayıcının durumu. Anahtar hiçbir zaman döndürülmez; yalnızca nereden geldiği ve tanınması için son dört karakteri bildirilir.
/// </summary>
public record YzSaglayiciDurumu(YzSaglayiciTuru Tur, bool Hazir, string? AnahtarAyari, YzAnahtarKaynagi Kaynak = YzAnahtarKaynagi.Yok,
    string? SonDort = null, bool Okunamiyor = false);

public record YzAnahtarKaydi(string? Anahtar);

public record YzAyarBilgisi(bool Etkin, YzSaglayiciTuru Saglayici, string GeminiModeli, string ClaudeModeli,
    string EtkinModel, List<YzSaglayiciDurumu> Saglayicilar, DateTime GuncellemeTarihi);

public record YzAyarKaydi(bool Etkin, YzSaglayiciTuru Saglayici, string? GeminiModeli, string? ClaudeModeli);

public record YzDenemeIstegi(string? Metin);

public record YzDenemeSonucu(bool Basarili, string GonderilenMetin, int MaskelenenSayisi, string? Yanit, string? Model, string? Hata, long? CagriId);

public record YzCagriSatiri(long Id, DateTime Tarih, string KullaniciAdi, string Amac, YzSaglayiciTuru Saglayici, string IstenenModel,
    string? YanitModeli, int? DersId, int? SinavId, int MaskelenenSayisi, int? GirdiTokeni, int? CiktiTokeni, int SureMs,
    bool Basarili, string? Hata, string GonderilenMetin, string? YanitMetni);

public record YzCagriSayfasi(int Toplam, List<YzCagriSatiri> Kayitlar);

/// <summary>
/// Yapay zekâ ayarları, bağlantı testi ve çağrı kayıtları (yönetici). Yönerge: kullanılan model ve sürümü kaydedilir,
/// gönderilen veriler kimliksizleştirilir; yapay zekâ yalnızca öneride bulunur.
/// </summary>
[ApiController]
[Route("api/yonetim/yapay-zeka")]
[Authorize(Policy = Yetki.Yonetici)]
public class YapayZekaController(SdsDbContext db, YzServisi yz, YzAnahtarlari anahtarlar) : ControllerBase
{
    private const string OrnekMetin =
        "Öğrenci AYŞE DEMİR (233301001, ayse.demir@ogr.selcuk.edu.tr) 12. soruda B şıkkını işaretledi; doğru cevap D. " +
        "Bu sorunun ifadesi hakkında tek cümlelik bir değerlendirme yaz.";

    [HttpGet("ayarlar")]
    public async Task<YzAyarBilgisi> Ayarlar() => Bilgi(await yz.AyarAsync());

    [HttpPut("ayarlar")]
    [Islem(IslemKategorisi.Ayar, "Yapay zekâ ayarları güncellendi")]
    public async Task<ActionResult<YzAyarBilgisi>> AyarlariKaydet(YzAyarKaydi istek)
    {
        if (!Enum.IsDefined(istek.Saglayici)) return BadRequest(new { mesaj = "Geçersiz sağlayıcı." });
        var gemini = (istek.GeminiModeli ?? "").Trim();
        var claude = (istek.ClaudeModeli ?? "").Trim();
        if (gemini.Length is < 3 or > 80 || claude.Length is < 3 or > 80)
            return BadRequest(new { mesaj = "Model adları 3-80 karakter olmalıdır." });
        if (istek.Etkin && !yz.Saglayici(istek.Saglayici).Hazir)
            return BadRequest(new { mesaj = $"{istek.Saglayici} için API anahtarı tanımlı değil; önce anahtarı girin veya Deneme sağlayıcısını seçin." });

        var ayar = await IzlenenAyarAsync();
        HttpContext.IslemAyrintisi(
            $"Etkin: {(ayar.Etkin ? "evet" : "hayır")} → {(istek.Etkin ? "evet" : "hayır")}; Sağlayıcı: {ayar.Saglayici} → {istek.Saglayici}; " +
            $"Gemini modeli: {ayar.GeminiModeli} → {gemini}; Claude modeli: {ayar.ClaudeModeli} → {claude}");
        ayar.Etkin = istek.Etkin;
        ayar.Saglayici = istek.Saglayici;
        ayar.GeminiModeli = gemini;
        ayar.ClaudeModeli = claude;
        ayar.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Bilgi(ayar);
    }

    /// <summary>API anahtarını girer veya değiştirir. Anahtar şifrelenerek saklanır; yanıtta ve işlem kaydında yer almaz.</summary>
    [HttpPut("anahtar/{tur}")]
    [Islem(IslemKategorisi.Ayar, "Yapay zekâ API anahtarı kaydedildi")]
    public async Task<ActionResult<YzAyarBilgisi>> AnahtarKaydet(YzSaglayiciTuru tur, YzAnahtarKaydi istek)
    {
        if (tur is not (YzSaglayiciTuru.Gemini or YzSaglayiciTuru.Claude)) return BadRequest(new { mesaj = "Bu sağlayıcı anahtar kullanmaz." });
        var anahtar = (istek.Anahtar ?? "").Trim();
        if (anahtar.Length is < 20 or > 300 || anahtar.Any(c => c is <= ' ' or > '~'))
            return BadRequest(new { mesaj = "Anahtar geçerli görünmüyor. Sağlayıcıdan kopyaladığınız anahtarın tamamını, boşluksuz yapıştırın." });
        var oncekiVar = anahtarlar.Durum(tur).Kaynak == YzAnahtarKaynagi.Ekran;
        var ayar = await IzlenenAyarAsync();
        Yaz(ayar, tur, anahtarlar.Sifrele(tur, anahtar));
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{tur}: anahtar {(oncekiVar ? "değiştirildi" : "eklendi")} (şifreli saklanır)");
        return Bilgi(ayar);
    }

    /// <summary>
    /// Ekrandan girilmiş anahtarı siler. Sunucu ayarında anahtar varsa o kullanılır; yoksa ve sağlayıcı kullanımdaysa yapay zekâ
    /// özellikleri kapatılır (işlemler elle sürer).
    /// </summary>
    [HttpDelete("anahtar/{tur}")]
    [Islem(IslemKategorisi.Ayar, "Yapay zekâ API anahtarı silindi")]
    public async Task<ActionResult<YzAyarBilgisi>> AnahtarSil(YzSaglayiciTuru tur)
    {
        if (tur is not (YzSaglayiciTuru.Gemini or YzSaglayiciTuru.Claude)) return BadRequest(new { mesaj = "Bu sağlayıcı anahtar kullanmaz." });
        var ayar = await IzlenenAyarAsync();
        Yaz(ayar, tur, null);
        await db.SaveChangesAsync();
        var kapandi = ayar.Etkin && ayar.Saglayici == tur && !yz.Saglayici(tur).Hazir;
        if (kapandi)
        {
            ayar.Etkin = false;
            await db.SaveChangesAsync();
        }
        HttpContext.IslemAyrintisi($"{tur}: anahtar silindi{(kapandi ? "; yapay zekâ özellikleri kapatıldı" : "")}");
        return Bilgi(ayar);
    }

    private async Task<YzAyari> IzlenenAyarAsync()
    {
        var ayar = await db.YzAyarlari.FirstOrDefaultAsync();
        if (ayar is null) db.YzAyarlari.Add(ayar = new YzAyari());
        return ayar;
    }

    private static void Yaz(YzAyari ayar, YzSaglayiciTuru tur, string? sifreli)
    {
        if (tur == YzSaglayiciTuru.Gemini) ayar.GeminiAnahtari = sifreli; else ayar.ClaudeAnahtari = sifreli;
        ayar.GuncellemeTarihi = DateTime.UtcNow;
    }

    /// <summary>
    /// Bağlantı testi: örnek metni (içindeki ad, numara ve e-posta maskelenerek) seçili sağlayıcıya gönderir; gönderilen
    /// kimliksizleştirilmiş metni ve yanıtı döndürür. Çağrı kayıtlara yazılır.
    /// </summary>
    [HttpPost("dene")]
    public async Task<YzDenemeSonucu> Dene(YzDenemeIstegi istek, CancellationToken iptal)
    {
        var metin = string.IsNullOrWhiteSpace(istek.Metin) ? OrnekMetin : istek.Metin.Trim();
        if (metin.Length > 2000) metin = metin[..2000];
        var kimlik = new Kimliksizlestirici();
        kimlik.OgrenciEkle("233301001", "AYŞE DEMİR");
        try
        {
            var s = await yz.CalistirAsync("Bağlantı testi",
                "Sen bir ölçme-değerlendirme asistanısın. Türkçe ve kısa yanıt ver. Metindeki köşeli parantezli takma adları olduğu gibi kullan.",
                metin, kimlik, iptal: iptal);
            return new YzDenemeSonucu(true, s.GonderilenMetin, s.MaskelenenSayisi, s.Metin, s.Model, null, s.CagriId);
        }
        catch (YzHatasi e)
        {
            var son = await db.YzCagrilari.AsNoTracking().OrderByDescending(c => c.Id).FirstOrDefaultAsync(iptal);
            return new YzDenemeSonucu(false, son?.GonderilenMetin ?? "", son?.MaskelenenSayisi ?? 0, null, null, e.Message, son?.Id);
        }
    }

    [HttpGet("cagrilar")]
    public async Task<YzCagriSayfasi> Cagrilar(int sayfa = 1, int boyut = 25)
    {
        boyut = Math.Clamp(boyut, 1, 100);
        var sorgu = db.YzCagrilari.AsNoTracking();
        var toplam = await sorgu.CountAsync();
        var kayitlar = await sorgu.OrderByDescending(c => c.Id).Skip((Math.Max(sayfa, 1) - 1) * boyut).Take(boyut)
            .Select(c => new YzCagriSatiri(c.Id, c.Tarih, c.KullaniciAdi, c.Amac, c.Saglayici, c.IstenenModel, c.YanitModeli, c.DersId, c.SinavId,
                c.MaskelenenSayisi, c.GirdiTokeni, c.CiktiTokeni, c.SureMs, c.Basarili, c.Hata, c.GonderilenMetin, c.YanitMetni))
            .ToListAsync();
        return new YzCagriSayfasi(toplam, kayitlar);
    }

    private YzAyarBilgisi Bilgi(YzAyari a) => new(a.Etkin, a.Saglayici, a.GeminiModeli, a.ClaudeModeli, YzServisi.Model(a),
    [
        new(YzSaglayiciTuru.Deneme, true, null),
        Saglayici(YzSaglayiciTuru.Gemini),
        Saglayici(YzSaglayiciTuru.Claude),
    ], a.GuncellemeTarihi);

    private YzSaglayiciDurumu Saglayici(YzSaglayiciTuru tur)
    {
        var d = anahtarlar.Durum(tur);
        return new(tur, d.Kaynak != YzAnahtarKaynagi.Yok, YzAnahtarlari.SunucuAyari(tur), d.Kaynak, d.SonDort, d.Okunamiyor);
    }
}

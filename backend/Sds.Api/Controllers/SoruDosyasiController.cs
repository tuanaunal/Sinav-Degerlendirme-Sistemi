using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Api.Controllers;

public record SoruDosyasiBilgisi(string DosyaAdi, string MimeTuru, int Boyut, DateTime YuklemeTarihi, string YukleyenAdi, AnahtarOnerisi? Oneri,
    KitapcikOnerisi? Eslestirme = null);

public record AyristirmaIstegi(bool KisiselVeriYokOnayi);

/// <summary>SoruSayisi: ekrandaki (henüz kaydedilmemiş olabilen) test soru sayısı.</summary>
public record KitapcikOneriIstegi(char Kitapcik, int SoruSayisi, bool KisiselVeriYokOnayi);

/// <summary>
/// Kitapçıkların soru dosyaları (PDF/Word), yapay zekâ ile cevap anahtarı (A kitapçığı) ve kitapçık eşleştirme önerileri. Öneri hiçbir şeyi kaydetmez: öğretim elemanı öneriyi
/// cevap anahtarı ekranına aktarır, düzeltir ve kaydeder (yönerge: anahtar öğretim elemanı onaylamadan kesinleşmez).
/// </summary>
[ApiController]
[Route("api/sinavlar/{id:int}/soru-dosyasi")]
[Authorize(Policy = Yetki.OgretimUyesi)]
public class SoruDosyasiController(SdsDbContext db, YzServisi yz) : ControllerBase
{
    public const long EnBuyukBoyut = 20 * 1024 * 1024;
    private const string PdfTuru = "application/pdf";
    private const string WordTuru = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpGet]
    public async Task<ActionResult<SoruDosyasiBilgisi?>> Getir(int id, char kitapcik = 'A')
    {
        if (await db.ErisilebilirSinavAsync(id, User.KullaniciId()) is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var d = await db.SoruDosyalari.AsNoTracking().FirstOrDefaultAsync(x => x.SinavId == id && x.Kitapcik == kitapcik);
        return d is null ? Ok(null) : Bilgi(d);
    }

    [HttpPost]
    [RequestSizeLimit(EnBuyukBoyut + 1024 * 1024)]
    [Islem(IslemKategorisi.Sinav, "Soru dosyası yüklendi", IslemHedefi.Sinav)]
    public async Task<ActionResult<SoruDosyasiBilgisi>> Yukle(int id, IFormFile dosya, [FromQuery] char kitapcik = 'A')
    {
        if (kitapcik is < 'A' or > 'E') return BadRequest(new { mesaj = "Kitapçık A ile E arasında olmalıdır." });
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (dosya is null || dosya.Length == 0) return BadRequest(new { mesaj = "Bir PDF veya Word (.docx) dosyası seçin." });
        if (dosya.Length > EnBuyukBoyut) return BadRequest(new { mesaj = "Soru dosyası en fazla 20 MB olabilir." });
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        var tur = uzanti switch { ".pdf" => PdfTuru, ".docx" => WordTuru, _ => null };
        if (tur is null) return BadRequest(new { mesaj = "Yalnızca PDF ve Word (.docx) dosyaları desteklenir. Eski .doc dosyasını .docx olarak kaydedin." });

        using var ms = new MemoryStream();
        await dosya.CopyToAsync(ms);
        var icerik = ms.ToArray();
        var gecerli = tur == PdfTuru ? icerik.AsSpan().StartsWith("%PDF"u8) : icerik.AsSpan().StartsWith("PK"u8);
        if (!gecerli) return BadRequest(new { mesaj = "Dosya içeriği uzantısıyla uyuşmuyor; bozuk olabilir." });
        if (tur == WordTuru)
        {
            try { AnahtarAyristirici.WordMetni(icerik); }
            catch (Exception) { return BadRequest(new { mesaj = "Word dosyası okunamadı; bozuk olabilir." }); }
        }

        var kullanici = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == User.KullaniciId());
        var d = await db.SoruDosyalari.FirstOrDefaultAsync(x => x.SinavId == id && x.Kitapcik == kitapcik);
        if (d is null) db.SoruDosyalari.Add(d = new SoruDosyasi { SinavId = id, Kitapcik = kitapcik });
        d.DosyaAdi = Path.GetFileName(dosya.FileName);
        d.MimeTuru = tur;
        d.Icerik = icerik;
        d.YuklemeTarihi = DateTime.UtcNow;
        d.YukleyenAdi = kullanici?.TamAd ?? "";
        d.OneriJson = null;
        d.OneriCagriId = null;
        // A kitapçığı değişince diğer kitapçıkların A ile eşleştirme önerileri geçersizleşir
        if (kitapcik == 'A')
            foreach (var diger in await db.SoruDosyalari.Where(x => x.SinavId == id && x.Kitapcik != 'A').ToListAsync())
                (diger.OneriJson, diger.OneriCagriId) = (null, null);
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{kitapcik} kitapçığı: {d.DosyaAdi} ({icerik.Length:N0} bayt)");
        return Bilgi(d);
    }

    [HttpGet("indir")]
    public async Task<IActionResult> Indir(int id, char kitapcik = 'A')
    {
        if (await db.ErisilebilirSinavAsync(id, User.KullaniciId()) is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var d = await db.SoruDosyalari.AsNoTracking().FirstOrDefaultAsync(x => x.SinavId == id && x.Kitapcik == kitapcik);
        return d is null ? NotFound(new { mesaj = "Soru dosyası yüklenmemiş." }) : File(d.Icerik, d.MimeTuru, d.DosyaAdi);
    }

    [HttpDelete]
    [Islem(IslemKategorisi.Sinav, "Soru dosyası silindi", IslemHedefi.Sinav)]
    public async Task<IActionResult> Sil(int id, char kitapcik = 'A')
    {
        if (await db.ErisilebilirSinavAsync(id, User.KullaniciId()) is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var d = await db.SoruDosyalari.FirstOrDefaultAsync(x => x.SinavId == id && x.Kitapcik == kitapcik);
        if (d is null) return NoContent();
        HttpContext.IslemAyrintisi($"{kitapcik} kitapçığı: {d.DosyaAdi}");
        db.SoruDosyalari.Remove(d);
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>
    /// Yapay zekâ ile cevap anahtarı önerisi. Word dosyasının metni çıkarılıp kimliksizleştirilerek gönderilir; PDF görsel,
    /// denklem ve tabloları korumak için olduğu gibi gönderilir ve maskelenemez. Her iki durumda da öğretim elemanının dosyanın
    /// öğrenci kişisel verisi içermediğini onaylaması istenir.
    /// </summary>
    [HttpPost("ayristir")]
    [Islem(IslemKategorisi.Sinav, "Cevap anahtarı yapay zekâ ile ayrıştırıldı", IslemHedefi.Sinav)]
    public async Task<ActionResult<AnahtarOnerisi>> Ayristir(int id, AyristirmaIstegi istek, CancellationToken iptal)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var d = await db.SoruDosyalari.FirstOrDefaultAsync(x => x.SinavId == id && x.Kitapcik == 'A', iptal);
        if (d is null) return BadRequest(new { mesaj = "Önce soru dosyasını yükleyin." });
        if (sinav.Format == SinavFormati.AcikUclu)
            return BadRequest(new { mesaj = "Açık uçlu sınavda cevap anahtarı ayrıştırılmaz; soru dosyası soru–çıktı önerisinde kullanılır." });
        if (!istek.KisiselVeriYokOnayi)
            return BadRequest(new { mesaj = "Dosyanın öğrenci kişisel verisi içermediğini onaylayın; onaysız kişisel veri yapay zekâya aktarılmaz." });

        var ders = await db.Dersler.AsNoTracking().FirstAsync(x => x.Id == sinav.DersId, iptal);
        var kimlik = await KimlikHazirlayici.SinavIcinAsync(db, sinav, iptal);

        var pdf = d.MimeTuru == PdfTuru;
        var bilgi = $"Ders: {ders.Kod} {ders.Ad}. Sınav: {SinavAnahtari.Ad(sinav)}" +
                    (sinav.Format == SinavFormati.Karma ? $" (karma; test soru sayısı {sinav.TestSoruSayisi}, yalnızca test sorularının anahtarı gerekir)" : "") + ".";
        string mesaj;
        string? denemeYaniti = null;
        var wordUyarilari = new List<string>();
        List<YzEki>? ekler = null;
        if (pdf)
        {
            mesaj = $"{bilgi}\nEkteki soru dosyasının cevap anahtarını çıkar.";
            ekler = [new YzEki(d.DosyaAdi, d.MimeTuru, d.Icerik)];
        }
        else
        {
            var (metin, gorselSayisi, denklemSayisi) = AnahtarAyristirici.WordMetniAyrintili(d.Icerik);
            if (gorselSayisi > 0)
                wordUyarilari.Add($"Word dosyasında {gorselSayisi} görsel var; görseller yapay zekâya gönderilmez, metinde \"[Görsel n]\" olarak görünür. " +
                                  "Görsel içeren soruların cevabını kontrol edin (görseller önemliyse dosyayı PDF olarak yükleyin).");
            if (denklemSayisi > 0)
                wordUyarilari.Add($"{denklemSayisi} denklem düz metne çevrildi (\"[Denklem: …]\"); karmaşık denklemleri kontrol edin.");
            mesaj = $"{bilgi}\nSoru dosyasının metni aşağıdadır; cevap anahtarını çıkar.\n\n---\n{metin}";
            // Deneme sağlayıcısı: kimliksizleştirilmiş metin üzerinde kural tabanlı yerel ayrıştırma
            denemeYaniti = AnahtarAyristirici.KuralTabanli(kimlik.Maskele(metin));
        }

        YzSonucu sonuc;
        try
        {
            sonuc = await yz.CalistirAsync("Cevap anahtarı ayrıştırma", AnahtarAyristirici.Talimat, mesaj, kimlik, AnahtarAyristirici.Sema(),
                ders.Id, sinav.Id, iptal, ekler, denemeYaniti);
        }
        catch (YzHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }

        var (sorular, uyarilar) = AnahtarAyristirici.Dogrula(sonuc.Metin);
        uyarilar.InsertRange(0, wordUyarilari);
        if (pdf && (await yz.AyarAsync()).Saglayici == YzSaglayiciTuru.Deneme)
            uyarilar.Insert(0, "Deneme sağlayıcısı PDF okuyamaz; ayrıştırma için Gemini/Claude seçilmeli veya Word dosyası yüklenmelidir.");
        var oneri = new AnahtarOnerisi(sorular, uyarilar, sonuc.Model, sonuc.CagriId, DateTime.UtcNow);
        d.OneriJson = JsonSerializer.Serialize(oneri, Json);
        d.OneriCagriId = sonuc.CagriId;
        await db.SaveChangesAsync(CancellationToken.None);
        HttpContext.IslemAyrintisi($"{d.DosyaAdi}: {sorular.Count} soru, {sorular.Count(s => s.Cevap != "")} cevap önerildi; model {sonuc.Model}, çağrı #{sonuc.CagriId}");
        return oneri;
    }

    /// <summary>
    /// Yapay zekâ ile kitapçık eşleştirme önerisi: kitapçığın her sorusunun A kitapçığındaki numarası ve şıklarının karşılığı.
    /// Hiçbir şeyi kesinleştirmez; öğretim elemanı öneriyi inceleyip cevap anahtarıyla birlikte kaydeder.
    /// </summary>
    [HttpPost("kitapcik-eslestir")]
    [Islem(IslemKategorisi.Sinav, "Kitapçık eşleştirmesi yapay zekâ ile önerildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<KitapcikOnerisi>> KitapcikEslestir(int id, KitapcikOneriIstegi istek, CancellationToken iptal)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (istek.Kitapcik is < 'B' or > 'E') return BadRequest(new { mesaj = "Eşleştirme B, C, D veya E kitapçığı için yapılır." });
        if (istek.SoruSayisi is < 1 or > 200) return BadRequest(new { mesaj = "Soru sayısı 1 ile 200 arasında olmalıdır." });
        var dosyalar = await db.SoruDosyalari.Where(x => x.SinavId == id && (x.Kitapcik == 'A' || x.Kitapcik == istek.Kitapcik)).ToListAsync(iptal);
        var a = dosyalar.FirstOrDefault(x => x.Kitapcik == 'A');
        var diger = dosyalar.FirstOrDefault(x => x.Kitapcik == istek.Kitapcik);
        if (diger is null) return BadRequest(new { mesaj = $"Önce {istek.Kitapcik} kitapçığının soru dosyasını yükleyin." });
        // A dosyası yoksa daha önce onaylanmış soru metinleri kullanılır
        var kayitli = a is null ? await db.SoruMetinleri.AsNoTracking().Where(m => m.SinavId == id).OrderBy(m => m.SoruNo).ToListAsync(iptal) : [];
        if (a is null && kayitli.Count == 0) return BadRequest(new { mesaj = "Önce A kitapçığının soru dosyasını yükleyin." });
        if (!istek.KisiselVeriYokOnayi)
            return BadRequest(new { mesaj = "Dosyaların öğrenci kişisel verisi içermediğini onaylayın; onaysız kişisel veri yapay zekâya aktarılmaz." });

        var ders = await db.Dersler.AsNoTracking().FirstAsync(x => x.Id == sinav.DersId, iptal);
        var kimlik = await KimlikHazirlayici.SinavIcinAsync(db, sinav, iptal);
        var ekler = new List<YzEki>();
        var ekSirasi = new List<string>();
        // Word metni mesaja yazılır, PDF olduğu gibi eklenir
        string Bolum(SoruDosyasi d)
        {
            if (d.MimeTuru != PdfTuru) return $"\n\n=== {d.Kitapcik} KİTAPÇIĞI ===\n{AnahtarAyristirici.WordMetni(d.Icerik)}";
            ekler.Add(new YzEki(d.DosyaAdi, d.MimeTuru, d.Icerik));
            ekSirasi.Add($"{ekler.Count}. ek {d.Kitapcik} kitapçığıdır ({d.DosyaAdi}).");
            return "";
        }
        static List<SoruOnerisi> Ayir(SoruDosyasi d) => d.MimeTuru == PdfTuru ? []
            : AnahtarAyristirici.Dogrula(AnahtarAyristirici.KuralTabanli(AnahtarAyristirici.WordMetni(d.Icerik))).Sorular;
        var aSorulari = a is not null ? Ayir(a) : kayitli.Select(m => new SoruOnerisi(m.SoruNo, m.Metin,
            m.SeceneklerJson is null ? [] : JsonSerializer.Deserialize<List<SecenekOnerisi>>(m.SeceneklerJson, Json) ?? [], "", null, false, null)).ToList();
        var aBolumu = a is not null ? Bolum(a) : "\n\n=== A KİTAPÇIĞI ===\n" + string.Join("\n", aSorulari.Select(s =>
            $"{s.SoruNo}. {s.Metin}\n{string.Join("\n", s.Secenekler.Select(x => $"{x.Harf}) {x.Metin}"))}"));
        var digerBolumu = Bolum(diger);
        var mesaj = $"Ders: {ders.Kod} {ders.Ad}. Sınav: {SinavAnahtari.Ad(sinav)}. {istek.Kitapcik} kitapçığının ilk {istek.SoruSayisi} (çoktan seçmeli) " +
                    $"sorusunu A kitapçığıyla eşleştir. {string.Join(" ", ekSirasi)}{aBolumu}{digerBolumu}";

        // Metin karşılaştırması: Deneme sağlayıcısının yanıtı ve yapay zekâ önerisinin çapraz denetimi
        var digerSorulari = Ayir(diger);
        var yerel = KitapcikEslestirici.KuralTabanli(aSorulari, digerSorulari);
        YzSonucu sonuc;
        List<KitapcikSoruOnerisi> sorular;
        List<string> uyarilar;
        try
        {
            sonuc = await yz.CalistirAsync("Kitapçık eşleştirme", KitapcikEslestirici.Talimat, mesaj, kimlik, KitapcikEslestirici.Sema(),
                ders.Id, sinav.Id, iptal, ekler.Count == 0 ? null : ekler, yerel);
            (sorular, uyarilar) = KitapcikEslestirici.Dogrula(sonuc.Metin, istek.SoruSayisi);
        }
        catch (YzHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }
        if (aSorulari.Count > 0 && digerSorulari.Count > 0)
            sorular = KitapcikEslestirici.Denetle(sorular, KitapcikEslestirici.Dogrula(yerel, istek.SoruSayisi).Sorular);
        if (ekler.Count > 0 && (await yz.AyarAsync()).Saglayici == YzSaglayiciTuru.Deneme)
            uyarilar.Insert(0, "Deneme sağlayıcısı PDF okuyamaz; eşleştirme için Gemini/Claude seçilmeli veya Word dosyası yüklenmelidir.");

        var oneri = new KitapcikOnerisi(istek.Kitapcik, sorular, uyarilar, sonuc.Model, sonuc.CagriId, DateTime.UtcNow);
        diger.OneriJson = JsonSerializer.Serialize(oneri, Json);
        diger.OneriCagriId = sonuc.CagriId;
        await db.SaveChangesAsync(CancellationToken.None);
        HttpContext.IslemAyrintisi($"{istek.Kitapcik} kitapçığı: {sorular.Count(s => s.AnaSoruNo is not null)}/{istek.SoruSayisi} soru eşleşti; " +
                                   $"model {sonuc.Model}, çağrı #{sonuc.CagriId}");
        return oneri;
    }

    private static SoruDosyasiBilgisi Bilgi(SoruDosyasi d) => new(d.DosyaAdi, d.MimeTuru, d.Icerik.Length, d.YuklemeTarihi, d.YukleyenAdi,
        d.OneriJson is null || d.Kitapcik != 'A' ? null : JsonSerializer.Deserialize<AnahtarOnerisi>(d.OneriJson, Json),
        d.OneriJson is null || d.Kitapcik == 'A' ? null : JsonSerializer.Deserialize<KitapcikOnerisi>(d.OneriJson, Json));
}

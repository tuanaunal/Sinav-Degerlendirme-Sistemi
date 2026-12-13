using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Api.Controllers;

public record AnalizGenelBilgi(
    string DersKodu, string DersAdi, string AkademikYil, string Donem, string Tur, string Format,
    int SoruSayisi, decimal MaksimumPuan, int KitapcikSayisi, DateOnly? Tarih, string SinavAdi = "", string Yol = "");

public record DagilimAraligi(string Etiket, int Alt, int Ust, int Sayi);

/// <summary>Klasik: karma sınavda açık uçlu soru (şık analizi yoktur; başarı = ortalama puan / soru puanı).</summary>
public record SoruAnalizi(
    int SoruNo, decimal Puan, string? DogruCevap, decimal BasariOrani, decimal OrtalamaPuan,
    int Dogru, int Yanlis, int Bos, Dictionary<string, decimal> SikOranlari, bool Iptal = false, bool Klasik = false,
    decimal? Guclik = null, decimal? AyirtEdicilik = null, List<PuanDilimi>? PuanDagilimi = null);

/// <summary>
/// Öğrenme çıktısı analizi. Durum: Olculmedi (soru yok ya da cevap yok), YetersizVeri (öğrenci sayısı eşiğin altında),
/// Basarili veya HedefAltinda. ToplamPuan: bir öğrencinin bu çıktıdan alabileceği puan (paylarla). Detay: hesabın soru dökümü.
/// </summary>
public record CiktiAnalizi(int SiraNo, string Aciklama, List<int> Sorular, decimal? BasariOrani,
    string Durum = "", decimal ToplamPuan = 0, int OgrenciSayisi = 0, List<CiktiSoruKatkisi>? Detay = null);
public record HarfSayisi(string Harf, string Durum, int Sayi);
public record OgrenciSecenegi(int SonucId, string OgrenciNo, string AdSoyad, bool SinavaGirdi);

public record SinavAnaliziYaniti(
    AnalizGenelBilgi Genel, OzetIstatistik Ozet, decimal? BasariOrani, int GecmeSiniri,
    List<DagilimAraligi> PuanDagilimi, List<SoruAnalizi> Sorular, List<CiktiAnalizi> Ciktilar,
    List<HarfSayisi> HarfDagilimi, List<OgrenciSecenegi> Ogrenciler, List<ProgramCiktisiAnalizi>? ProgramCiktilari = null,
    MaddeAnaliziOzeti? MaddeAnalizi = null, CiktiEsikleri? Esikler = null, bool KimlikGizli = false,
    List<OrnekKagit>? OrnekKagitlar = null);

public record OrnekSayisi(int Sayi);

/// <summary>Yüksek, orta (medyana en yakın) ve düşük başarıyı temsil eden örnek kâğıt (İÖK); Duzey: Yuksek, Orta, Dusuk.</summary>
public record OrnekKagit(string Duzey, int SonucId, string OgrenciNo, string AdSoyad, decimal Puan);

/// <summary>Bir başarı grubunun örnek kâğıtları (Duzey: Yuksek, Orta, Dusuk) ve seçim kuralı.</summary>
public record OrnekKagitGrubu(string Duzey, string Ad, string Kural, List<OgrenciAnalizi> Kagitlar);
/// <summary>
/// Seçilebilir sayıda örnek kâğıt: her kâğıtta öğrencinin soru soru cevabı, doğru cevap, doğru/yanlış/boş ve puanı. Sayi: grup başına
/// gerçekte seçilen kâğıt (sınava girenler azsa istenenden az olabilir). Puanlar 100 üzerindendir.
/// </summary>
public record OrnekKagitlarYaniti(int Istenen, int Sayi, int Giren, decimal Medyan, decimal MaksimumPuan, bool KimlikGizli, List<OrnekKagitGrubu> Gruplar);

public record OgrenciSorusu(int SoruNo, string? Verilen, string? DogruCevap, bool? DogruMu, decimal Puan, decimal MaksPuan);
public record OgrenciAnalizi(
    int SonucId, string OgrenciNo, string AdSoyad, bool SinavaGirdi, char? Kitapcik,
    decimal HamPuan, decimal? DuzeltilmisPuan, string? HarfNotu, decimal Eklemeler, List<OgrenciSorusu> Sorular,
    List<OgrenciCiktiBasarisi>? Ciktilar = null, bool KimlikGizli = false);

/// <summary>Sınav Başarı Analiz Raporu: özet istatistikler, puan dağılımı, soru ve şık analizi, öğrenme çıktısı başarısı.</summary>
[ApiController]
[Route("api/sinavlar/{id:int}/analiz")]
[Authorize(Policy = Yetki.Okuyucu)]
public class AnalizController(SdsDbContext db, IslemGunlugu gunluk, YzServisi yz) : ControllerBase
{
    /// <summary>
    /// Sınav analizi. Dersin eğitmeni öğrencileri kimlikleriyle görür; bölüm başkanı ve dekanlık için öğrenci kimlikleri gizlenir
    /// (yönerge: toplu raporlarda öğrenci kimlikleri gizlenir).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<SinavAnaliziYaniti>> Getir(int id)
    {
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return await GonderilmediMiAsync(id) ? StatusCode(403, new { mesaj = BirimErisimi.GonderilmediHatasi, gonderilmedi = true })
            : NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Analiz için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        return await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId())
            ? analiz
            : Gizle(analiz);
    }

    /// <summary>Sınav kullanıcının görebildiği bir derste ama raporu henüz bölüm başkanlığına gönderilmemiş mi</summary>
    private async Task<bool> GonderilmediMiAsync(int sinavId)
    {
        var dersler = await db.GorulebilirDerslerAsync(User.KullaniciId());
        return await db.Sinavlar.AnyAsync(s => s.Id == sinavId && dersler.Any(d => d.Id == s.DersId));
    }

    private static SinavAnaliziYaniti Gizle(SinavAnaliziYaniti a)
    {
        var g = new KimlikGizleyici();
        return a with
        {
            Ogrenciler = g.Gizle(a.Ogrenciler),
            OrnekKagitlar = a.OrnekKagitlar?.Select(o => o with { OgrenciNo = g.No(o.OgrenciNo), AdSoyad = g.Ad(o.OgrenciNo, o.AdSoyad) }).ToList(),
            KimlikGizli = true,
        };
    }

    /// <summary>Seçilen öğrencinin her soruya verdiği cevap ve aldığı puan (A kitapçığı sırasıyla).</summary>
    [HttpGet("ogrenci/{sonucId:int}")]
    public async Task<ActionResult<OgrenciAnalizi>> Ogrenci(int id, int sonucId)
    {
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var s = await db.SinavSonuclari.AsNoTracking().Include(x => x.Ogrenci).Include(x => x.Eklemeler).Include(x => x.SoruCevaplari)
            .FirstOrDefaultAsync(x => x.Id == sonucId && x.SinavId == id);
        if (s is null) return NotFound(new { mesaj = "Öğrenci bulunamadı." });

        var sorular = await db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == id).OrderBy(q => q.SoruNo).ToListAsync();
        var anahtarA = await db.KitapcikSorulari.AsNoTracking().Where(k => k.SinavId == id && k.Kitapcik == 'A')
            .ToDictionaryAsync(k => k.SoruNo, k => k.DogruCevap);
        var harfler = (await KuralServisi.SinavIcinAsync(db, sinav)).Harfler;

        decimal? duzeltilmis = s.SinavaGirdi ? s.DuzeltilmisPuan(sinav.MaksimumPuan) : null;
        var detay = sorular.Select(q =>
        {
            var c = s.SoruCevaplari.FirstOrDefault(x => x.SoruNo == q.SoruNo);
            return new OgrenciSorusu(q.SoruNo, c?.VerilenCevap?.ToString(), anahtarA.GetValueOrDefault(q.SoruNo), c?.DogruMu, c?.Puan ?? 0, q.Puan);
        }).ToList();

        // Öğrenci bazlı çıktı başarısı (paylarla; eşik kural sürümünden)
        var kural = await KuralServisi.SinavIcinAsync(db, sinav);
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking().Where(c => c.DersId == sinav.DersId).OrderBy(c => c.SiraNo).ToListAsync();
        var eslesme = await db.SoruOgrenmeCiktilari.AsNoTracking().Where(e => e.SinavId == id).ToListAsync();
        var ogrenciCiktilari = s.SinavaGirdi ? CiktiHesabi.Ogrenci(ciktilar, eslesme, sorular, s, CiktiHesabi.Esikler(kural)) : [];

        var egitmen = await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId());
        return new OgrenciAnalizi(s.Id, egitmen ? s.Ogrenci.OgrenciNo : KimlikGizleyici.MaskeliNo(s.Ogrenci.OgrenciNo),
            egitmen ? s.Ogrenci.AdSoyad : "(kimlik gizli)", s.SinavaGirdi, s.Kitapcik, s.HamPuan, duzeltilmis,
            duzeltilmis is { } d ? HarfNotu.Bul(d * 100 / sinav.MaksimumPuan, harfler)?.Harf : null,
            s.Eklemeler.Sum(e => e.Puan), detay, ogrenciCiktilari, !egitmen);
    }

    /// <summary>
    /// Örnek kâğıtlar: yüksek, orta ve düşük başarı gruplarının her birinden seçilen sayıda (1-10) öğrencinin kâğıdı; cevaplar,
    /// doğru cevaplar, doğru/yanlış ve puanlar. Sayı verilmezse öğretim elemanının sınav için kaydettiği sayı kullanılır. Dersin eğitmeni kimlikleri görür, diğerleri için gizlidir.
    /// </summary>
    [HttpGet("ornek-kagitlar")]
    public async Task<ActionResult<OrnekKagitlarYaniti>> OrnekKagitlar(int id, [FromQuery(Name = "sayi")] int? istenen = null)
    {
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Örnek kâğıtlar için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });
        var sayi = istenen ?? sinav.OrnekKagitSayisi;
        if (sayi is < 1 or > SinavAnalizServisi.EnFazlaOrnek)
            return BadRequest(new { mesaj = $"Grup başına örnek kâğıt sayısı 1 ile {SinavAnalizServisi.EnFazlaOrnek} arasında olmalıdır." });
        var girenler = (await db.SinavSonuclari.AsNoTracking().Include(s => s.Ogrenci).Include(s => s.Eklemeler)
            .Where(s => s.SinavId == id).ToListAsync()).Where(s => s.SinavaGirdi).ToList();
        var (n, medyan, secim) = SinavAnalizServisi.OrnekSecimi(girenler, sinav.MaksimumPuan, sayi);
        var gruplar = new List<OrnekKagitGrubu>();
        foreach (var (duzey, ad, kural) in new[]
        {
            ("Yuksek", "Yüksek başarı", $"En yüksek puanı alan {n} öğrenci"),
            ("Orta", "Orta başarı", $"Medyana ({medyan:0.##}) en yakın {n} öğrenci"),
            ("Dusuk", "Düşük başarı", $"En düşük puanı alan {n} öğrenci"),
        })
        {
            var kagitlar = new List<OgrenciAnalizi>();
            foreach (var x in secim.Where(x => x.Duzey == duzey))
                if ((await Ogrenci(id, x.Sonuc.Id)).Value is { } o) kagitlar.Add(o);
            gruplar.Add(new OrnekKagitGrubu(duzey, ad, kural, kagitlar));
        }
        var egitmen = await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId());
        return new OrnekKagitlarYaniti(sayi, n, girenler.Count, medyan, sinav.MaksimumPuan, !egitmen, gruplar);
    }

    /// <summary>
    /// Öğretim elemanının seçtiği grup başına örnek kâğıt sayısını sınava kaydeder; Sınav Raporu ve Örnek Kâğıt Raporu bu sayıyla
    /// hazırlanır. Raporu gönderilmiş sınavda değişmez (<see cref="RaporKilidi"/>).
    /// </summary>
    [HttpPut("ornek-kagitlar/sayi")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    public async Task<IActionResult> OrnekSayisiKaydet(int id, OrnekSayisi istek)
    {
        var sinav = await db.Sinavlar.FirstOrDefaultAsync(s => s.Id == id);
        if (sinav is null || !await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId())) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (istek.Sayi is < 1 or > SinavAnalizServisi.EnFazlaOrnek)
            return BadRequest(new { mesaj = $"Grup başına örnek kâğıt sayısı 1 ile {SinavAnalizServisi.EnFazlaOrnek} arasında olmalıdır." });
        sinav.OrnekKagitSayisi = istek.Sayi;
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>
    /// Örnek kâğıt raporu (PDF, Word veya Excel; varsayılan PDF): seçim kuralı, özet tablo ve her kâğıdın soru soru dökümü.
    /// Eğitmen için kimlikli (işlem kaydına yazılır), diğer roller için kimlikler gizlidir.
    /// </summary>
    [HttpGet("ornek-kagitlar/rapor")]
    public async Task<IActionResult> OrnekKagitRaporu(int id, int? sayi = null, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var yanit = await OrnekKagitlar(id, sayi);
        if (yanit.Value is not { } ok) return yanit.Result!;
        var sinav = (await db.Sinavlar.AsNoTracking().FirstAsync(s => s.Id == id));
        var ders = await RaporImzalari.DersiAsync(db, sinav.DersId);
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporIcerikleri.OrnekKagitlar(ders, analiz, ok) with { Imzalar = [RaporImzalari.Sorumlu(ders)] }, b);
        if (!ok.KimlikGizli)
            await gunluk.YazAsync(IslemKategorisi.Sinav, "Örnek kâğıt raporu indirildi", await SinavHedefi(sinav),
                $"Grup başına {ok.Sayi} kâğıt ({RaporBicimleri.Uzanti(b).ToUpperInvariant()})", sinav.DersId, sinav.Id);
        return File(icerik, mime, ad);
    }

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu (varsayılan Excel: Analiz, Liste, İÖK Kâğıt sayfaları; bicim=pdf veya docx).</summary>
    /// <remarks>
    /// Öğrenci kimlikleri varsayılan olarak gizlidir. <paramref name="kimlik"/>=acik ile kimlikli form yalnızca dersin eğitmenince
    /// (kendi arşivi ve örnek kâğıtları bulmak için) indirilebilir; bu indirme işlem kaydına yazılır.
    /// </remarks>
    [HttpGet("~/api/sinavlar/{id:int}/resmi-form")]
    public async Task<IActionResult> ResmiForm(int id, string? kimlik = null, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim, RaporBicimi.Excel) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Form için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });
        var acik = string.Equals(kimlik, "acik", StringComparison.OrdinalIgnoreCase);
        if (acik)
        {
            if (!await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId()))
                return StatusCode(403, new { mesaj = "Kimlikli form yalnızca dersin öğretim elemanlarınca indirilebilir." });
            await gunluk.YazAsync(IslemKategorisi.Sinav, "Kimlikli resmî form indirildi", await SinavHedefi(sinav), sinavId: sinav.Id, dersId: sinav.DersId);
        }
        var (icerik, mime, ad) = await FormAsync(sinav, acik, b);
        return File(icerik, mime, ad);
    }

    /// <summary>
    /// Öğrenci performans raporu (PDF, Word veya Excel; varsayılan PDF): öğrencinin puanları, soru soru cevapları ve sınıf
    /// karşılaştırması, öğrenme çıktısı başarısı. Bireysel rapor olduğu için kimliklidir; yalnızca dersin eğitmenince indirilir ve
    /// işlem kaydına yazılır.
    /// </summary>
    [HttpGet("ogrenci/{sonucId:int}/rapor")]
    public async Task<IActionResult> OgrenciRaporu(int id, int sonucId, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (!await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId()))
            return StatusCode(403, new { mesaj = "Öğrenci performans raporu yalnızca dersin öğretim elemanlarınca indirilebilir." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Rapor için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });
        var detay = await Ogrenci(id, sonucId);
        if (detay.Value is not { } o) return detay.Result!;
        if (!o.SinavaGirdi) return BadRequest(new { mesaj = "Öğrenci sınava girmediği için performans raporu üretilemez." });
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        var ders = await RaporImzalari.DersiAsync(db, sinav.DersId);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporIcerikleri.Ogrenci(ders, analiz, o, sinav.MaksimumPuan) with { Imzalar = [RaporImzalari.Sorumlu(ders)] }, b);
        await gunluk.YazAsync(IslemKategorisi.Sinav, "Öğrenci performans raporu indirildi", await SinavHedefi(sinav),
            $"{o.OgrenciNo} {o.AdSoyad} ({RaporBicimleri.Uzanti(b).ToUpperInvariant()})", sinav.DersId, sinav.Id);
        return File(icerik, mime, ad);
    }

    /// <summary>
    /// Sınav raporu (PDF, Word veya Excel; varsayılan PDF). Ekrandaki sınav analiziyle aynı veriden üretilir; toplu rapor olduğu
    /// için öğrenci kimlikleri gizlidir. Değerlendirme metni kayıtlıysa o, değilse otomatik metin; yalnızca kabul edilmiş öneriler.
    /// kisim verilirse raporun yalnızca o bölümü (ör. soru-analizi) ayrı belge olarak indirilir.
    /// </summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> SinavRaporu(int id, string? bicim = null, string? kisim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Rapor için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        var oneriler = await db.IyilestirmeOnerileri.AsNoTracking()
            .Where(o => o.SinavId == id && (o.Durum == OneriDurumu.Kabul || o.Durum == OneriDurumu.Duzenlendi)).OrderBy(o => o.Sira).ToListAsync();
        var metin = sinav.DegerlendirmeMetni ?? ResmiFormUretici.OtomatikDegerlendirme(analiz);
        var ders = await RaporImzalari.DersiAsync(db, sinav.DersId);
        if (RaporIcerikleri.Sinav(ders, analiz, metin, oneriler).Kisim(kisim) is not { } rapor) return BadRequest(new { mesaj = RaporBelgesi.KisimHatasi });
        rapor = rapor with { Imzalar = await RaporImzalari.DersAsync(db, ders) };
        var (icerik, mime, ad) = RaporCizici.Ciz(rapor, b);
        return File(icerik, mime, ad);
    }

    /// <summary>Resmî form: Excel'de bölümün çok sayfalı formu, PDF ve Word'de aynı içeriğin tek belge hali.</summary>
    private async Task<(byte[] Icerik, string Mime, string Ad)> FormAsync(Sinav sinav, bool kimlikAcik, RaporBicimi b)
    {
        if (b != RaporBicimi.Excel) return RaporCizici.Ciz(await ResmiFormUretici.BelgeAsync(db, sinav, kimlikAcik), b);
        var (icerik, ad) = await ResmiFormUretici.UretAsync(db, sinav, kimlikAcik);
        return (icerik, RaporBicimleri.Mime(b), ad);
    }

    private async Task<string> SinavHedefi(Sinav sinav)
    {
        var d = await db.Dersler.AsNoTracking().Where(x => x.Id == sinav.DersId).Select(x => new { x.Kod, x.Ad }).FirstAsync();
        return $"{d.Kod} {d.Ad} / {SinavAnahtari.Ad(sinav)}";
    }

    /// <summary>Kayıtlı "Sınavın Değerlendirmesi" metni ve istatistiklerden üretilen öneri metni.</summary>
    [HttpGet("~/api/sinavlar/{id:int}/degerlendirme")]
    public async Task<ActionResult<DegerlendirmeMetni>> Degerlendirme(int id)
    {
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Değerlendirme için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        return new DegerlendirmeMetni(sinav.DegerlendirmeMetni, ResmiFormUretici.OtomatikDegerlendirme(analiz), sinav.DegerlendirmeYazan,
            sinav.DegerlendirmeTarihi is { } t ? DateTime.SpecifyKind(t, DateTimeKind.Utc) : null, sinav.DegerlendirmeYzModeli);
    }

    /// <summary>
    /// Yapay zekâ "Sınavın Değerlendirmesi" taslağı yazar (yönerge: yapay zekâ analiz ve değerlendirmede öneride bulunur, nihai
    /// karar öğretim elemanınındır). Yalnızca sınav istatistikleri gönderilir, öğrenci kimliği gönderilmez. Taslaktaki sayılar
    /// gerçek analizle karşılaştırılır; taslak kaydedilmez, öğretim elemanı düzenleyip kaydeder.
    /// </summary>
    [HttpPost("~/api/sinavlar/{id:int}/degerlendirme/taslak")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Değerlendirme taslağı yapay zekâ ile üretildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<DegerlendirmeTaslakYaniti>> DegerlendirmeTaslagiUret(int id, CancellationToken iptal)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Değerlendirme için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        if (analiz.Ozet.Giren == 0) return BadRequest(new { mesaj = "Sınava giren öğrenci yok; değerlendirilecek veri bulunmuyor." });
        var ders = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == sinav.DersId, iptal);
        var ozet = OneriUretici.VeriOzeti($"Ders: {ders.Kod} {ders.Ad}. Sınav: {SinavAnahtari.Ad(sinav)} ({sinav.Format}). " +
            $"Kayıtlı öğrenci {analiz.Ozet.Toplam}, giren {analiz.Ozet.Giren}. Medyan {analiz.Ozet.Medyan:0.##}, standart sapma {analiz.Ozet.StandartSapma:0.##}.", analiz);
        YzSonucu sonuc;
        DenetlenmisTaslak t;
        try
        {
            var kimlik = await KimlikHazirlayici.SinavIcinAsync(db, sinav, iptal);
            async Task<YzSonucu> Uret() => await yz.CalistirAsync(DegerlendirmeTaslagi.Amac, DegerlendirmeTaslagi.Talimat, ozet, kimlik,
                DegerlendirmeTaslagi.Sema(), ders.Id, sinav.Id, iptal, denemeYaniti: DegerlendirmeTaslagi.KuralTabanli(analiz));
            sonuc = await Uret();
            t = DegerlendirmeTaslagi.Denetle(sonuc.Metin, analiz);
            if (!DegerlendirmeTaslagi.MetinTamMi(t.Metin))
            {
                sonuc = await Uret();
                t = DegerlendirmeTaslagi.Denetle(sonuc.Metin, analiz);
                if (!DegerlendirmeTaslagi.MetinTamMi(t.Metin)) throw new YzHatasi("Yapay zekâ metni yarım bıraktı; lütfen yeniden deneyin.");
            }
        }
        catch (YzHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }
        var denetlenen = t.Dayanaklar.Count + t.MetinDenetimleri.Count;
        HttpContext.IslemAyrintisi($"{t.Metin.Length} karakter; {denetlenen} sayı denetlendi, {t.Tutarsizliklar.Count} tutarsız; model {sonuc.Model}, çağrı #{sonuc.CagriId}");
        return new DegerlendirmeTaslakYaniti(t.Metin, sonuc.Model, sonuc.CagriId, t.Tutarsizliklar.Count == 0, t.Tutarsizliklar, denetlenen);
    }

    /// <summary>
    /// Değerlendirme metnini dersin ekibi (sorumlu ve yardımcı öğretim elemanları) yazar; bölüm başkanı ve dekanlık okur. Yönerge
    /// (yardımcı öğretim elemanı): sınav girişi ve değerlendirmesinde sorumluya yardım eder. Son kaydeden ve zamanı saklanır, her kayıt
    /// işlem kaydına yazılır.
    /// </summary>
    [HttpPut("~/api/sinavlar/{id:int}/degerlendirme")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Sınav değerlendirme metni kaydedildi", IslemHedefi.Sinav)]
    public async Task<IActionResult> DegerlendirmeKaydet(int id, DegerlendirmeKaydi kayit)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var metin = kayit.Metin?.Trim();
        if (metin?.Length > 4000) return BadRequest(new { mesaj = "Değerlendirme metni en fazla 4000 karakter olabilir." });
        var izlenen = await db.Sinavlar.FirstAsync(s => s.Id == id);
        var onceki = izlenen.DegerlendirmeYazan;
        var yazan = (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd;
        var gorev = await db.SorumluMuAsync(sinav.DersId, User.KullaniciId()) ? "sorumlu" : "yardımcı";
        izlenen.DegerlendirmeMetni = string.IsNullOrEmpty(metin) ? null : metin;
        izlenen.DegerlendirmeYazan = izlenen.DegerlendirmeMetni is null ? null : yazan;
        izlenen.DegerlendirmeTarihi = izlenen.DegerlendirmeMetni is null ? null : DateTime.UtcNow;
        // Yapay zekâ taslağından yazıldıysa: çağrı bu sınava ait, başarılı bir taslak çağrısı olmalı; model kaydedilir
        YzCagrisi? cagri = null;
        if (kayit.YzCagriId is { } cid && izlenen.DegerlendirmeMetni is not null)
        {
            cagri = await db.YzCagrilari.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cid && c.SinavId == id && c.Basarili && c.Amac == DegerlendirmeTaslagi.Amac);
            if (cagri is null) return BadRequest(new { mesaj = "Yapay zekâ taslağı bu sınava ait değil." });
        }
        izlenen.DegerlendirmeYzCagriId = cagri?.Id;
        izlenen.DegerlendirmeYzModeli = cagri is null ? null : cagri.YanitModeli ?? cagri.IstenenModel;
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi((izlenen.DegerlendirmeMetni is null ? "Metin temizlendi (otomatik metin kullanılacak)" : $"{metin!.Length} karakter")
                                   + $"; kaydeden: {gorev}" + (onceki is not null && onceki != yazan ? $"; önceki yazan: {onceki}" : "")
                                   + (cagri is null ? "" : $"; yapay zekâ taslağından ({izlenen.DegerlendirmeYzModeli}, çağrı #{cagri.Id})"));
        return NoContent();
    }
}

/// <summary>YzModeli: kayıtlı metin yapay zekâ taslağından yazıldıysa taslağı üreten model.</summary>
public record DegerlendirmeMetni(string? Kayitli, string Otomatik, string? Yazan = null, DateTime? Tarih = null, string? YzModeli = null);
/// <summary>YzCagriId: metin yapay zekâ taslağından düzenlendiyse taslağın çağrı kaydı.</summary>
public record DegerlendirmeKaydi(string? Metin, long? YzCagriId = null);
/// <summary>Denetlenmiş taslak: Tutarli = metindeki ve dayanaklardaki bütün sayılar analizle uyuşuyor.</summary>
public record DegerlendirmeTaslakYaniti(string Metin, string Model, long CagriId, bool Tutarli, List<string> Tutarsizliklar, int DenetlenenSayi);

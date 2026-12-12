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

/// <summary>Plan: dönem notunu oluşturan bileşenler (plan yoksa yönetmelikteki vize ve final).</summary>
public record DonemGenelBilgi(
    string DersKodu, string DersAdi, string AkademikYil, string Donem, string OgretimTuru, int Sinif, List<string> Egitmenler,
    int VizeAgirligi, int FinalAgirligi, int FinalAltSiniri, int GecmeSiniri, List<PlanBileseni>? Plan = null, bool OzelPlan = false,
    int KuralSurumNo = 0, string? KuralYururluk = null);

/// <summary>Grup: AraSinav, DonemSonu veya Bonus. GrupIci: grup içi yüzde; Etkin: dönem notuna yansıyan yüzde. Bonusta Agirlik en fazla ek puandır.</summary>
public record PlanBileseni(string Ad, string Tur, int Agirlik, string Grup = "AraSinav", decimal GrupIci = 0, decimal Etkin = 0);
public record BilesenPuani(string Ad, decimal? Puan);

public record DonemOzeti(
    int Toplam, decimal? AgirlikliOrtalama, decimal? Medyan, decimal? StandartSapma, decimal? EnDusuk, decimal? EnYuksek,
    decimal? BasariOrani, int Basarili, int SartliGecen, int Basarisiz, decimal? OrtalamaKatsayi);

public record DonemSinavIstatistigi(
    string Sinav, string Format, DateOnly? Tarih, int SoruSayisi, int Toplam, int Giren,
    decimal? Ortalama, decimal? Medyan, decimal? StandartSapma, decimal? EnDusuk, decimal? EnYuksek, decimal? BasariOrani, string Yol = "");

/// <summary>Bir öğrencinin dönem sonucu. Etkin sınav: bütünlemeye girdiyse bütünleme, girmediyse final.</summary>
public record DonemOgrencisi(
    string OgrenciNo, string AdSoyad, decimal? Vize, decimal? Final, decimal? Butunleme, bool ButunlemeListesinde,
    string? EtkinSinav, decimal Agirlikli, string Harf, string Durum, string? Aciklama, List<BilesenPuani>? Bilesenler = null,
    decimal? AraGrup = null, decimal? DonemSonuGrup = null, decimal? Bonus = null);

public record CiktiSinavBasarisi(string Sinav, int SoruSayisi, decimal? Basari);
public record DonemCiktisi(int SiraNo, string Aciklama, List<CiktiSinavBasarisi> Sinavlar, decimal? DonemBasarisi);

public record DonemAnaliziYaniti(
    DonemGenelBilgi Genel, DonemOzeti Ozet, List<DonemSinavIstatistigi> Sinavlar, List<HarfSayisi> HarfDagilimi,
    List<DagilimAraligi> PuanDagilimi, List<DonemOgrencisi> Ogrenciler, List<DonemCiktisi> Ciktilar,
    List<ProgramCiktisiAnalizi>? ProgramCiktilari = null);

/// <summary>Dönem Analiz Raporu: ağırlıklı ortalama, harf notları ve 4 sayfalık Excel çıktısı.</summary>
[ApiController]
[Route("api/dersler/{id:int}/donem")]
[Authorize(Policy = Yetki.Okuyucu)]
public class DonemController(SdsDbContext db, IslemGunlugu gunluk, YzServisi yz) : ControllerBase
{
    /// <summary>Dönem analizi; bölüm başkanı ve dekanlık için öğrenci kimlikleri gizlenir.</summary>
    [HttpGet]
    public async Task<ActionResult<DonemAnaliziYaniti>> Getir(int id)
    {
        var (ders, hata) = await DersAsync(id);
        if (hata is not null) return hata;
        try
        {
            var a = await DonemAnalizServisi.HesaplaAsync(db, ders!);
            return await db.EgitmenMiAsync(ders!.Id, User.KullaniciId()) ? a : a with { Ogrenciler = new KimlikGizleyici().Gizle(a.Ogrenciler) };
        }
        catch (InvalidOperationException e) when (e.Message == DonemAnalizServisi.AgirlikHatasi) { return BadRequest(new { mesaj = e.Message }); }
    }

    /// <summary>Dönem raporu Excel'i; öğrenci kimlikleri gizlidir, kimlik=acik yalnızca dersin eğitmenine açıktır ve kaydedilir.</summary>
    [HttpGet("excel")]
    public async Task<IActionResult> Excel(int id, string? kimlik = null)
    {
        var (ders, hata) = await DersAsync(id);
        if (hata is not null) return hata;
        var acik = string.Equals(kimlik, "acik", StringComparison.OrdinalIgnoreCase);
        if (acik && !await db.EgitmenMiAsync(ders!.Id, User.KullaniciId()))
            return StatusCode(403, new { mesaj = "Kimlikli rapor yalnızca dersin öğretim elemanlarınca indirilebilir." });
        try
        {
            var analiz = await DonemAnalizServisi.HesaplaAsync(db, ders!);
            if (acik) await gunluk.YazAsync(IslemKategorisi.Ders, "Kimlikli dönem raporu indirildi", $"{ders!.Kod} {ders.Ad}", dersId: ders.Id);
            else analiz = analiz with { Ogrenciler = new KimlikGizleyici().Gizle(analiz.Ogrenciler) };
            var (icerik, ad) = DonemRaporUretici.Uret(analiz, (await RaporImzalari.DersiAsync(db, id)).Bolum.Ad, !acik);
            return File(icerik, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ad);
        }
        catch (InvalidOperationException e) when (e.Message == DonemAnalizServisi.AgirlikHatasi) { return BadRequest(new { mesaj = e.Message }); }
    }

    /// <summary>
    /// Dönem değerlendirme raporu (PDF, Word veya Excel; varsayılan PDF). Öğrenci kimlikleri gizlidir; kimlik=acik yalnızca dersin
    /// eğitmenine açıktır ve işlem kaydına yazılır. kisim verilirse raporun yalnızca o bölümü indirilir.
    /// </summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor(int id, string? bicim = null, string? kimlik = null, string? kisim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var (ders, hata) = await DersAsync(id);
        if (hata is not null) return hata;
        var acik = string.Equals(kimlik, "acik", StringComparison.OrdinalIgnoreCase);
        if (acik && !await db.EgitmenMiAsync(ders!.Id, User.KullaniciId()))
            return StatusCode(403, new { mesaj = "Kimlikli rapor yalnızca dersin öğretim elemanlarınca indirilebilir." });
        try
        {
            var analiz = await DonemAnalizServisi.HesaplaAsync(db, ders!);
            var raporDersi = await RaporImzalari.DersiAsync(db, id);
            var gorunen = acik ? analiz : analiz with { Ogrenciler = new KimlikGizleyici().Gizle(analiz.Ogrenciler) };
            if (RaporIcerikleri.Donem(raporDersi, gorunen, !acik, await SonYorumAsync(ders!)).Kisim(kisim) is not { } rapor) return BadRequest(new { mesaj = RaporBelgesi.KisimHatasi });
            if (acik) await gunluk.YazAsync(IslemKategorisi.Ders, "Kimlikli dönem raporu indirildi", $"{ders!.Kod} {ders.Ad}", RaporBicimleri.Uzanti(b).ToUpperInvariant(), dersId: ders.Id);
            var (icerik, mime, ad) = RaporCizici.Ciz(rapor with { Imzalar = await RaporImzalari.DersAsync(db, raporDersi) }, b);
            return File(icerik, mime, ad);
        }
        catch (InvalidOperationException e) when (e.Message == DonemAnalizServisi.AgirlikHatasi) { return BadRequest(new { mesaj = e.Message }); }
    }

    /// <summary>Ders öğrenme çıktısı raporu (PDF, Word veya Excel; varsayılan PDF). Öğrenci kimliği içermez.</summary>
    [HttpGet("cikti-raporu")]
    public async Task<IActionResult> CiktiRaporu(int id, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var (ders, hata) = await DersAsync(id);
        if (hata is not null) return hata;
        try
        {
            var analiz = await DonemAnalizServisi.HesaplaAsync(db, ders!);
            var esikler = CiktiHesabi.Esikler(await KuralServisi.DersIcinAsync(db, ders!));
            var raporDersi = await RaporImzalari.DersiAsync(db, id);
            var (icerik, mime, ad) = RaporCizici.Ciz(RaporIcerikleri.Ciktilar(raporDersi, analiz, esikler) with { Imzalar = await RaporImzalari.DersAsync(db, raporDersi) }, b);
            return File(icerik, mime, ad);
        }
        catch (InvalidOperationException e) when (e.Message == DonemAnalizServisi.AgirlikHatasi) { return BadRequest(new { mesaj = e.Message }); }
    }

    /// <summary>
    /// Son yapay zekâ dönem yorumu (kayıttan okunur ve güncel dönem analiziyle yeniden denetlenir); yoksa 204. Bölüm başkanı ve
    /// dekanlık da okur.
    /// </summary>
    [HttpGet("yorum")]
    public async Task<ActionResult<DonemYorumuYaniti>> YorumGetir(int id)
    {
        var (ders, hata) = await DersAsync(id);
        if (hata is not null) return hata;
        return await SonYorumAsync(ders!) is { } y ? y : NoContent();
    }

    /// <summary>Dersin son başarılı yapay zekâ dönem yorumu, güncel dönem analiziyle yeniden denetlenmiş; yoksa null (ekran ve rapor aynısını gösterir).</summary>
    private async Task<DonemYorumuYaniti?> SonYorumAsync(Domain.Ders ders)
    {
        var cagri = await db.YzCagrilari.AsNoTracking().Where(c => c.DersId == ders.Id && c.Amac == DonemYorumu.Amac && c.Basarili && c.YanitMetni != null)
            .OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        if (cagri is null) return null;
        var (a, onceki, _) = await YorumVerisiAsync(ders);
        try
        {
            var y = DonemYorumu.Denetle(cagri.YanitMetni!, a, onceki);
            return Yanit(y, cagri.YanitModeli ?? cagri.IstenenModel, cagri.Id, cagri.Tarih, cagri.KullaniciAdi, onceki);
        }
        catch (YzHatasi) { return null; }
    }

    /// <summary>
    /// Yapay zekâ dönem değerlendirmesi: dönem sonuçlarını (sınavlar, çıktılar, önceki dönem) yorumlar ve dönem düzeyinde iyileştirme
    /// önerileri üretir. Yalnızca dersin ekibi üretir; sayılar dönem analiziyle karşılaştırılır. Notlar değişmez.
    /// </summary>
    [HttpPost("yorum")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Dönem değerlendirmesi yapay zekâ ile yorumlandı", IslemHedefi.Ders)]
    public async Task<ActionResult<DonemYorumuYaniti>> YorumUret(int id, CancellationToken iptal)
    {
        var (ders, hata) = await DersAsync(id);
        if (hata is not null) return hata;
        if (!await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        var (a, onceki, esik) = await YorumVerisiAsync(ders!);
        if (a.Ozet.Toplam == 0) return BadRequest(new { mesaj = "Dönem değerlendirmesinde öğrenci yok." });
        YzSonucu sonuc;
        try
        {
            sonuc = await yz.CalistirAsync(DonemYorumu.Amac, DonemYorumu.Talimat, DonemYorumu.VeriOzeti(a, onceki, esik), await KimlikHazirlayici.DersIcinAsync(db, id, iptal),
                DonemYorumu.Sema(), id, null, iptal, denemeYaniti: DonemYorumu.KuralTabanli(a, onceki, esik));
        }
        catch (YzHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }
        var y = DonemYorumu.Denetle(sonuc.Metin, a, onceki);
        HttpContext.IslemAyrintisi($"{y.Oneriler.Count} öneri; {y.DenetlenenSayi} sayı denetlendi, {y.Tutarsizliklar.Count} tutarsız; model {sonuc.Model}, çağrı #{sonuc.CagriId}");
        var yazan = (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd;
        return Yanit(y, sonuc.Model, sonuc.CagriId, DateTime.UtcNow, yazan, onceki);
    }

    private static DonemYorumuYaniti Yanit(DenetlenmisDonemYorumu y, string model, long cagriId, DateTime tarih, string? yazan, OncekiDonemVerisi? onceki) =>
        new(y.Yorum, y.Oneriler, model, cagriId, DateTime.SpecifyKind(tarih, DateTimeKind.Utc), yazan, y.Tutarsizliklar.Count == 0 && y.Oneriler.All(o => o.Tutarli),
            y.Tutarsizliklar, y.DenetlenenSayi, onceki?.DonemAdi);

    /// <summary>Dönem analizi (ekrandakiyle aynı), önceki değerlendirilmiş dönem ve çıktı başarı eşiği.</summary>
    private async Task<(DonemAnaliziYaniti, OncekiDonemVerisi?, int)> YorumVerisiAsync(Domain.Ders ders)
    {
        var a = await DonemAnalizServisi.HesaplaAsync(db, ders);
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        var erisilebilir = (await BirimErisimi.RaporuAcikDersler(gorulebilir.Where(d => d.Kod == ders.Kod), User.KullaniciId()).Select(d => d.Id).ToListAsync()).ToHashSet();
        var onceki = DonemYorumu.OncekiDonem(await KarsilastirmaServisi.HesaplaAsync(db, ders, erisilebilir));
        var esik = (await KuralServisi.DersIcinAsync(db, ders)).CiktiBasariEsigi;
        return (a, onceki, esik);
    }

    private async Task<(Domain.Ders?, ActionResult?)> DersAsync(int id)
    {
        // Eğitmen, bölüm başkanı (bölümünün dersi) ve dekanlık (fakültesinin dersi) görebilir
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        var ders = await gorulebilir.AsNoTracking().Include(d => d.Sinavlar).Include(d => d.Bilesenler).Include(d => d.Egitmenler)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (ders is null) return (null, NotFound(new { mesaj = "Ders bulunamadı." }));
        // Bölüm başkanlığı ve dekanlık dönem raporunu öğretim elemanı gönderdikten sonra görür
        if (!BirimErisimi.DonemRaporuAcik(ders, User.KullaniciId())) return (null, StatusCode(403, new { mesaj = BirimErisimi.GonderilmediHatasi, gonderilmedi = true }));
        if (!DerslerController.DonemDegerlendirmeAcikMi(ders.Sinavlar, ders.Bilesenler))
            return (null, BadRequest(new { mesaj = ders.Bilesenler.Count > 0 && ders.Bilesenler.All(b => b.Tur != BilesenTuru.Vize)
                ? "Dönem değerlendirmesi için final veya bütünleme sınav girişinin tamamlanması gerekir."
                : "Dönem değerlendirmesi için vize ile final veya bütünleme sınav girişlerinin tamamlanması gerekir." }));
        return (ders, null);
    }
}

/// <summary>Yapay zekâ dönem yorumu: Tutarli = yorumdaki ve önerilerdeki bütün sayılar dönem analiziyle uyuşuyor.</summary>
public record DonemYorumuYaniti(string Yorum, List<DonemOnerisi> Oneriler, string Model, long CagriId, DateTime Tarih, string? Yazan, bool Tutarli,
    List<string> Tutarsizliklar, int DenetlenenSayi, string? OncekiDonem);

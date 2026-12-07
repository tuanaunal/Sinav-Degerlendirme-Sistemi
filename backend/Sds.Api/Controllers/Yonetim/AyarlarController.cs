using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record HarfAraligi(string Harf, decimal Katsayi, int AltSinir, int UstSinir, string Durum);

public record NotlandirmaBilgisi(
    string SemaAdi, int VizeAgirligi, int FinalAgirligi, int ButunlemeAgirligi, int FinalAltSiniri, List<HarfAraligi> Harfler,
    int SurumNo = 0, DateTime? YururlukTarihi = null, string? YururlukDonemi = null);

/// <summary>Bir kural sürümü; Durum: "Gecmis" (yerini yenisi aldı), "Yururlukte" (bugün geçerli) veya "Gelecek" (henüz yürürlükte değil).</summary>
public record KuralSurumuBilgisi(
    int Id, int SurumNo, DateTime YururlukTarihi, string YururlukDonemi, string Durum, int VizeAgirligi, int FinalAgirligi,
    int FinalAltSiniri, List<HarfAraligi> Harfler, string Aciklama, string OlusturanAdi, DateTime OlusturmaTarihi,
    int DersSayisi, bool Silinebilir, int CiktiBasariEsigi = 50, int ProgramCiktisiEsigi = 50, int CiktiMinimumOgrenci = 5);

/// <summary>Çıktı eşikleri verilmezse yürürlük dönemindeki önceki sürümün değerleri kullanılır.</summary>
public record KuralSurumuKaydi(DateTime YururlukTarihi, int VizeAgirligi, int FinalAgirligi, int FinalAltSiniri, List<HarfAraligi> Harfler, string? Aciklama,
    int? CiktiBasariEsigi = null, int? ProgramCiktisiEsigi = null, int? CiktiMinimumOgrenci = null);

/// <summary>
/// Notlandırma kuralları ve sürümleri. Okuma tüm aktif kullanıcılara açıktır (sınav girişinde gerekir). Kurallar değiştirilmez;
/// yönetici yürürlük tarihi belirterek yeni sürüm oluşturur ve her ders kendi dönemindeki sürümle değerlendirilir.
/// </summary>
[ApiController]
[Route("api/ayarlar")]
[Authorize]
public class AyarlarController(SdsDbContext db) : ControllerBase
{
    /// <summary>Bugün yürürlükte olan kurallar.</summary>
    [HttpGet("notlandirma")]
    public async Task<NotlandirmaBilgisi> Notlandirma()
    {
        var k = await KuralServisi.GuncelAsync(db);
        return new NotlandirmaBilgisi(k.SemaAdi, k.VizeAgirligi, k.FinalAgirligi, k.FinalAgirligi, k.FinalAltSiniri, Harfler(k),
            k.SurumNo, k.YururlukTarihi, KuralServisi.DonemAdi(k.YururlukAkademikYil, k.YururlukDonem));
    }

    /// <summary>Tüm sürümler (yeniden eskiye), her birinin uygulandığı ders sayısıyla.</summary>
    [HttpGet("notlandirma/surumler")]
    public async Task<List<KuralSurumuBilgisi>> Surumler()
    {
        var surumler = await db.KuralSurumleri.AsNoTracking().Include(k => k.Harfler).ToListAsync();
        var dersDonemleri = await db.Dersler.AsNoTracking().Select(d => new { d.AkademikYil, d.Donem }).ToListAsync();
        var bugun = BugununAnahtari();
        var guncel = KuralServisi.Sec(surumler, bugun);
        return surumler
            .OrderByDescending(k => Anahtar(k)).ThenByDescending(k => k.SurumNo)
            .Select(k =>
            {
                var dersSayisi = dersDonemleri.Count(d => KuralServisi.Sec(surumler, KuralServisi.DonemAnahtari(d.AkademikYil, d.Donem))?.Id == k.Id);
                var durum = Anahtar(k) > bugun ? "Gelecek" : k.Id == guncel?.Id ? "Yururlukte" : "Gecmis";
                return new KuralSurumuBilgisi(k.Id, k.SurumNo, k.YururlukTarihi, KuralServisi.DonemAdi(k.YururlukAkademikYil, k.YururlukDonem),
                    durum, k.VizeAgirligi, k.FinalAgirligi, k.FinalAltSiniri, Harfler(k), k.Aciklama, k.OlusturanAdi, k.OlusturmaTarihi,
                    dersSayisi, durum == "Gelecek" && k.SurumNo != 1, k.CiktiBasariEsigi, k.ProgramCiktisiEsigi, k.CiktiMinimumOgrenci);
            }).ToList();
    }

    /// <summary>
    /// Yeni kural sürümü. Yürürlük tarihi bugünün döneminden önceki bir döneme düşemez: geçmiş dönemlerin sonuçları yeni
    /// kurallardan etkilenmez. Harfler, katsayılar ve durumlar yönetmelikle sabittir; yalnızca aralıklar değiştirilebilir.
    /// </summary>
    [HttpPost("notlandirma/surumler")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Notlandırma kuralı sürümü oluşturuldu")]
    public async Task<ActionResult<KuralSurumuBilgisi>> SurumOlustur(KuralSurumuKaydi istek)
    {
        if (istek.VizeAgirligi is < 0 or > 100 || istek.FinalAgirligi is < 0 or > 100)
            return BadRequest(new { mesaj = "Ağırlıklar 0 ile 100 arasında olmalıdır." });
        if (istek.VizeAgirligi + istek.FinalAgirligi != 100)
            return BadRequest(new { mesaj = $"Vize ve final ağırlıklarının toplamı %100 olmalıdır (şu an %{istek.VizeAgirligi + istek.FinalAgirligi})." });
        if (istek.FinalAltSiniri is < 0 or > 100)
            return BadRequest(new { mesaj = "Final alt sınırı 0 ile 100 arasında olmalıdır." });
        var aciklama = istek.Aciklama?.Trim() ?? "";
        if (aciklama.Length is < 5 or > 500)
            return BadRequest(new { mesaj = "Değişikliğin gerekçesini veya dayanağını yazın (5-500 karakter; ör. senato kararı)." });

        var tarih = DateTime.SpecifyKind(istek.YururlukTarihi.Date, DateTimeKind.Utc);
        var yil = AkademikTakvim.AkademikYil(tarih);
        var donem = AkademikTakvim.Donem(tarih);
        if (KuralServisi.DonemAnahtari(yil, donem) < BugununAnahtari())
            return BadRequest(new { mesaj = $"Yürürlük tarihi geçmiş bir döneme ({KuralServisi.DonemAdi(yil, donem)}) düşüyor. " +
                                            "Geçmiş dönemlerin sonuçları değişmesin diye kurallar geriye dönük değiştirilemez." });

        var onceki = await KuralServisi.DonemIcinAsync(db, yil, donem);
        var ciktiEsigi = istek.CiktiBasariEsigi ?? onceki.CiktiBasariEsigi;
        var pcEsigi = istek.ProgramCiktisiEsigi ?? onceki.ProgramCiktisiEsigi;
        var minOgrenci = istek.CiktiMinimumOgrenci ?? onceki.CiktiMinimumOgrenci;
        if (ciktiEsigi is < 1 or > 100 || pcEsigi is < 1 or > 100)
            return BadRequest(new { mesaj = "Çıktı başarı eşikleri %1 ile %100 arasında olmalıdır." });
        if (minOgrenci is < 1 or > 200)
            return BadRequest(new { mesaj = "Yeterli veri için en az öğrenci sayısı 1 ile 200 arasında olmalıdır." });
        var siraliHarfler = onceki.Harfler.OrderBy(h => h.Sira).ToList();
        if (HarfAraliklariniDogrula(siraliHarfler.Select(h => h.Harf).ToList(), istek.Harfler) is { } hata)
            return BadRequest(new { mesaj = hata });

        var kullanici = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == User.KullaniciId());
        var yeni = new KuralSurumu
        {
            SurumNo = (await db.KuralSurumleri.MaxAsync(k => (int?)k.SurumNo) ?? 0) + 1,
            YururlukTarihi = tarih,
            YururlukAkademikYil = yil,
            YururlukDonem = donem,
            VizeAgirligi = istek.VizeAgirligi,
            FinalAgirligi = istek.FinalAgirligi,
            FinalAltSiniri = istek.FinalAltSiniri,
            CiktiBasariEsigi = ciktiEsigi,
            ProgramCiktisiEsigi = pcEsigi,
            CiktiMinimumOgrenci = minOgrenci,
            Aciklama = aciklama,
            OlusturanId = kullanici?.Id,
            OlusturanAdi = kullanici?.TamAd ?? "",
            Harfler = siraliHarfler.Select(h =>
            {
                var g = istek.Harfler.Single(x => x.Harf == h.Harf);
                return new HarfNotuAraligi { Sira = h.Sira, Harf = h.Harf, Katsayi = h.Katsayi, Durum = h.Durum, AltSinir = g.AltSinir, UstSinir = g.UstSinir };
            }).ToList(),
        };
        db.KuralSurumleri.Add(yeni);
        await db.SaveChangesAsync();

        HttpContext.IslemAyrintisi(
            $"Sürüm {yeni.SurumNo}, yürürlük {tarih:dd.MM.yyyy} ({KuralServisi.DonemAdi(yil, donem)}); önceki sürüm {onceki.SurumNo}. " +
            $"Vize %{onceki.VizeAgirligi} → %{yeni.VizeAgirligi}; Final %{onceki.FinalAgirligi} → %{yeni.FinalAgirligi}; " +
            $"Final alt sınırı {onceki.FinalAltSiniri} → {yeni.FinalAltSiniri}; ÖÇ eşiği %{onceki.CiktiBasariEsigi} → %{ciktiEsigi}; " +
            $"PÇ eşiği %{onceki.ProgramCiktisiEsigi} → %{pcEsigi}; en az öğrenci {onceki.CiktiMinimumOgrenci} → {minOgrenci}; Harf aralıkları: " +
            string.Join(", ", yeni.Harfler.Select(h => $"{h.Harf} {h.AltSinir}-{h.UstSinir}")) + $" — Gerekçe: {aciklama}");
        return (await Surumler()).Single(s => s.Id == yeni.Id);
    }

    /// <summary>Henüz yürürlüğe girmemiş (yürürlük dönemi gelecekte olan) sürüm silinebilir; yürürlüğe girmiş sürümler kalıcıdır.</summary>
    [HttpDelete("notlandirma/surumler/{id:int}")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Notlandırma kuralı sürümü silindi")]
    public async Task<IActionResult> SurumSil(int id)
    {
        var k = await db.KuralSurumleri.FirstOrDefaultAsync(x => x.Id == id);
        if (k is null) return NotFound(new { mesaj = "Sürüm bulunamadı." });
        if (k.SurumNo == 1 || Anahtar(k) <= BugununAnahtari())
            return BadRequest(new { mesaj = "Yürürlüğe girmiş bir sürüm silinemez; değişiklik için yeni sürüm oluşturun." });
        HttpContext.IslemAyrintisi($"Sürüm {k.SurumNo}, yürürlük {k.YururlukTarihi:dd.MM.yyyy} ({KuralServisi.DonemAdi(k.YururlukAkademikYil, k.YururlukDonem)})");
        db.KuralSurumleri.Remove(k);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static List<HarfAraligi> Harfler(KuralSurumu k) =>
        k.Harfler.OrderBy(h => h.Sira).Select(h => new HarfAraligi(h.Harf, h.Katsayi, h.AltSinir, h.UstSinir, h.Durum)).ToList();

    private static int Anahtar(KuralSurumu k) => KuralServisi.DonemAnahtari(k.YururlukAkademikYil, k.YururlukDonem);

    private static int BugununAnahtari()
    {
        var t = DateTime.UtcNow;
        return KuralServisi.DonemAnahtari(AkademikTakvim.AkademikYil(t), AkademikTakvim.Donem(t));
    }

    /// <summary>Aralıklar 100'den 0'a boşluksuz ve çakışmasız inmelidir (AA: 88-100, BA: 80-87, ...).</summary>
    public static string? HarfAraliklariniDogrula(List<string> sira, List<HarfAraligi>? gelen)
    {
        if (gelen is null || gelen.Count != sira.Count || sira.Any(h => gelen.Count(g => g.Harf == h) != 1))
            return "Tüm harf notları (" + string.Join(", ", sira) + ") birer kez gönderilmelidir.";

        var beklenenUst = 100;
        foreach (var harf in sira)
        {
            var a = gelen.Single(g => g.Harf == harf);
            if (a.UstSinir != beklenenUst)
                return $"{harf} notunun üst sınırı {beklenenUst} olmalıdır; aralıklar arasında boşluk veya çakışma olamaz.";
            if (a.AltSinir > a.UstSinir)
                return $"{harf} notunun alt sınırı üst sınırından büyük olamaz.";
            beklenenUst = a.AltSinir - 1;
        }
        return beklenenUst == -1 ? null : $"{sira[^1]} notunun alt sınırı 0 olmalıdır.";
    }
}

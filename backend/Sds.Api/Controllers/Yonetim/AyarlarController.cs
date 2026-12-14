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
    int DersSayisi, bool Silinebilir, int CiktiBasariEsigi = 50, int ProgramCiktisiEsigi = 50, int CiktiMinimumOgrenci = 5,
    int? FakulteId = null, string? FakulteAdi = null, int? BolumId = null, string? BolumAdi = null);

/// <summary>Çıktı eşikleri verilmezse yürürlük dönemindeki önceki sürümün değerleri kullanılır.</summary>
/// <summary>BolumId: verilmezse bölüm başkanının kendi bölümü; başka bölüme sürüm oluşturulamaz.</summary>
public record KuralSurumuKaydi(DateTime YururlukTarihi, int VizeAgirligi, int FinalAgirligi, int FinalAltSiniri, List<HarfAraligi> Harfler, string? Aciklama,
    int? CiktiBasariEsigi = null, int? ProgramCiktisiEsigi = null, int? CiktiMinimumOgrenci = null, int? BolumId = null);

/// <summary>
/// Notlandırma kuralları ve sürümleri. Okuma tüm aktif kullanıcılara açıktır (sınav girişinde gerekir). Kurallar değiştirilmez;
/// yürürlük tarihi belirterek yeni sürüm oluşturulur ve her ders kendi dönemindeki sürümle değerlendirilir. Sürümü bölüm başkanı kendi
/// bölümü için oluşturur; ders, bölümünün sürümü varsa onunla, yoksa fakültesinin (önceki uygulamadan kalan) veya ortak sürümle
/// değerlendirilir. Ortak sürüm sistemle gelir ve değiştirilemez.
/// </summary>
[ApiController]
[Route("api/ayarlar")]
[Authorize]
public class AyarlarController(SdsDbContext db) : ControllerBase
{
    /// <summary>Bugün yürürlükte olan kurallar.</summary>
    [HttpGet("notlandirma")]
    public async Task<NotlandirmaBilgisi> Notlandirma([FromQuery] int? fakulteId = null, [FromQuery] int? bolumId = null)
    {
        var k = await KuralServisi.GuncelAsync(db, fakulteId: bolumId is null ? fakulteId : await FakulteAsync(bolumId.Value), bolumId: bolumId);
        return new NotlandirmaBilgisi(k.SemaAdi, k.VizeAgirligi, k.FinalAgirligi, k.FinalAgirligi, k.FinalAltSiniri, Harfler(k),
            k.SurumNo, k.YururlukTarihi, KuralServisi.DonemAdi(k.YururlukAkademikYil, k.YururlukDonem));
    }

    /// <summary>
    /// Bir kapsamın sürümleri (yeniden eskiye), her birinin uygulandığı ders sayısıyla. bolumId verilirse o bölümün, fakulteId
    /// verilirse fakültenin önceki uygulamadan kalan sürümleri, ikisi de boşsa ortak sürümler listelenir; Durum o kapsama göre hesaplanır.
    /// </summary>
    [HttpGet("notlandirma/surumler")]
    public async Task<List<KuralSurumuBilgisi>> Surumler([FromQuery] int? fakulteId = null, [FromQuery] int? bolumId = null)
    {
        if (bolumId is { } bid) fakulteId = await FakulteAsync(bid);
        var surumler = await db.KuralSurumleri.AsNoTracking().Include(k => k.Harfler).Include(k => k.Fakulte).Include(k => k.Bolum).ToListAsync();
        var dersDonemleri = await db.Dersler.AsNoTracking().Select(d => new { d.AkademikYil, d.Donem, d.Bolum.FakulteId, d.BolumId }).ToListAsync();
        var bugun = BugununAnahtari();
        var guncel = KuralServisi.Sec(surumler, bugun, fakulteId, bolumId);
        return surumler.Where(k => k.BolumId == bolumId && (bolumId != null || k.FakulteId == fakulteId))
            .OrderByDescending(k => Anahtar(k)).ThenByDescending(k => k.SurumNo)
            .Select(k =>
            {
                var dersSayisi = dersDonemleri.Count(d => KuralServisi.Sec(surumler, KuralServisi.DonemAnahtari(d.AkademikYil, d.Donem), d.FakulteId, d.BolumId)?.Id == k.Id);
                var durum = Anahtar(k) > bugun ? "Gelecek" : k.Id == guncel?.Id ? "Yururlukte" : "Gecmis";
                return new KuralSurumuBilgisi(k.Id, k.SurumNo, k.YururlukTarihi, KuralServisi.DonemAdi(k.YururlukAkademikYil, k.YururlukDonem),
                    durum, k.VizeAgirligi, k.FinalAgirligi, k.FinalAltSiniri, Harfler(k), k.Aciklama, k.OlusturanAdi, k.OlusturmaTarihi,
                    dersSayisi, durum == "Gelecek" && k.SurumNo != 1, k.CiktiBasariEsigi, k.ProgramCiktisiEsigi, k.CiktiMinimumOgrenci,
                    k.FakulteId, k.Fakulte?.Ad, k.BolumId, k.Bolum?.Ad);
            }).ToList();
    }

    /// <summary>
    /// Yeni kural sürümü. Yürürlük tarihi bugünün döneminden önceki bir döneme düşemez: geçmiş dönemlerin sonuçları yeni
    /// kurallardan etkilenmez. Arşivlenmiş bir dönemi veya bölüm başkanının onayladığı bir raporu değiştirecek sürüm de oluşturulamaz
    /// (yönerge: "arşivdeki dönemler yeni ayarlardan etkilenmez", "kesinleşmiş geçmiş sonuçlar kendiliğinden değişmez"). Harfler, katsayılar ve durumlar yönetmelikle sabittir; yalnızca aralıklar değiştirilebilir.
    /// </summary>
    [HttpPost("notlandirma/surumler")]
    [Authorize(Policy = Yetki.BolumYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Notlandırma kuralı sürümü oluşturuldu")]
    public async Task<ActionResult<KuralSurumuBilgisi>> SurumOlustur(KuralSurumuKaydi istek)
    {
        // Kapsam: bölüm başkanı yalnızca kendi bölümüne sürüm oluşturur; ortak sürüm sistemle gelen başlangıç kuralıdır
        var kapsam = await BolumKapsami.AlAsync(db, User);
        if (kapsam.BolumId == 0) return BadRequest(new { mesaj = BolumKapsami.BolumYokHatasi });
        if (istek.BolumId is { } b && b != kapsam.BolumId) return StatusCode(403, new { mesaj = BolumKapsami.BolumDisiHatasi });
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

        if (await KesinlesmisSonucEngeli(yil, donem, kapsam.BolumId) is { } engel) return Conflict(new { mesaj = engel });

        var onceki = await KuralServisi.DonemIcinAsync(db, yil, donem, kapsam.FakulteId, kapsam.BolumId);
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
            FakulteId = kapsam.FakulteId,
            BolumId = kapsam.BolumId,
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
            $"Kapsam: {kapsam.BolumAdi}; Sürüm {yeni.SurumNo}, yürürlük {tarih:dd.MM.yyyy} ({KuralServisi.DonemAdi(yil, donem)}); önceki sürüm {onceki.SurumNo}. " +
            $"Vize %{onceki.VizeAgirligi} → %{yeni.VizeAgirligi}; Final %{onceki.FinalAgirligi} → %{yeni.FinalAgirligi}; " +
            $"Final alt sınırı {onceki.FinalAltSiniri} → {yeni.FinalAltSiniri}; ÖÇ eşiği %{onceki.CiktiBasariEsigi} → %{ciktiEsigi}; " +
            $"PÇ eşiği %{onceki.ProgramCiktisiEsigi} → %{pcEsigi}; en az öğrenci {onceki.CiktiMinimumOgrenci} → {minOgrenci}; Harf aralıkları: " +
            string.Join(", ", yeni.Harfler.Select(h => $"{h.Harf} {h.AltSinir}-{h.UstSinir}")) + $" — Gerekçe: {aciklama}");
        return (await Surumler(bolumId: kapsam.BolumId)).Single(s => s.Id == yeni.Id);
    }

    /// <summary>Henüz yürürlüğe girmemiş (yürürlük dönemi gelecekte olan) sürüm silinebilir; yürürlüğe girmiş sürümler kalıcıdır.</summary>
    [HttpDelete("notlandirma/surumler/{id:int}")]
    [Authorize(Policy = Yetki.BolumYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Notlandırma kuralı sürümü silindi")]
    public async Task<IActionResult> SurumSil(int id)
    {
        var k = await db.KuralSurumleri.FirstOrDefaultAsync(x => x.Id == id);
        if (k is null) return NotFound(new { mesaj = "Sürüm bulunamadı." });
        if (k.BolumId is null || k.BolumId != (await BolumKapsami.AlAsync(db, User)).BolumId)
            return StatusCode(403, new { mesaj = "Yalnızca kendi bölümünüzün sürümünü silebilirsiniz." });
        if (k.SurumNo == 1 || Anahtar(k) <= BugununAnahtari())
            return BadRequest(new { mesaj = "Yürürlüğe girmiş bir sürüm silinemez; değişiklik için yeni sürüm oluşturun." });
        HttpContext.IslemAyrintisi($"Sürüm {k.SurumNo}, yürürlük {k.YururlukTarihi:dd.MM.yyyy} ({KuralServisi.DonemAdi(k.YururlukAkademikYil, k.YururlukDonem)})");
        db.KuralSurumleri.Remove(k);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static List<HarfAraligi> Harfler(KuralSurumu k) =>
        k.Harfler.OrderBy(h => h.Sira).Select(h => new HarfAraligi(h.Harf, h.Katsayi, h.AltSinir, h.UstSinir, h.Durum)).ToList();

    private Task<int?> FakulteAsync(int bolumId) =>
        db.Bolumler.AsNoTracking().Where(b => b.Id == bolumId).Select(b => (int?)b.FakulteId).FirstOrDefaultAsync();

    private static int Anahtar(KuralSurumu k) => KuralServisi.DonemAnahtari(k.YururlukAkademikYil, k.YururlukDonem);

    /// <summary>Yeni sürümün kapsayacağı derslerden arşivde olan veya onaylanmış raporu bulunan varsa engelin açıklaması.</summary>
    private async Task<string?> KesinlesmisSonucEngeli(string yil, Donem donem, int bolumId)
    {
        var yeniAnahtar = KuralServisi.DonemAnahtari(yil, donem);
        // Bölümün daha ileri tarihli bir sürümü varsa o dönemden sonrasını yeni sürüm etkilemez
        var sonrakiSurum = (await db.KuralSurumleri.AsNoTracking().Where(k => k.BolumId == bolumId).ToListAsync())
            .Select(Anahtar).Where(a => a > yeniAnahtar).DefaultIfEmpty(int.MaxValue).Min();
        var arsiv = await db.AkademikDonemler.AsNoTracking().Where(x => x.Durum == DonemDurumu.Arsiv).Select(x => new { x.AkademikYil, x.Donem }).ToListAsync();
        var dersler = (await db.Dersler.AsNoTracking().Where(x => x.BolumId == bolumId)
                .Select(x => new
                {
                    x.AkademikYil, x.Donem,
                    Onayli = (x.DonemRaporDurumu == RaporDurumu.Onaylandi ? 1 : 0) + x.Sinavlar.Count(s => s.RaporDurumu == RaporDurumu.Onaylandi),
                }).ToListAsync())
            .Where(x => KuralServisi.DonemAnahtari(x.AkademikYil, x.Donem) is var a && a >= yeniAnahtar && a < sonrakiSurum).ToList();
        if (dersler.FirstOrDefault(x => arsiv.Any(a => a.AkademikYil == x.AkademikYil && a.Donem == x.Donem)) is { } arsivli)
            return $"{KuralServisi.DonemAdi(arsivli.AkademikYil, arsivli.Donem)} dönemi arşivlendi; arşivdeki sonuçlar yeni kurallardan etkilenemez. " +
                   "Yürürlük tarihini sonraki dönemin içinden seçin.";
        var onayli = dersler.Sum(x => x.Onayli);
        return onayli == 0 ? null
            : $"Bu tarih, bölüm başkanının onayladığı {onayli} raporun bulunduğu bir dönemi etkiler. Kesinleşmiş sonuçlar değişmesin diye " +
              "yürürlük tarihini sonraki dönemin içinden seçin.";
    }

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

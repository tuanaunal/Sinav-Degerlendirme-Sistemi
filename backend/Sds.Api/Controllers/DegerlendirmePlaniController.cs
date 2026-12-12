using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;
using Sds.Api.Dosyalar;

namespace Sds.Api.Controllers;

/// <summary>
/// SinavYolu/SinavDurumu: sınav dışı bileşenin (kısa sınav, ödev, proje…) sınav girişi varsa adres anahtarı ("bilesen-12") ve durumu;
/// sınavı olan bileşenin notu sınavdan gelir, Excel'den girilmez.
/// </summary>
public record BilesenBilgisi(int Id, string Tur, string Ad, int Agirlik, int SiraNo, bool SinavBileseni, int NotSayisi,
    string? SinavYolu = null, string? SinavDurumu = null, int SinavAdimi = 0, string? SinavFormati = null,
    string Grup = "AraSinav", decimal GrupIci = 0, decimal Etkin = 0);

/// <summary>OzelPlan false ise ders yönetmelikteki vize/final ağırlıklarıyla değerlendirilir (Bilesenler bu varsayılanı gösterir).</summary>
/// <summary>Gruplu plan: AraGrupAgirligi + DonemSonuGrupAgirligi = 100; Gruplu false ise plan grup ayrımı olmadan kaydedilmiş (eski) plandır.</summary>
public record DegerlendirmePlani(bool OzelPlan, bool Duzenleyebilir, bool NotGirebilir, int OgrenciSayisi, List<BilesenBilgisi> Bilesenler,
    int AraGrupAgirligi = 0, int DonemSonuGrupAgirligi = 0, bool Gruplu = false, string? Aciklama = null);

/// <summary>Grup: AraSinav, DonemSonu veya Bonus. Agirlik: grup içi yüzde; bonusta dönem notuna eklenebilecek en yüksek puan.</summary>
public record BilesenKaydi(int? Id, BilesenTuru Tur, string Ad, int Agirlik, DegerlendirmeGrubu? Grup = null);
/// <summary>Gruplu plan kaydı: ara sınav grubunun dönem notuna katkısı (dönem sonu grubu = 100 - bu) ve bileşenler.</summary>
public record PlanKaydi(int? AraGrupAgirligi, List<BilesenKaydi>? Bilesenler);

public record BilesenNotSatiri(string OgrenciNo, string AdSoyad, decimal? Puan);
/// <summary>SinavYolu doluysa bileşenin notu sınav girişinden gelir; bu ekrandan not girilmez.</summary>
/// <summary>Bonus: bileşen ek puandır; notlar 0 ile EnYuksekNot (bonus sınırı) arasında girilir.</summary>
public record BilesenNotlari(int BilesenId, string Ad, int Agirlik, List<BilesenNotSatiri> Ogrenciler, List<NotDegisiklikBilgisi>? Degisiklikler = null,
    string? SinavYolu = null, bool Bonus = false, int EnYuksekNot = 100);
/// <summary>Kaydedilecek notlar; mevcut bir not değişiyor veya siliniyorsa gerekçe zorunludur.</summary>
public record BilesenNotKaydi(List<BilesenNotSatiri> Notlar, string? Gerekce = null);

/// <summary>Durum: "Yeni", "Degisti", "Ayni", "Silinecek" (dosyada boş bırakılan mevcut not) veya "Hatali".</summary>
public record NotOnizlemeSatiri(string OgrenciNo, string AdSoyad, decimal? Eski, decimal? Yeni, string Durum, string? Hata);
public record NotOnizleme(List<NotOnizlemeSatiri> Satirlar, List<string> Uyarilar);

/// <summary>
/// Dersin değerlendirme planı (bileşenler ve ağırlıkları) ve sınav dışı bileşen notları. Sınav dışı bir bileşenin notu ya Excel'den
/// girilir ya da bileşen için sınav girişi yapılır (<see cref="SinavAnahtari"/>); ikisi birlikte kullanılmaz. Planı sorumlu öğretim elemanı
/// belirler; notları dersin eğitmenleri (yardımcılar dahil) girer. Dersi gören herkes okur.
/// </summary>
[ApiController]
[Route("api/dersler/{id:int}/degerlendirme-plani")]
[Authorize(Policy = Yetki.Okuyucu)]
public class DegerlendirmePlaniController(SdsDbContext db) : ControllerBase
{
    public static readonly Dictionary<BilesenTuru, string> TurAdlari = new()
    {
        [BilesenTuru.Vize] = "Ara Sınav (Vize)", [BilesenTuru.Final] = "Final", [BilesenTuru.KisaSinav] = "Kısa Sınav",
        [BilesenTuru.Odev] = "Ödev", [BilesenTuru.Proje] = "Proje", [BilesenTuru.Laboratuvar] = "Laboratuvar",
        [BilesenTuru.Uygulama] = "Uygulama", [BilesenTuru.Sunum] = "Sunum", [BilesenTuru.Bonus] = "Bonus (ek puan)",
    };

    [HttpGet]
    public async Task<ActionResult<DegerlendirmePlani>> Getir(int id)
    {
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        if (!await gorulebilir.AnyAsync(d => d.Id == id)) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        return await Plan(id);
    }

    /// <summary>
    /// Planı kaydeder (liste tamamen değiştirilir; boş liste yönetmelik ağırlıklarına döner). Ağırlık toplamı %100, tam bir final,
    /// en fazla bir vize. Listeden çıkarılan bileşenin girilmiş notları da silinir.
    /// </summary>
    [HttpPut]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Değerlendirme planı kaydedildi", IslemHedefi.Ders)]
    public async Task<ActionResult<DegerlendirmePlani>> Kaydet(int id, [FromBody] JsonElement govde, [FromServices] IOptions<JsonOptions> json)
    {
        // Gövde gruplu plan nesnesi ({araGrupAgirligi, bilesenler}) veya eski biçimde bileşen dizisi olabilir
        List<BilesenKaydi> istek;
        int? araGrup = null;
        var gruplu = govde.ValueKind == JsonValueKind.Object;
        try
        {
            if (gruplu)
            {
                var p = govde.Deserialize<PlanKaydi>(json.Value.JsonSerializerOptions);
                (istek, araGrup) = (p?.Bilesenler ?? [], p?.AraGrupAgirligi);
            }
            else istek = govde.ValueKind == JsonValueKind.Array ? govde.Deserialize<List<BilesenKaydi>>(json.Value.JsonSerializerOptions) ?? [] : [];
        }
        catch (JsonException) { return BadRequest(new { mesaj = "Plan biçimi geçersiz." }); }
        if (!await db.SorumluMuAsync(id, User.KullaniciId()))
            return await db.EgitmenMiAsync(id, User.KullaniciId())
                ? StatusCode(403, new { mesaj = BirimErisimi.SorumluHatasi })
                : NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        istek ??= [];
        var mevcut = await db.DegerlendirmeBilesenleri.Include(b => b.Notlar).Where(b => b.DersId == id).ToListAsync();
        if ((gruplu ? GrupluDogrula(istek, araGrup, mevcut) : Dogrula(istek, mevcut)) is { } hata) return BadRequest(new { mesaj = hata });

        var dersOnce = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == id);
        var oncekiPlan = PlanOzeti(mevcut.OrderBy(m => m.SiraNo).Select(m => (m.Ad, m.Tur, m.Agirlik)), dersOnce.AraGrupAgirligi);
        var silinecek = mevcut.Where(m => istek.All(g => g.Id != m.Id)).ToList();
        var silinenNot = silinecek.Sum(b => b.Notlar.Count);
        // Sınav girişi olan bileşen plandan çıkarılamaz ve vize/finale dönüştürülemez (sınavın notu bu bileşene bağlıdır)
        var sinavlilar = await db.Sinavlar.Where(s => s.DersId == id && s.BilesenId != null).ToListAsync();
        foreach (var s in sinavlilar)
        {
            var b = mevcut.FirstOrDefault(m => m.Id == s.BilesenId);
            if (b is null) continue;
            if (silinecek.Contains(b))
                return BadRequest(new { mesaj = $"{b.Ad} bileşeninin sınav girişi var; plandan çıkarmak için önce sınavı silin." });
            if (istek.First(g => g.Id == b.Id).Tur is BilesenTuru.Vize or BilesenTuru.Final)
                return BadRequest(new { mesaj = $"{b.Ad} bileşeninin sınav girişi var; vize veya finale dönüştürülemez." });
        }
        // (Ders, ad) benzersiz: önce geçici adlar, sonra gerçek adlar; ikisi tek işlemde
        await using var islem = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
        db.DegerlendirmeBilesenleri.RemoveRange(silinecek);
        foreach (var m in mevcut.Except(silinecek)) m.Ad = $"~{m.Id}";
        await db.SaveChangesAsync();
        for (var i = 0; i < istek.Count; i++)
        {
            var g = istek[i];
            var b = g.Id is { } bid ? mevcut.Single(m => m.Id == bid) : db.DegerlendirmeBilesenleri.Add(new DegerlendirmeBileseni { DersId = id }).Entity;
            if (b.Id != 0 && b.Tur != g.Tur && b.Notlar.Count > 0 && (g.Tur is BilesenTuru.Vize or BilesenTuru.Final))
                db.BilesenNotlari.RemoveRange(b.Notlar); // sınav bileşenine dönüşen bileşenin elle girilmiş notları geçersizdir
            b.Tur = g.Tur;
            b.Ad = Metin.Duzelt(g.Ad);
            b.Agirlik = g.Agirlik;
            b.Grup = gruplu ? g.Grup!.Value : DegerlendirmeGrubu.Belirtilmemis;
            b.SiraNo = i + 1;
        }
        var ders = await db.Dersler.FirstAsync(d => d.Id == id);
        ders.AraGrupAgirligi = gruplu && istek.Count > 0 ? araGrup : null;
        // Bileşen yeniden adlandırıldıysa sınavındaki ad da güncellenir
        foreach (var s in sinavlilar)
            if (mevcut.FirstOrDefault(m => m.Id == s.BilesenId) is { } yeni) s.BilesenAdi = yeni.Ad;
        await db.SaveChangesAsync();
        if (islem is not null) await islem.CommitAsync();

        HttpContext.IslemAyrintisi(istek.Count == 0
            ? "Plan kaldırıldı; yönetmelik ağırlıkları kullanılacak"
            : (gruplu ? $"Ara sınav grubu %{araGrup}, dönem sonu grubu %{100 - araGrup}: " : "")
              + string.Join(", ", istek.Select(g => g.Tur == BilesenTuru.Bonus ? $"{Metin.Duzelt(g.Ad)} en fazla +{g.Agirlik} puan" : $"{Metin.Duzelt(g.Ad)} %{g.Agirlik}"))
              + (silinenNot > 0 ? $"; {silinenNot} not silindi" : ""));
        HttpContext.IslemDegisimi(oncekiPlan, PlanOzeti(istek.Select(g => (Metin.Duzelt(g.Ad), g.Tur, g.Agirlik)), ders.AraGrupAgirligi));
        return await Plan(id);
    }

    /// <summary>İşlem kaydı için planın tek satırlık özeti (ör. "Ara %40: Vize %100; Final %60")</summary>
    private static string PlanOzeti(IEnumerable<(string Ad, BilesenTuru Tur, int Agirlik)> bilesenler, int? araGrup)
    {
        var l = bilesenler.ToList();
        if (l.Count == 0) return "Plan yok (yönetmelik ağırlıkları)";
        var metin = string.Join(", ", l.Select(b => b.Tur == BilesenTuru.Bonus ? $"{b.Ad} +{b.Agirlik}" : $"{b.Ad} %{b.Agirlik}"));
        return araGrup is { } a ? $"Ara sınav grubu %{a}, dönem sonu %{100 - a}: {metin}" : metin;
    }

    [HttpGet("{bilesenId:int}/notlar")]
    public async Task<ActionResult<BilesenNotlari>> Notlar(int id, int bilesenId)
    {
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        var ders = await gorulebilir.AsNoTracking().Include(d => d.Egitmenler).FirstOrDefaultAsync(d => d.Id == id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });
        // Notlar dönem raporunun parçasıdır: bölüm başkanlığı ve dekanlık, rapor gönderildikten sonra görür
        if (!BirimErisimi.DonemRaporuAcik(ders, User.KullaniciId())) return StatusCode(403, new { mesaj = BirimErisimi.GonderilmediHatasi, gonderilmedi = true });
        var b = await DigerBilesen(id, bilesenId);
        if (b is null) return NotFound(new { mesaj = "Bu bileşenin notu ayrıca girilmez veya bileşen bulunamadı." });
        var liste = await NotListesi(b);
        // Öğrenci kimliği yalnızca dersin öğretim elemanlarına açıktır
        if (await db.EgitmenMiAsync(id, User.KullaniciId())) return liste;
        var gizle = new KimlikGizleyici();
        return liste with
        {
            Ogrenciler = liste.Ogrenciler.Select(o => o with { OgrenciNo = gizle.No(o.OgrenciNo), AdSoyad = gizle.Ad(o.OgrenciNo, o.AdSoyad) }).ToList(),
            Degisiklikler = liste.Degisiklikler?.Select(d => d with { OgrenciNo = gizle.No(d.OgrenciNo), AdSoyad = gizle.Ad(d.OgrenciNo, d.AdSoyad) }).ToList(),
        };
    }

    /// <summary>Değerlendirme planı belgesi (PDF, Word veya Excel).</summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor(int id, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var plan = await Getir(id);
        if (plan.Value is not { } p) return plan.Result!;
        var ders = await RaporImzalari.DersiAsync(db, id);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporEkBelgeleri.DegerlendirmePlani(ders, p) with { Imzalar = await RaporImzalari.DersAsync(db, ders) }, b);
        return File(icerik, mime, ad);
    }

    /// <summary>Bileşen not listesi (PDF, Word veya Excel). Ders ekibi dışındakilere kimlikler gizlidir; kimlikli indirme işlem kaydına yazılır.</summary>
    [HttpGet("{bilesenId:int}/notlar/rapor")]
    public async Task<IActionResult> NotRaporu(int id, int bilesenId, [FromServices] IslemGunlugu gunluk, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var liste = await Notlar(id, bilesenId);
        if (liste.Value is not { } l) return liste.Result!;
        var ders = await RaporImzalari.DersiAsync(db, id);
        var ekip = await db.EgitmenMiAsync(id, User.KullaniciId());
        if (ekip) await gunluk.YazAsync(IslemKategorisi.Not, "Not listesi indirildi", $"{ders.Kod} {ders.Ad} / {l.Ad}", RaporBicimleri.Uzanti(b).ToUpperInvariant(), dersId: id);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporEkBelgeleri.BilesenNotListesi(ders, l, !ekip) with { Imzalar = [RaporImzalari.Sorumlu(ders)] }, b);
        return File(icerik, mime, ad);
    }

    /// <summary>
    /// Notları kaydeder: listede olan öğrencilerin notu yazılır, Puan null olanın notu silinir; listede olmayanlara dokunulmaz.
    /// Mevcut bir not değişir veya silinirse gerekçe zorunludur ve değişiklik geçmişe yazılır (ilk not girişi değişiklik sayılmaz).
    /// </summary>
    [HttpPut("{bilesenId:int}/notlar")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Not, "Bileşen notları kaydedildi", IslemHedefi.Ders)]
    public async Task<ActionResult<BilesenNotlari>> NotlariKaydet(int id, int bilesenId, BilesenNotKaydi kayit)
    {
        var istek = kayit?.Notlar;
        if (!await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        var b = await DigerBilesen(id, bilesenId);
        if (b is null) return NotFound(new { mesaj = "Bu bileşenin notu ayrıca girilmez veya bileşen bulunamadı." });
        if (await SinavYoluAsync(b) is not null) return Conflict(new { mesaj = SinavliBilesenHatasi(b) });
        istek ??= [];
        foreach (var s in istek)
        {
            if (string.IsNullOrWhiteSpace(s.OgrenciNo)) return BadRequest(new { mesaj = "Öğrenci numarası boş olamaz." });
            if (s.Puan < 0 || s.Puan > EnYuksekNot(b))
                return BadRequest(new { mesaj = $"{s.OgrenciNo}: not 0 ile {EnYuksekNot(b)} arasında olmalıdır." });
        }
        if (istek.GroupBy(s => s.OgrenciNo.Trim()).FirstOrDefault(g => g.Count() > 1) is { } tekrar)
            return BadRequest(new { mesaj = $"{tekrar.Key} numaralı öğrenci birden fazla kez yazılmış." });

        var numaralar = istek.Select(s => s.OgrenciNo.Trim()).ToList();
        var ogrenciler = await db.Ogrenciler.Where(o => numaralar.Contains(o.OgrenciNo)).ToDictionaryAsync(o => o.OgrenciNo);
        var notlar = await db.BilesenNotlari.Where(n => n.BilesenId == bilesenId).ToListAsync();
        var degisenVar = istek.Any(s => ogrenciler.TryGetValue(s.OgrenciNo.Trim(), out var o)
                                        && notlar.FirstOrDefault(x => x.OgrenciId == o.Id) is { } n && n.Puan != s.Puan);
        if (degisenVar && NotGecmisi.GerekceHatasi(kayit!.Gerekce) is { } gerekceHatasi)
            return BadRequest(new { mesaj = gerekceHatasi.Replace("Not değişikliği için", "Mevcut notları değiştirdiğiniz için") });
        var gecmis = degisenVar ? await NotGecmisi.BilesenIcinAsync(db, User, b, kayit!.Gerekce!) : null;
        int yazilan = 0, silinen = 0;
        foreach (var s in istek)
        {
            var no = s.OgrenciNo.Trim();
            if (!ogrenciler.TryGetValue(no, out var o))
            {
                if (s.Puan is null) continue;
                o = new Ogrenci { OgrenciNo = no, AdSoyad = Metin.AdSoyad(s.AdSoyad) };
                db.Ogrenciler.Add(o);
                ogrenciler[no] = o;
            }
            var n = o.Id == 0 ? null : notlar.FirstOrDefault(x => x.OgrenciId == o.Id);
            if (s.Puan is null)
            {
                if (n is not null)
                {
                    gecmis?.Ekle(o, NotDegisiklikTuru.BilesenNotu, n.Puan, null);
                    db.BilesenNotlari.Remove(n);
                    silinen++;
                }
            }
            else if (n is null) { db.BilesenNotlari.Add(new BilesenNotu { BilesenId = bilesenId, Ogrenci = o, Puan = Math.Round(s.Puan.Value, 2) }); yazilan++; }
            else if (n.Puan != s.Puan)
            {
                gecmis?.Ekle(o, NotDegisiklikTuru.BilesenNotu, n.Puan, Math.Round(s.Puan.Value, 2));
                n.Puan = Math.Round(s.Puan.Value, 2);
                yazilan++;
            }
        }
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{b.Ad}: {yazilan} not yazıldı" + (silinen > 0 ? $", {silinen} not silindi" : "") +
                                   (gecmis is null ? "" : $" — Gerekçe: {kayit!.Gerekce!.Trim()}"));
        return await NotListesi(b);
    }

    /// <summary>Bileşen not şablonu: dersin öğrenci listesi ve varsa mevcut notları (Öğrenci No, Ad Soyad, Not).</summary>
    [HttpGet("{bilesenId:int}/notlar/excel")]
    public async Task<IActionResult> Sablon(int id, int bilesenId)
    {
        var liste = await Notlar(id, bilesenId);
        if (liste.Value is not { } l) return liste.Result!;
        var ders = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == id);
        var b = (await DigerBilesen(id, bilesenId))!;

        using var kitap = new XLWorkbook();
        var ws = kitap.Worksheets.Add("Notlar");
        ws.Cell(1, 1).Value = "OGRENCINO";
        ws.Cell(1, 2).Value = "ADSOYAD";
        ws.Cell(1, 3).Value = "NOT";
        ws.Row(1).Style.Font.Bold = true;
        for (var i = 0; i < l.Ogrenciler.Count; i++)
        {
            ws.Cell(i + 2, 1).Value = l.Ogrenciler[i].OgrenciNo;
            ws.Cell(i + 2, 2).Value = l.Ogrenciler[i].AdSoyad;
            if (l.Ogrenciler[i].Puan is { } p) ws.Cell(i + 2, 3).Value = p;
        }
        ws.Range(2, 3, Math.Max(l.Ogrenciler.Count + 1, 2), 3).CreateDataValidation().Decimal.Between(0, EnYuksekNot(b));
        ws.Columns().AdjustToContents();
        ws.Column(3).Width = 10;
        ws.Cell(l.Ogrenciler.Count + 3, 2).Value = b.Tur == BilesenTuru.Bonus
            ? $"{ders.Kod} {ders.Ad} — {l.Ad}: dönem notuna eklenecek ek puan (0-{b.Agirlik}); dönem notu 100'ü geçemez. Boş bırakılan öğrenciye ek puan verilmez."
            : $"{ders.Kod} {ders.Ad} — {l.Ad} (grup içi %{l.Agirlik}). Notlar 100 üzerinden; boş bırakılan öğrencinin notu girilmemiş sayılır.";
        ws.Cell(l.Ogrenciler.Count + 3, 2).Style.Font.Italic = true;

        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return File(akis.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{ders.Kod}_{Dosya(l.Ad)}_Notlari.xlsx");
    }

    /// <summary>Doldurulmuş not şablonunu okur ve mevcut notlarla karşılaştırarak önizleme döndürür (kaydetmez).</summary>
    [HttpPost("{bilesenId:int}/notlar/onizle")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [RequestSizeLimit(DosyalarController.EnBuyukBoyut)]
    public async Task<ActionResult<NotOnizleme>> Onizle(int id, int bilesenId, IFormFile dosya)
    {
        if (!await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        var b = await DigerBilesen(id, bilesenId);
        if (b is null) return NotFound(new { mesaj = "Bu bileşenin notu ayrıca girilmez veya bileşen bulunamadı." });
        if (await SinavYoluAsync(b) is not null) return Conflict(new { mesaj = SinavliBilesenHatasi(b) });
        if (dosya is null || dosya.Length == 0 || !dosya.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { mesaj = "Not şablonunu .xlsx olarak yükleyin." });

        List<(string OgrenciNo, string AdSoyad, decimal? Not)> okunan;
        var uyarilar = new List<string>();
        try
        {
            using var akis = dosya.OpenReadStream();
            var t = ExcelOkuyucu.NotTablosuOku(akis);
            // İlk puan sütunu okunur (şablonda "NOT")
            if (t.Sutunlar.Count > 1) uyarilar.Add($"Dosyada birden fazla puan sütunu var; yalnızca \"{t.Sutunlar[0]}\" okundu.");
            okunan = t.Satirlar.Select(x => (x.OgrenciNo, x.AdSoyad, x.Degerler.GetValueOrDefault(t.Sutunlar[0]))).ToList();
            uyarilar.AddRange(t.Uyarilar);
        }
        catch (DosyaOkumaHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }

        var mevcut = (await NotListesi(b)).Ogrenciler.ToDictionary(o => o.OgrenciNo);
        var satirlar = new List<NotOnizlemeSatiri>();
        foreach (var r in okunan)
        {
            var eski = mevcut.GetValueOrDefault(r.OgrenciNo);
            if (r.Not is { } p && (p < 0 || p > EnYuksekNot(b)))
            {
                satirlar.Add(new NotOnizlemeSatiri(r.OgrenciNo, r.AdSoyad, eski?.Puan, null, "Hatali", $"Not 0 ile {EnYuksekNot(b)} arasında olmalıdır"));
                continue;
            }
            var durum = r.Not is null
                ? (eski?.Puan is null ? "Ayni" : "Silinecek")
                : eski?.Puan is null ? "Yeni" : eski.Puan == r.Not ? "Ayni" : "Degisti";
            satirlar.Add(new NotOnizlemeSatiri(r.OgrenciNo, eski?.AdSoyad ?? r.AdSoyad, eski?.Puan, r.Not, durum, null));
        }
        var listedeYok = satirlar.Count(s => !mevcut.ContainsKey(s.OgrenciNo) && s.Yeni is not null);
        if (listedeYok > 0) uyarilar.Add($"{listedeYok} öğrenci dersin sınıf listesinde yok; kaydedilirse listeye eklenir.");
        var dosyadaYok = mevcut.Values.Count(m => m.Puan is not null && satirlar.All(s => s.OgrenciNo != m.OgrenciNo));
        if (dosyadaYok > 0) uyarilar.Add($"Notu girilmiş {dosyadaYok} öğrenci dosyada yok; onların notlarına dokunulmayacak.");
        return new NotOnizleme(satirlar, uyarilar);
    }

    private static string Dosya(string ad) => new(ad.Select(c => char.IsLetterOrDigit(c) && c < 128 ? c : '_').ToArray());

    private static string SinavliBilesenHatasi(DegerlendirmeBileseni b) =>
        $"{b.Ad} bileşeninin sınav girişi var; notu sınavdan gelir. Not değişikliğini sınavın not düzenleme adımında yapın.";

    /// <summary>Bileşenin (silinmemiş) sınavının adres anahtarı; sınavı yoksa null.</summary>
    private async Task<string?> SinavYoluAsync(DegerlendirmeBileseni b) =>
        await db.Sinavlar.AnyAsync(s => s.BilesenId == b.Id) ? $"{SinavAnahtari.BilesenOnEki}{b.Id}" : null;

    private async Task<DegerlendirmeBileseni?> DigerBilesen(int dersId, int bilesenId)
    {
        var b = await db.DegerlendirmeBilesenleri.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bilesenId && x.DersId == dersId);
        return b is null || b.SinavBileseni ? null : b;
    }

    /// <summary>Dersin öğrencileri: sınav sonuçlarındaki öğrenciler ve bu bileşende notu olanlar (numaraya göre).</summary>
    private async Task<BilesenNotlari> NotListesi(DegerlendirmeBileseni b)
    {
        var sinavOgrencileri = await db.SinavSonuclari.AsNoTracking().Where(s => s.Sinav.DersId == b.DersId)
            .Select(s => s.Ogrenci).Distinct().ToListAsync();
        var notlar = await db.BilesenNotlari.AsNoTracking().Include(n => n.Ogrenci).Where(n => n.BilesenId == b.Id).ToListAsync();
        var hepsi = sinavOgrencileri.Concat(notlar.Select(n => n.Ogrenci)).GroupBy(o => o.Id).Select(g => g.First());
        var gecmis = await NotlarController.GecmisListesi(db.NotDegisiklikleri.Where(d => d.BilesenId == b.Id));
        return new BilesenNotlari(b.Id, b.Ad, b.Agirlik, hepsi.OrderBy(o => o.OgrenciNo)
            .Select(o => new BilesenNotSatiri(o.OgrenciNo, o.AdSoyad, notlar.FirstOrDefault(n => n.OgrenciId == o.Id)?.Puan)).ToList(), gecmis,
            await SinavYoluAsync(b), b.Tur == BilesenTuru.Bonus, EnYuksekNot(b));
    }

    /// <summary>Bileşen notunun üst sınırı: bonusta en fazla ek puan, diğerlerinde 100</summary>
    private static int EnYuksekNot(DegerlendirmeBileseni b) => b.Tur == BilesenTuru.Bonus ? b.Agirlik : 100;

    /// <summary>
    /// Gruplu planın kuralları: ara sınav grubu ve dönem sonu grubunun ağırlıkları toplamı %100; her grubun bileşenlerinin grup
    /// içi ağırlıkları toplamı %100; final dönem sonu grubunda (tam bir tane), vize ara sınav grubunda (en fazla bir tane); bonus
    /// en fazla bir tane ve en fazla 20 puan.
    /// </summary>
    private static string? GrupluDogrula(List<BilesenKaydi> istek, int? araGrup, List<DegerlendirmeBileseni> mevcut)
    {
        if (istek.Count == 0) return null;
        if (istek.Count > 12) return "En fazla 12 bileşen tanımlanabilir.";
        foreach (var g in istek)
        {
            var ad = Metin.Duzelt(g.Ad);
            if (!Enum.IsDefined(g.Tur)) return "Geçersiz bileşen türü.";
            if (ad.Length is < 2 or > 50) return "Bileşen adı 2-50 karakter olmalıdır.";
            if (g.Id is { } bid && mevcut.All(m => m.Id != bid)) return $"{ad}: bileşen bu derse ait değil.";
            if (g.Grup is not (DegerlendirmeGrubu.AraSinav or DegerlendirmeGrubu.DonemSonu or DegerlendirmeGrubu.Bonus))
                return $"{ad}: bileşenin grubu (ara sınav, dönem sonu veya bonus) seçilmelidir.";
            if ((g.Tur == BilesenTuru.Bonus) != (g.Grup == DegerlendirmeGrubu.Bonus)) return $"{ad}: bonus yalnızca bonus grubunda tanımlanır.";
            if (g.Tur == BilesenTuru.Final && g.Grup != DegerlendirmeGrubu.DonemSonu) return "Final dönem sonu grubunda olmalıdır.";
            if (g.Tur == BilesenTuru.Vize && g.Grup != DegerlendirmeGrubu.AraSinav) return "Vize (ara sınav) ara sınav grubunda olmalıdır.";
            if (g.Grup == DegerlendirmeGrubu.Bonus ? g.Agirlik is < 1 or > 20 : g.Agirlik is < 1 or > 100)
                return g.Grup == DegerlendirmeGrubu.Bonus ? $"{ad}: bonus 1 ile 20 puan arasında olmalıdır." : $"{ad}: grup içi ağırlık 1 ile 100 arasında olmalıdır.";
        }
        var ara = istek.Where(g => g.Grup == DegerlendirmeGrubu.AraSinav).ToList();
        var son = istek.Where(g => g.Grup == DegerlendirmeGrubu.DonemSonu).ToList();
        if (araGrup is not { } a || a is < 0 or > 99) return "Ara sınav grubunun ağırlığı 0 ile 99 arasında olmalıdır (dönem sonu grubu = 100 - ara sınav grubu).";
        if (ara.Count == 0 && a != 0) return "Ara sınav grubunda bileşen yoksa grubun ağırlığı %0 olmalıdır.";
        if (ara.Count > 0 && a == 0) return "Ara sınav grubunda bileşen varken grubun ağırlığı %0 olamaz.";
        if (ara.Count > 0 && ara.Sum(g => g.Agirlik) is var at and not 100) return $"Ara sınav grubundaki ağırlıkların toplamı %100 olmalıdır (şu an %{at}).";
        if (son.Sum(g => g.Agirlik) is var st and not 100) return $"Dönem sonu grubundaki ağırlıkların toplamı %100 olmalıdır (şu an %{st}).";
        if (istek.Count(g => g.Tur == BilesenTuru.Final) != 1) return "Planda tam olarak bir final bileşeni bulunmalıdır (bütünleme finalin yerine geçer).";
        if (istek.Count(g => g.Tur == BilesenTuru.Vize) > 1) return "Planda en fazla bir vize (ara sınav) bulunabilir; diğer sınavlar için Kısa Sınav türünü kullanın.";
        if (istek.Count(g => g.Tur == BilesenTuru.Bonus) > 1) return "Planda en fazla bir bonus bileşeni bulunabilir.";
        if (istek.GroupBy(g => Metin.Duzelt(g.Ad).ToLowerInvariant()).FirstOrDefault(x => x.Count() > 1) is { } t)
            return $"\"{Metin.Duzelt(t.First().Ad)}\" adı birden fazla bileşende kullanılmış.";
        return null;
    }

    private static string? Dogrula(List<BilesenKaydi> istek, List<DegerlendirmeBileseni> mevcut)
    {
        if (istek.Any(g => g.Tur == BilesenTuru.Bonus)) return "Bonus yalnızca gruplu planda tanımlanabilir.";
        if (istek.Count == 0) return null;
        if (istek.Count > 12) return "En fazla 12 bileşen tanımlanabilir.";
        foreach (var g in istek)
        {
            var ad = Metin.Duzelt(g.Ad);
            if (!Enum.IsDefined(g.Tur)) return "Geçersiz bileşen türü.";
            if (ad.Length is < 2 or > 50) return "Bileşen adı 2-50 karakter olmalıdır.";
            if (g.Agirlik is < 1 or > 100) return $"{ad}: ağırlık 1 ile 100 arasında olmalıdır.";
            if (g.Id is { } bid && mevcut.All(m => m.Id != bid)) return $"{ad}: bileşen bu derse ait değil.";
        }
        if (istek.Sum(g => g.Agirlik) is var toplam and not 100) return $"Ağırlıkların toplamı %100 olmalıdır (şu an %{toplam}).";
        if (istek.Count(g => g.Tur == BilesenTuru.Final) != 1) return "Planda tam olarak bir final bileşeni bulunmalıdır (bütünleme finalin yerine geçer).";
        if (istek.Count(g => g.Tur == BilesenTuru.Vize) > 1) return "Planda en fazla bir vize (ara sınav) bulunabilir; diğer sınavlar için Kısa Sınav türünü kullanın.";
        if (istek.GroupBy(g => Metin.Duzelt(g.Ad).ToLowerInvariant()).FirstOrDefault(x => x.Count() > 1) is { } t)
            return $"\"{Metin.Duzelt(t.First().Ad)}\" adı birden fazla bileşende kullanılmış.";
        return null;
    }

    private async Task<DegerlendirmePlani> Plan(int dersId)
    {
        var bilesenler = await db.DegerlendirmeBilesenleri.AsNoTracking().Where(b => b.DersId == dersId).OrderBy(b => b.SiraNo)
            .Select(b => new { b.Id, b.Tur, b.Ad, b.Agirlik, b.SiraNo, b.Grup, Sayi = b.Notlar.Count }).ToListAsync();
        var ogrenciSayisi = await db.SinavSonuclari.Where(s => s.Sinav.DersId == dersId).Select(s => s.OgrenciId).Distinct().CountAsync();
        var sorumlu = await db.SorumluMuAsync(dersId, User.KullaniciId());
        var egitmen = sorumlu || await db.EgitmenMiAsync(dersId, User.KullaniciId());
        if (bilesenler.Count == 0)
        {
            var ayar = await KuralServisi.DersIcinAsync(db, await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == dersId));
            return new DegerlendirmePlani(false, sorumlu, egitmen, ogrenciSayisi,
            [
                new(0, nameof(BilesenTuru.Vize), "Vize", 100, 1, true, 0, Grup: nameof(DegerlendirmeGrubu.AraSinav), GrupIci: 100, Etkin: ayar.VizeAgirligi),
                new(0, nameof(BilesenTuru.Final), "Final", 100, 2, true, 0, Grup: nameof(DegerlendirmeGrubu.DonemSonu), GrupIci: 100, Etkin: ayar.FinalAgirligi),
            ], ayar.VizeAgirligi, ayar.FinalAgirligi, true, $"Ara Sınav Grubu %{ayar.VizeAgirligi} (Vize %100); Dönem Sonu Grubu %{ayar.FinalAgirligi} (Final %100)");
        }
        var sinavlar = await db.Sinavlar.AsNoTracking().Where(s => s.DersId == dersId && s.BilesenId != null).ToListAsync();
        var araGrup = await db.Dersler.Where(d => d.Id == dersId).Select(d => d.AraGrupAgirligi).FirstAsync();
        var varliklar = bilesenler.Select(b => new DegerlendirmeBileseni { Id = b.Id, Tur = b.Tur, Ad = b.Ad, Agirlik = b.Agirlik, SiraNo = b.SiraNo, Grup = b.Grup }).ToList();
        var cozulmus = PlanHesabi.Coz(varliklar, araGrup);
        var oranlar = cozulmus.Ara.Bilesenler.Concat(cozulmus.DonemSonu.Bilesenler).ToDictionary(x => x.Bilesen.Id);
        return new DegerlendirmePlani(true, sorumlu, egitmen, ogrenciSayisi, bilesenler.Select(b =>
        {
            var s = sinavlar.FirstOrDefault(x => x.BilesenId == b.Id);
            var o = oranlar.GetValueOrDefault(b.Id);
            var grup = varliklar.First(v => v.Id == b.Id).EtkinGrup;
            return new BilesenBilgisi(b.Id, b.Tur.ToString(), b.Ad, b.Agirlik, b.SiraNo, b.Tur is BilesenTuru.Vize or BilesenTuru.Final, b.Sayi,
                s is null ? null : SinavAnahtari.Yol(s), s?.Durum.ToString(), s?.TamamlananAdim ?? 0, s?.Format.ToString(),
                grup.ToString(), Math.Round(o?.GrupIci ?? 0, 2), Math.Round(o?.Etkin ?? 0, 2));
        }).ToList(), cozulmus.Ara.Agirlik, cozulmus.DonemSonu.Agirlik, araGrup is not null, PlanHesabi.Aciklama(cozulmus));
    }
}

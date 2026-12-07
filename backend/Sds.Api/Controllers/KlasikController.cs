using System.Globalization;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using Sds.Api.Dosyalar;

namespace Sds.Api.Controllers;

/// <summary>Karma sınavın klasik soruları: TestPuani cevap anahtarındaki test sorularının toplam puanıdır.</summary>
public record KlasikAyarlari(int TestSoruSayisi, decimal TestPuani, int KlasikSoruSayisi, List<SoruPuani> Sorular, bool NotlarYuklendi);
public record KlasikAyarKaydi(List<decimal> Puanlar);
public record KlasikNotSonucu(int Puanlanan, int NotuOlmayan, List<string> SinavaGirmeyenler, List<string> ListedeOlmayanlar, List<string> Uyarilar);

/// <summary>
/// Karma sınav: test soruları optikten (1…T), klasik sorular not dosyasından (T+1…T+K) puanlanır. Klasik soru puanları cevap
/// anahtarından sonra (2. adım) belirlenir; notlar eşleştirmeden sonra (4. adım) yüklenir. Öğrencinin sınav puanı ikisinin toplamıdır.
/// </summary>
[ApiController]
[Route("api/sinavlar/{id:int}/klasik")]
[Authorize(Policy = Yetki.OgretimUyesi)]
public class KlasikController(SdsDbContext db) : ControllerBase
{
    [HttpGet("ayarlar")]
    public async Task<ActionResult<KlasikAyarlari>> AyarGetir(int id)
    {
        var sinav = await KarmaSinav(id);
        if (sinav is null) return NotFound(new { mesaj = "Karma sınav bulunamadı." });
        return await Ayarlar(sinav);
    }

    /// <summary>
    /// Klasik soruların puanlarını kaydeder (listedeki her eleman bir klasik soru). Test cevap anahtarı önce kaydedilmiş olmalıdır.
    /// Soru sayısı değişirse yüklenmiş klasik notlar silinir; puan değişirse yeniden yüklenmesi gerekir.
    /// </summary>
    [HttpPut("ayarlar")]
    [Islem(IslemKategorisi.Sinav, "Klasik soru ayarları kaydedildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<KlasikAyarlari>> AyarKaydet(int id, KlasikAyarKaydi istek)
    {
        var sinav = await KarmaSinav(id);
        if (sinav is null) return NotFound(new { mesaj = "Karma sınav bulunamadı." });
        if (sinav.TamamlananAdim < 2) return BadRequest(new { mesaj = "Önce test sorularının cevap anahtarını kaydedin." });
        var puanlar = istek.Puanlar ?? [];
        if (puanlar.Count is < 1 or > 20) return BadRequest(new { mesaj = "Klasik soru sayısı 1 ile 20 arasında olmalıdır." });
        if (puanlar.Any(p => p <= 0 || p > 1000)) return BadRequest(new { mesaj = "Her klasik sorunun puanı 0'dan büyük olmalıdır." });

        var mevcut = await db.SinavSorulari.Where(s => s.SinavId == id && s.Klasik).OrderBy(s => s.SoruNo).ToListAsync();
        var degisti = mevcut.Count != puanlar.Count || mevcut.Zip(puanlar).Any(x => x.First.Puan != x.Second);
        var t = sinav.TestSoruSayisi;
        if (degisti)
        {
            // Klasik notlar ve klasik soruların öğrenme çıktısı eşleştirmesi geçersiz olur
            var nolar = mevcut.Select(m => m.SoruNo).ToList();
            db.SoruCevaplari.RemoveRange(await db.SoruCevaplari.Where(c => c.SinavSonucu.SinavId == id && nolar.Contains(c.SoruNo)).ToListAsync());
            if (mevcut.Count != puanlar.Count)
                db.SoruOgrenmeCiktilari.RemoveRange(await db.SoruOgrenmeCiktilari.Where(c => c.SinavId == id && nolar.Contains(c.SoruNo)).ToListAsync());
            db.SinavSorulari.RemoveRange(mevcut);
            for (var i = 0; i < puanlar.Count; i++)
                db.SinavSorulari.Add(new SinavSorusu { SinavId = id, SoruNo = t + i + 1, Puan = puanlar[i], Klasik = true });
            var testPuani = await db.SinavSorulari.Where(s => s.SinavId == id && !s.Klasik).SumAsync(s => s.Puan);
            sinav.KlasikSoruSayisi = puanlar.Count;
            sinav.SoruSayisi = t + puanlar.Count;
            sinav.MaksimumPuan = testPuani + puanlar.Sum();
            sinav.KlasikNotlarYuklendi = false;
            if (sinav.Durum == SinavDurumu.Tamamlandi) sinav.Durum = SinavDurumu.Taslak;
            sinav.TamamlananAdim = Math.Min(sinav.TamamlananAdim, 3);
            sinav.GuncellemeTarihi = DateTime.UtcNow;
            await db.SaveChangesAsync();
            if (sinav.TamamlananAdim >= 3)
            {
                await SinavPuanlama.YenidenHesaplaAsync(db, sinav);
                await db.SaveChangesAsync();
            }
        }
        HttpContext.IslemAyrintisi($"{puanlar.Count} klasik soru: {string.Join(", ", puanlar.Select((p, i) => $"S{t + i + 1} {p:0.##}p"))}");
        return await Ayarlar(sinav);
    }

    /// <summary>Klasik not şablonu: sınava giren (eşleşmiş) öğrenciler ve klasik soru sütunları (S{T+1} …).</summary>
    [HttpGet("sablon")]
    public async Task<IActionResult> Sablon(int id)
    {
        var sinav = await KarmaSinav(id);
        if (sinav is null) return NotFound(new { mesaj = "Karma sınav bulunamadı." });
        var sorular = await db.SinavSorulari.Where(s => s.SinavId == id && s.Klasik).OrderBy(s => s.SoruNo).ToListAsync();
        if (sorular.Count == 0) return BadRequest(new { mesaj = "Önce klasik soruların puanlarını kaydedin." });
        var sonuclar = await db.SinavSonuclari.Where(s => s.SinavId == id).Include(s => s.Ogrenci).Include(s => s.SoruCevaplari).ToListAsync();
        var girenler = sonuclar.Where(s => s.SinavaGirdi).OrderBy(s => s.Ogrenci.OgrenciNo).ToList();

        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Klasik Notlar");
        ws.Cell(1, 1).Value = "OGRENCINO";
        ws.Cell(1, 2).Value = "ADSOYAD";
        for (var i = 0; i < sorular.Count; i++)
        {
            ws.Cell(1, i + 3).Value = $"S{sorular[i].SoruNo}";
            ws.Cell(1, i + 3).CreateComment().AddText($"Klasik soru, en fazla {sorular[i].Puan.ToString("0.##", CultureInfo.InvariantCulture)} puan");
        }
        ws.Row(1).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#FFF2CC"));
        for (var r = 0; r < girenler.Count; r++)
        {
            ws.Cell(r + 2, 1).Value = girenler[r].Ogrenci.OgrenciNo;
            ws.Cell(r + 2, 1).Style.NumberFormat.Format = "@";
            ws.Cell(r + 2, 2).Value = girenler[r].Ogrenci.AdSoyad;
            for (var i = 0; i < sorular.Count; i++)
                if (girenler[r].SoruCevaplari.FirstOrDefault(c => c.SoruNo == sorular[i].SoruNo) is { } c) ws.Cell(r + 2, i + 3).Value = c.Puan;
        }
        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Klasik_Not_Sablonu_{sinav.Id}.xlsx");
    }

    /// <summary>
    /// Klasik soru puanlarını yükler. Yalnızca sınava giren (optikle eşleşmiş) öğrencilere işlenir; dosyada olmayan veya
    /// satırı boş olan giren öğrencinin klasik puanı 0 sayılır. Her puan 0 ile sorunun puanı arasında olmalıdır. Klasik notlar
    /// daha önce yüklendiyse ve dosya puan değiştiriyorsa gerekçe istenir (409); gerekçe her değişen soruyla not geçmişine yazılır.
    /// </summary>
    [HttpPost("notlar")]
    [RequestSizeLimit(DosyalarController.EnBuyukBoyut)]
    [Islem(IslemKategorisi.Not, "Klasik soru notları yüklendi", IslemHedefi.Sinav)]
    public async Task<ActionResult<KlasikNotSonucu>> NotYukle(int id, IFormFile dosya, [FromForm] string? gerekce = null)
    {
        var sinav = await KarmaSinav(id);
        if (sinav is null) return NotFound(new { mesaj = "Karma sınav bulunamadı." });
        if (sinav.TamamlananAdim < 3) return BadRequest(new { mesaj = "Önce veri eşleştirmeyi tamamlayın." });
        var sorular = await db.SinavSorulari.Where(s => s.SinavId == id && s.Klasik).OrderBy(s => s.SoruNo).ToListAsync();
        if (sorular.Count == 0) return BadRequest(new { mesaj = "Önce klasik soruların puanlarını kaydedin." });
        if (dosya is null || dosya.Length == 0 || !dosya.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { mesaj = "Klasik not şablonunu .xlsx olarak yükleyin." });

        NotTablosuSonucu tablo;
        try
        {
            using var akis = dosya.OpenReadStream();
            tablo = ExcelOkuyucu.NotTablosuOku(akis);
        }
        catch (DosyaOkumaHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }

        // S21, Soru21, 21 … biçimlerindeki sütunları klasik soru numarasına eşle
        var sutunlar = new Dictionary<int, string>();
        foreach (var b in tablo.Sutunlar)
        {
            var rakam = new string(Metin.Anahtar(b).Where(char.IsDigit).ToArray());
            if (int.TryParse(rakam, out var no) && sorular.Any(q => q.SoruNo == no)) sutunlar.TryAdd(no, b);
        }
        var eksik = sorular.Where(q => !sutunlar.ContainsKey(q.SoruNo)).Select(q => $"S{q.SoruNo}").ToList();
        if (eksik.Count > 0)
            return BadRequest(new { mesaj = $"Dosyada şu klasik soruların sütunu yok: {string.Join(", ", eksik)}. Klasik sorular S{sorular[0].SoruNo}'den başlar." });

        var hatalar = new List<string>();
        foreach (var satir in tablo.Satirlar)
            foreach (var q in sorular)
                if (satir.Degerler[sutunlar[q.SoruNo]] is { } p && (p < 0 || p > q.Puan))
                    hatalar.Add($"{satir.OgrenciNo} S{q.SoruNo}: {p:0.##} (en fazla {q.Puan:0.##})");
        if (hatalar.Count > 0)
            return BadRequest(new { mesaj = $"Soru puanını aşan veya negatif değerler var: {string.Join("; ", hatalar.Take(5))}{(hatalar.Count > 5 ? $" ve {hatalar.Count - 5} tane daha" : "")}." });

        var satirlar = tablo.Satirlar.GroupBy(s => s.OgrenciNo).ToDictionary(g => g.Key, g => g.First());
        var sonuclar = await db.SinavSonuclari.Include(s => s.Ogrenci).Include(s => s.SoruCevaplari).Where(s => s.SinavId == id).ToListAsync();
        var klasikNolar = sorular.Select(q => q.SoruNo).ToHashSet();
        var once = SoruPuanDegisikligi.Al(sonuclar, klasikNolar);
        int puanlanan = 0, notuOlmayan = 0;
        var girmeyenler = new List<string>();
        foreach (var s in sonuclar)
        {
            var eski = s.SoruCevaplari.Where(c => klasikNolar.Contains(c.SoruNo)).ToList();
            db.SoruCevaplari.RemoveRange(eski);
            s.SoruCevaplari.RemoveAll(eski.Contains);
            satirlar.TryGetValue(s.Ogrenci.OgrenciNo, out var satir);
            if (!s.SinavaGirdi)
            {
                if (satir is not null && satir.Degerler.Values.Any(v => v is not null)) girmeyenler.Add(s.Ogrenci.OgrenciNo);
                continue;
            }
            if (satir is null || satir.Degerler.Values.All(v => v is null)) notuOlmayan++;
            else puanlanan++;
            foreach (var q in sorular)
            {
                var p = satir?.Degerler[sutunlar[q.SoruNo]];
                s.SoruCevaplari.Add(new SoruCevabi { SoruNo = q.SoruNo, Puan = p ?? 0, DogruMu = p is null ? null : p == q.Puan });
            }
            // Ham puan = test kısmı (optik) + klasik kısım
            s.HamPuan = s.SoruCevaplari.Sum(c => c.Puan);
        }

        // Klasik notlar daha önce yüklendiyse değişiklikler gerekçeyle not geçmişine yazılır
        if (sinav.KlasikNotlarYuklendi && SoruPuanDegisikligi.Farklar(once, sonuclar, klasikNolar) is { Count: > 0 } farklar)
        {
            if (NotGecmisi.GerekceHatasi(gerekce) is not null)
                return Conflict(new NotDosyasiOnayi(
                    $"Dosya {farklar.Count} öğrencinin klasik notunu değiştiriyor. Değişikliklerin nedenini yazıp yeniden yükleyin.", true, SoruPuanDegisikligi.Satirlar(farklar)));
            var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav, gerekce!);
            SoruPuanDegisikligi.GecmiseYaz(gecmis, farklar, NotDegisiklikTuru.NotDosyasi);
        }

        sinav.KlasikNotlarYuklendi = true;
        sinav.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var listeNumaralari = sonuclar.Select(s => s.Ogrenci.OgrenciNo).ToHashSet();
        var listedeOlmayan = satirlar.Keys.Where(no => !listeNumaralari.Contains(no)).Order().ToList();
        HttpContext.IslemAyrintisi($"{puanlanan} öğrenci puanlandı" + (notuOlmayan > 0 ? $", {notuOlmayan} öğrencinin klasik notu yok (0)" : ""));
        return new KlasikNotSonucu(puanlanan, notuOlmayan, girmeyenler.Order().ToList(), listedeOlmayan, tablo.Uyarilar);
    }

    private async Task<Sinav?> KarmaSinav(int id)
    {
        var s = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        return s is { Format: SinavFormati.Karma } ? s : null;
    }

    private async Task<KlasikAyarlari> Ayarlar(Sinav sinav)
    {
        var sorular = await db.SinavSorulari.Where(s => s.SinavId == sinav.Id).OrderBy(s => s.SoruNo).ToListAsync();
        var klasik = sorular.Where(s => s.Klasik).Select(s => new SoruPuani(s.SoruNo, s.Puan)).ToList();
        return new KlasikAyarlari(sinav.TestSoruSayisi, sorular.Where(s => !s.Klasik).Sum(s => s.Puan), klasik.Count, klasik, sinav.KlasikNotlarYuklendi);
    }
}

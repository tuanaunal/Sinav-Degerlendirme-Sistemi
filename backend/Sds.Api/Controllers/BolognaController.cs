using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

public record ProgramCiktisiBilgisi(int Id, int SiraNo, string Aciklama);

/// <summary>Katkilar: program çıktısı numarası → katkı düzeyi (1-5). Id null ise yeni çıktıdır.</summary>
public record BolognaCiktisi(int? Id, string Aciklama, Dictionary<int, int> Katkilar, bool SinavdaKullaniliyor = false);

public record BolognaBilgisi(
    int DersId, string Kod, string Ad, string Bolum, decimal? Akts, int? TeorikSaat, int? UygulamaSaat, bool Secmeli,
    bool Duzenleyebilir, List<ProgramCiktisiBilgisi> ProgramCiktilari, List<BolognaCiktisi> OgrenmeCiktilari, int? Yariyil = null, decimal? Kredi = null,
    string? Kilit = null);

public record BolognaKaydi(decimal? Akts, int? TeorikSaat, int? UygulamaSaat, bool Secmeli, List<BolognaCiktisi> OgrenmeCiktilari,
    int? Yariyil = null, decimal? Kredi = null);

/// <summary>Excel'den okunan bilgiler: kaydedilmez, ekranda önizlenip öğretim elemanı onaylayınca kaydedilir.</summary>
public record BolognaExcelOnizleme(BolognaKaydi Kayit, List<string> Uyarilar, List<string>? Degisiklikler = null);

/// <summary>
/// Bologna ders bilgi paketi: AKTS, haftalık saatler, öğrenme çıktıları ve öğrenme çıktısı–program çıktısı katkı matrisi.
/// Bilgiler elle veya Excel şablonuyla girilir. Dersi gören herkes okur; dersin eğitmenleri düzenler.
/// </summary>
[ApiController]
[Route("api/dersler/{id:int}/bologna")]
[Authorize(Policy = Yetki.Okuyucu)]
public class BolognaController(SdsDbContext db) : ControllerBase
{
    private const string BilgiSayfasi = "Ders Bilgileri";
    private const string CiktiSayfasi = "Öğrenme Çıktıları";
    private const string ProgramSayfasi = "Program Çıktıları";

    [HttpGet]
    public async Task<ActionResult<BolognaBilgisi>> Getir(int id)
    {
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        var ders = await gorulebilir.AsNoTracking().Include(d => d.Bolum).FirstOrDefaultAsync(d => d.Id == id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        return await Bilgi(ders);
    }

    [HttpPut]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Bologna bilgileri kaydedildi", IslemHedefi.Ders)]
    public async Task<ActionResult<BolognaBilgisi>> Kaydet(int id, BolognaKaydi istek)
    {
        if (!await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        if ((await BolognaAktarimServisi.KilitlerAsync(db, [id])).TryGetValue(id, out var kilit)) return Conflict(new { mesaj = kilit });
        var ders = await db.Dersler.Include(d => d.Bolum).Include(d => d.OgrenmeCiktilari).ThenInclude(c => c.Katkilar)
            .FirstAsync(d => d.Id == id);
        var programCiktilari = await db.ProgramCiktilari.Where(p => p.BolumId == ders.BolumId).ToListAsync();
        if (Dogrula(istek, programCiktilari, ders) is { } hata) return BadRequest(new { mesaj = hata });

        // Silinecek çıktılar: sınav sorularına bağlı olan silinemez
        var gelenIdler = istek.OgrenmeCiktilari.Where(c => c.Id is not null).Select(c => c.Id!.Value).ToHashSet();
        var silinecek = ders.OgrenmeCiktilari.Where(c => !gelenIdler.Contains(c.Id)).ToList();
        var kullanilan = await db.SoruOgrenmeCiktilari.Where(s => silinecek.Select(c => c.Id).Contains(s.OgrenmeCiktisiId))
            .Select(s => s.OgrenmeCiktisiId).Distinct().ToListAsync();
        if (kullanilan.Count > 0)
        {
            var sira = string.Join(", ", silinecek.Where(c => kullanilan.Contains(c.Id)).Select(c => $"ÖÇ{c.SiraNo}"));
            return Conflict(new { mesaj = $"{sira} sınav sorularıyla ilişkilendirilmiş; silinemez. Açıklamasını değiştirebilirsiniz." });
        }

        ders.Akts = istek.Akts;
        ders.Yariyil = istek.Yariyil;
        ders.Kredi = istek.Kredi;
        ders.TeorikSaat = istek.TeorikSaat;
        ders.UygulamaSaat = istek.UygulamaSaat;
        ders.Secmeli = istek.Secmeli;

        foreach (var c in silinecek)
        {
            db.CiktiKatkilari.RemoveRange(c.Katkilar);
            db.OgrenmeCiktilari.Remove(c);
        }
        // Sıra numaraları geçici olarak kaydırılır, sonra ekrandaki sıraya göre 1..n verilir
        var sira0 = 1000;
        for (var i = 0; i < istek.OgrenmeCiktilari.Count; i++)
        {
            var g = istek.OgrenmeCiktilari[i];
            var c = g.Id is { } cid ? ders.OgrenmeCiktilari.Single(x => x.Id == cid) : new OgrenmeCiktisi { DersId = id };
            if (g.Id is null) ders.OgrenmeCiktilari.Add(c);
            c.Aciklama = g.Aciklama.Trim();
            c.SiraNo = sira0 + i + 1;
            // Katkılar yerinde güncellenir: değişen düzey yazılır, 0 olan silinir, yeni olan eklenir
            foreach (var pc in programCiktilari)
            {
                var duzey = g.Katkilar.GetValueOrDefault(pc.SiraNo);
                var mevcut = c.Katkilar.FirstOrDefault(k => k.ProgramCiktisiId == pc.Id);
                if (duzey == 0 && mevcut is not null) c.Katkilar.Remove(mevcut);
                else if (duzey > 0 && mevcut is not null) mevcut.Duzey = duzey;
                else if (duzey > 0) c.Katkilar.Add(new CiktiKatkisi { OgrenmeCiktisi = c, ProgramCiktisiId = pc.Id, Duzey = duzey });
            }
        }
        await db.SaveChangesAsync();
        var kalan = ders.OgrenmeCiktilari.Where(c => !silinecek.Contains(c)).OrderBy(c => c.SiraNo).ToList();
        for (var i = 0; i < kalan.Count; i++) kalan[i].SiraNo = i + 1;
        await db.SaveChangesAsync();

        var katki = istek.OgrenmeCiktilari.Sum(c => c.Katkilar.Count(k => k.Value > 0));
        HttpContext.IslemAyrintisi($"AKTS {istek.Akts?.ToString("0.#") ?? "-"}; {istek.OgrenmeCiktilari.Count} öğrenme çıktısı; {katki} katkı ilişkisi" +
                                   (silinecek.Count > 0 ? $"; {silinecek.Count} çıktı silindi" : ""));
        return await Bilgi(ders);
    }

    /// <summary>Dersin mevcut bilgileriyle doldurulmuş Excel şablonu (boş ders için yalnızca başlıklar).</summary>
    [HttpGet("excel")]
    public async Task<IActionResult> Sablon(int id)
    {
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        var ders = await gorulebilir.AsNoTracking().Include(d => d.Bolum).FirstOrDefaultAsync(d => d.Id == id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });
        var b = await Bilgi(ders);

        using var kitap = new XLWorkbook();
        var bilgi = kitap.Worksheets.Add(BilgiSayfasi);
        (string, object?)[] satirlar =
        [
            ("Ders Kodu", b.Kod), ("Ders Adı", b.Ad), ("Bölüm", b.Bolum), ("Yarıyıl", b.Yariyil), ("Kredi (ulusal)", b.Kredi), ("AKTS", b.Akts), ("Teorik (saat/hafta)", b.TeorikSaat),
            ("Uygulama (saat/hafta)", b.UygulamaSaat), ("Türü (Zorunlu/Seçmeli)", b.Secmeli ? "Seçmeli" : "Zorunlu"),
        ];
        for (var i = 0; i < satirlar.Length; i++)
        {
            bilgi.Cell(i + 1, 1).Value = satirlar[i].Item1;
            bilgi.Cell(i + 1, 2).Value = satirlar[i].Item2 switch { null => "", decimal d => d, int n => n, var v => v.ToString() };
        }
        // Not satırı tablonun hemen altına yazılır
        bilgi.Column(1).Style.Font.Bold = true;
        bilgi.Range(1, 1, 3, 2).Style.Fill.BackgroundColor = XLColor.FromHtml("#F1F5F9");
        bilgi.Cell(satirlar.Length + 2, 1).Value = "Ders kodu, adı ve bölüm bilgi amaçlıdır; yüklemede yarıyıl, kredi, AKTS, saatler ve tür okunur.";
        bilgi.Cell(satirlar.Length + 2, 1).Style.Font.Italic = true;
        bilgi.Columns().AdjustToContents();

        var cikti = kitap.Worksheets.Add(CiktiSayfasi);
        cikti.Cell(1, 1).Value = "ÖÇ No";
        cikti.Cell(1, 2).Value = "Öğrenme Çıktısı";
        for (var j = 0; j < b.ProgramCiktilari.Count; j++) cikti.Cell(1, 3 + j).Value = $"PÇ{b.ProgramCiktilari[j].SiraNo}";
        cikti.Row(1).Style.Font.Bold = true;
        for (var i = 0; i < b.OgrenmeCiktilari.Count; i++)
        {
            var c = b.OgrenmeCiktilari[i];
            cikti.Cell(i + 2, 1).Value = i + 1;
            cikti.Cell(i + 2, 2).Value = c.Aciklama;
            for (var j = 0; j < b.ProgramCiktilari.Count; j++)
                if (c.Katkilar.TryGetValue(b.ProgramCiktilari[j].SiraNo, out var d)) cikti.Cell(i + 2, 3 + j).Value = d;
        }
        var sonSatir = Math.Max(b.OgrenmeCiktilari.Count + 1, 11);
        if (b.ProgramCiktilari.Count > 0)
        {
            var aralik = cikti.Range(2, 3, sonSatir, 2 + b.ProgramCiktilari.Count);
            aralik.CreateDataValidation().WholeNumber.Between(0, 5);
            aralik.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
        cikti.Column(2).Width = 70;
        cikti.Cell(sonSatir + 2, 2).Value = "Katkı düzeyi: boş/0 katkı yok, 1 çok az, 2 az, 3 orta, 4 yüksek, 5 çok yüksek. Yeni çıktıları alt satırlara ekleyin.";
        cikti.Cell(sonSatir + 2, 2).Style.Font.Italic = true;

        var program = kitap.Worksheets.Add(ProgramSayfasi);
        program.Cell(1, 1).Value = "PÇ No";
        program.Cell(1, 2).Value = $"{b.Bolum} Program Çıktısı";
        program.Row(1).Style.Font.Bold = true;
        for (var j = 0; j < b.ProgramCiktilari.Count; j++)
        {
            program.Cell(j + 2, 1).Value = $"PÇ{b.ProgramCiktilari[j].SiraNo}";
            program.Cell(j + 2, 2).Value = b.ProgramCiktilari[j].Aciklama;
        }
        program.Column(2).Width = 100;
        program.Column(2).Style.Alignment.WrapText = true;

        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return File(akis.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Bologna_{b.Kod}.xlsx");
    }

    /// <summary>Ders bilgi formu (PDF, Word veya Excel): AKTS, saatler, öğrenme çıktıları ve program çıktılarına katkı matrisi.</summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor(int id, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sonuc = await Getir(id);
        if (sonuc.Value is not { } bilgi) return sonuc.Result!;
        var ders = await RaporImzalari.DersiAsync(db, id);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporEkBelgeleri.Bologna(ders, bilgi) with { Imzalar = await RaporImzalari.DersAsync(db, ders) }, b);
        return File(icerik, mime, ad);
    }

    /// <summary>
    /// Doldurulmuş şablonu okur ve önizleme döndürür (kaydetmez). Öğrenme çıktıları açıklamasına göre mevcut çıktılarla
    /// eşleştirilir; eşleşmeyenler yeni çıktı olur. Listede olmayan mevcut çıktılar kaydedilince silinir.
    /// </summary>
    [HttpPost("excel")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [RequestSizeLimit(DosyalarController.EnBuyukBoyut)]
    public async Task<ActionResult<BolognaExcelOnizleme>> ExcelOku(int id, IFormFile dosya)
    {
        if (!await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        if (dosya is null || dosya.Length == 0 || !dosya.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { mesaj = "Bologna şablonunu .xlsx olarak yükleyin." });

        var ders = await db.Dersler.AsNoTracking().Include(d => d.OgrenmeCiktilari).FirstAsync(d => d.Id == id);
        var pcSiralari = await db.ProgramCiktilari.Where(p => p.BolumId == ders.BolumId).Select(p => p.SiraNo).ToListAsync();
        var uyarilar = new List<string>();
        try
        {
            using var akis = dosya.OpenReadStream();
            using var kitap = new XLWorkbook(akis);
            if (!kitap.TryGetWorksheet(CiktiSayfasi, out var cikti))
                return BadRequest(new { mesaj = $"Dosyada \"{CiktiSayfasi}\" sayfası yok. Bologna ekranından indirdiğiniz şablonu kullanın." });

            decimal? akts = ders.Akts, kredi = ders.Kredi; int? teorik = ders.TeorikSaat, uygulama = ders.UygulamaSaat, yariyil = ders.Yariyil; var secmeli = ders.Secmeli;
            if (kitap.TryGetWorksheet(BilgiSayfasi, out var bilgi))
            {
                foreach (var satir in bilgi.RowsUsed())
                {
                    var ad = satir.Cell(1).GetString().Trim().ToLowerInvariant();
                    var deger = satir.Cell(2);
                    if (ad.StartsWith("akts")) akts = Sayi(deger, "AKTS", 0, 60, uyarilar) is { } a ? a : null;
                    else if (ad.StartsWith("yarıyıl") || ad.StartsWith("yariyil")) yariyil = (int?)Sayi(deger, "Yarıyıl", 1, 12, uyarilar);
                    else if (ad.StartsWith("kredi")) kredi = Sayi(deger, "Kredi", 0, 30, uyarilar);
                    else if (ad.StartsWith("teorik")) teorik = (int?)Sayi(deger, "Teorik saat", 0, 40, uyarilar);
                    else if (ad.StartsWith("uygulama")) uygulama = (int?)Sayi(deger, "Uygulama saati", 0, 40, uyarilar);
                    else if (ad.StartsWith("tür")) secmeli = deger.GetString().Trim().StartsWith("Seç", StringComparison.OrdinalIgnoreCase);
                }
            }

            // Başlık satırındaki "PÇn" sütunları
            var sutunlar = new Dictionary<int, int>(); // sütun → PÇ sıra no
            foreach (var hucre in cikti.Row(1).CellsUsed())
            {
                var metin = hucre.GetString().Trim().ToUpperInvariant().Replace("Ç", "C");
                if (metin.StartsWith("PC") && int.TryParse(metin[2..], out var no))
                {
                    if (pcSiralari.Contains(no)) sutunlar[hucre.Address.ColumnNumber] = no;
                    else uyarilar.Add($"{hucre.GetString()} sütunu bölümün program çıktıları arasında yok; okunmadı.");
                }
            }

            var liste = new List<BolognaCiktisi>();
            foreach (var satir in cikti.RowsUsed().Skip(1))
            {
                var aciklama = satir.Cell(2).GetString().Trim();
                if (aciklama.Length == 0 || aciklama.StartsWith("Katkı düzeyi:")) continue;
                var katkilar = new Dictionary<int, int>();
                foreach (var (sutun, no) in sutunlar)
                {
                    var h = satir.Cell(sutun);
                    if (h.IsEmpty()) continue;
                    if (!h.TryGetValue<double>(out var d) || d < 0 || d > 5 || d != Math.Floor(d))
                    {
                        uyarilar.Add($"{satir.RowNumber()}. satır PÇ{no}: \"{h.GetString()}\" geçerli bir katkı düzeyi değil (0-5); boş sayıldı.");
                        continue;
                    }
                    if (d > 0) katkilar[no] = (int)d;
                }
                var mevcut = ders.OgrenmeCiktilari.FirstOrDefault(c => string.Equals(c.Aciklama.Trim(), aciklama, StringComparison.OrdinalIgnoreCase));
                liste.Add(new BolognaCiktisi(mevcut?.Id, aciklama, katkilar));
            }
            if (liste.Count == 0) return BadRequest(new { mesaj = "Şablonda öğrenme çıktısı bulunamadı." });
            var silinecek = ders.OgrenmeCiktilari.Count(c => liste.All(l => l.Id != c.Id));
            if (silinecek > 0) uyarilar.Add($"Mevcut {silinecek} öğrenme çıktısı dosyada yok; kaydederseniz silinecek.");
            var kayit = new BolognaKaydi(akts, teorik, uygulama, secmeli, liste, yariyil, kredi);
            // Yönerge: Bologna güncellemesinde eski ve yeni bilgiler karşılaştırılır, değişiklikler onayla uygulanır
            var mevcutVeri = await BolognaKarsilastirici.DersVerisiAsync(db, id);
            var yeniVeri = mevcutVeri with
            {
                Yariyil = yariyil, Kredi = kredi, Akts = akts, Teorik = teorik, Uygulama = uygulama, Secmeli = secmeli,
                Ciktilar = liste.Select((c, i) => new BolognaCiktiVerisi(i + 1, c.Aciklama, c.Katkilar)).ToList(),
            };
            return new BolognaExcelOnizleme(kayit, uyarilar, BolognaKarsilastirici.Karsilastir(mevcutVeri, yeniVeri));
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return BadRequest(new { mesaj = "Excel dosyası okunamadı. Bologna ekranından indirdiğiniz şablonu kullanın." });
        }
    }

    private static decimal? Sayi(IXLCell h, string ad, decimal min, decimal max, List<string> uyarilar)
    {
        if (h.IsEmpty()) return null;
        if (h.TryGetValue<double>(out var d) && (decimal)d >= min && (decimal)d <= max) return (decimal)d;
        uyarilar.Add($"{ad} \"{h.GetString()}\" geçerli değil ({min}-{max}); boş bırakıldı.");
        return null;
    }

    private static string? Dogrula(BolognaKaydi k, List<ProgramCiktisi> programCiktilari, Ders ders)
    {
        if (k.Akts is < 0 or > 60) return "AKTS 0 ile 60 arasında olmalıdır.";
        if (k.TeorikSaat is < 0 or > 40 || k.UygulamaSaat is < 0 or > 40) return "Haftalık saatler 0 ile 40 arasında olmalıdır.";
        if (k.OgrenmeCiktilari is null || k.OgrenmeCiktilari.Count == 0) return "En az bir öğrenme çıktısı girilmelidir.";
        if (k.OgrenmeCiktilari.Count > 30) return "En fazla 30 öğrenme çıktısı girilebilir.";
        var siralar = programCiktilari.Select(p => p.SiraNo).ToHashSet();
        for (var i = 0; i < k.OgrenmeCiktilari.Count; i++)
        {
            var c = k.OgrenmeCiktilari[i];
            var aciklama = (c.Aciklama ?? "").Trim();
            if (aciklama.Length is < 5 or > 500) return $"ÖÇ{i + 1}: açıklama 5-500 karakter olmalıdır.";
            if (c.Id is { } cid && ders.OgrenmeCiktilari.All(x => x.Id != cid)) return $"ÖÇ{i + 1}: öğrenme çıktısı bu derse ait değil.";
            foreach (var (pc, duzey) in c.Katkilar ?? [])
            {
                if (!siralar.Contains(pc)) return $"ÖÇ{i + 1}: PÇ{pc} bölümün program çıktıları arasında yok.";
                if (duzey is < 0 or > 5) return $"ÖÇ{i + 1} – PÇ{pc}: katkı düzeyi 0 ile 5 arasında olmalıdır.";
            }
        }
        var tekrar = k.OgrenmeCiktilari.GroupBy(c => c.Aciklama.Trim().ToLowerInvariant()).FirstOrDefault(g => g.Count() > 1);
        if (tekrar is not null) return $"\"{tekrar.First().Aciklama.Trim()}\" çıktısı birden fazla kez yazılmış.";
        if (k.OgrenmeCiktilari.Where(c => c.Id is not null).GroupBy(c => c.Id).Any(g => g.Count() > 1)) return "Aynı öğrenme çıktısı iki kez gönderilmiş.";
        return null;
    }

    private async Task<BolognaBilgisi> Bilgi(Ders ders)
    {
        var program = await db.ProgramCiktilari.AsNoTracking().Where(p => p.BolumId == ders.BolumId).OrderBy(p => p.SiraNo).ToListAsync();
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking().Where(c => c.DersId == ders.Id).Include(c => c.Katkilar)
            .OrderBy(c => c.SiraNo).ToListAsync();
        var kullanilan = await db.SoruOgrenmeCiktilari.Where(s => s.OgrenmeCiktisi.DersId == ders.Id)
            .Select(s => s.OgrenmeCiktisiId).Distinct().ToListAsync();
        var pcSira = program.ToDictionary(p => p.Id, p => p.SiraNo);
        var kilit = (await BolognaAktarimServisi.KilitlerAsync(db, [ders.Id])).GetValueOrDefault(ders.Id);
        return new BolognaBilgisi(ders.Id, ders.Kod, ders.Ad, ders.Bolum.Ad, ders.Akts, ders.TeorikSaat, ders.UygulamaSaat, ders.Secmeli,
            kilit is null && await db.EgitmenMiAsync(ders.Id, User.KullaniciId()),
            program.Select(p => new ProgramCiktisiBilgisi(p.Id, p.SiraNo, p.Aciklama)).ToList(),
            ciktilar.Select(c => new BolognaCiktisi(c.Id, c.Aciklama,
                c.Katkilar.Where(k => pcSira.ContainsKey(k.ProgramCiktisiId)).ToDictionary(k => pcSira[k.ProgramCiktisiId], k => k.Duzey),
                kullanilan.Contains(c.Id))).ToList(), ders.Yariyil, ders.Kredi, kilit);
    }
}

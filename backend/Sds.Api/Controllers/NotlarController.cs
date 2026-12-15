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

public record EklemeBilgisi(int Id, string Tur, decimal Puan, string? Aciklama);

public record NotSatirBilgisi(
    int SonucId, string OgrenciNo, string AdSoyad, bool SinavaGirdi, char? Kitapcik,
    int Dogru, int Yanlis, int Bos, decimal HamPuan, decimal? ManuelPuan, List<EklemeBilgisi> Eklemeler,
    decimal? DuzeltilmisPuan, string? HarfNotu, int DegisiklikSayisi = 0, string? HarfDurumu = null);

public record NotListesi(decimal MaksimumPuan, List<NotSatirBilgisi> Satirlar, OzetIstatistik Ozet);

public record ManuelPuanIstegi(decimal? Puan, string? Gerekce = null);
/// <summary>Soru no → puan (null: boş). Gerekçe zorunludur.</summary>
public record SoruPuanlariIstegi(Dictionary<int, decimal?> Puanlar, string? Gerekce);
/// <summary>Aciklama, bonusun gerekçesidir (zorunlu).</summary>
public record BonusIstegi(List<int> SonucIdleri, decimal Puan, string? Aciklama);
public record GerekceIstegi(string? Gerekce);

/// <summary>Not değişikliği geçmişinin bir satırı (sınav ve bileşen notları için ortak).</summary>
public record NotDegisiklikBilgisi(
    long Id, DateTime Tarih, string Kapsam, string OgrenciNo, string AdSoyad, string Tur,
    decimal? EskiPuan, decimal? YeniPuan, string Gerekce, string KullaniciAdi);
public record ProjeYuklemeSonucu(int Eklenen, List<string> BulunamayanNumaralar, List<string> Uyarilar);

/// <summary>4. adım: ham puanlar, elle düzeltme, proje notu yükleme ve bonus puan.</summary>
[ApiController]
[Route("api/sinavlar/{id:int}/notlar")]
[Authorize(Policy = Yetki.OgretimUyesi)]
public class NotlarController(SdsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NotListesi>> Listele(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        return await Liste(sinav);
    }

    /// <summary>
    /// Açık uçlu sınavda tüm soruların, karma sınavda klasik soruların puanını tek tek düzeltir (gerekçe zorunlu). Ham puan soru
    /// puanlarının toplamı olarak yeniden hesaplanır; soru bazında düzeltildiği için öğrenme çıktısı başarısına da yansır. Her değişen
    /// soru not geçmişine ayrı kayıt olarak yazılır. Çoktan seçmeli sorular optik cevaptan puanlanır; onlar için elle düzeltme kullanılır.
    /// </summary>
    [HttpPut("{sonucId:int}/sorular")]
    [Islem(IslemKategorisi.Not, "Soru puanları düzeltildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<NotListesi>> SoruPuanlari(int id, int sonucId, SoruPuanlariIstegi istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.Format == SinavFormati.CoktanSecmeli)
            return BadRequest(new { mesaj = "Çoktan seçmeli sınavda soru puanları optik cevaplardan hesaplanır; puanı elle düzeltin." });
        var sonuc = await db.SinavSonuclari.Include(s => s.Ogrenci).Include(s => s.SoruCevaplari)
            .FirstOrDefaultAsync(s => s.Id == sonucId && s.SinavId == id);
        if (sonuc is null) return NotFound(new { mesaj = "Öğrenci bulunamadı." });
        if (!sonuc.SinavaGirdi) return BadRequest(new { mesaj = "Sınava girmeyen öğrencinin soru puanı düzeltilemez; notunu not dosyasıyla girin." });
        var duzenlenebilir = await db.SinavSorulari.Where(q => q.SinavId == id && (sinav.Format == SinavFormati.AcikUclu || q.Klasik))
            .ToDictionaryAsync(q => q.SoruNo);
        if (istek.Puanlar is not { Count: > 0 }) return BadRequest(new { mesaj = "Düzeltilecek soru puanı gönderilmedi." });
        foreach (var (no, p) in istek.Puanlar)
        {
            if (!duzenlenebilir.TryGetValue(no, out var q))
                return BadRequest(new { mesaj = sinav.Format == SinavFormati.Karma ? $"S{no} klasik soru değil; test soruları optikten puanlanır." : $"Sınavda {no}. soru yok." });
            if (p is { } v && (v < 0 || v > q.Puan)) return BadRequest(new { mesaj = $"S{no} puanı 0 ile {q.Puan:0.##} arasında olmalıdır." });
        }
        if (NotGecmisi.GerekceHatasi(istek.Gerekce) is { } gerekceHatasi) return BadRequest(new { mesaj = gerekceHatasi });

        var once = SoruPuanDegisikligi.Al([sonuc], duzenlenebilir.Keys);
        foreach (var (no, p) in istek.Puanlar)
        {
            var q = duzenlenebilir[no];
            var c = sonuc.SoruCevaplari.FirstOrDefault(x => x.SoruNo == no);
            if (c is null) sonuc.SoruCevaplari.Add(c = new SoruCevabi { SoruNo = no });
            c.Puan = p ?? 0;
            c.DogruMu = p is null ? null : p == q.Puan;
        }
        sonuc.HamPuan = sonuc.SoruCevaplari.Sum(x => x.Puan);
        if (sinav.Format == SinavFormati.AcikUclu)
            (sonuc.DogruSayisi, sonuc.YanlisSayisi, sonuc.BosSayisi) = (sonuc.SoruCevaplari.Count(x => x.DogruMu == true),
                sonuc.SoruCevaplari.Count(x => x.DogruMu == false), sonuc.SoruCevaplari.Count(x => x.DogruMu is null));
        var farklar = SoruPuanDegisikligi.Farklar(once, [sonuc], duzenlenebilir.Keys);
        if (farklar.Count == 0) return BadRequest(new { mesaj = "Puanlarda değişiklik yok." });
        var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav, istek.Gerekce!);
        SoruPuanDegisikligi.GecmiseYaz(gecmis, farklar, NotDegisiklikTuru.SoruPuani);
        var satir = SoruPuanDegisikligi.Satirlar(farklar)[0];
        HttpContext.IslemAyrintisi($"{sonuc.Ogrenci.OgrenciNo} {sonuc.Ogrenci.AdSoyad}: {string.Join(", ", satir.Sorular)} — Gerekçe: {istek.Gerekce!.Trim()}");
        await db.SaveChangesAsync();
        return await Liste(sinav);
    }

    /// <summary>İtiraz, iptal vb. durumlarda puanın elle düzeltilmesi; null gönderilirse ham puana dönülür.</summary>
    [HttpPut("{sonucId:int}/manuel")]
    [Islem(IslemKategorisi.Not, "Puan elle düzeltildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<NotListesi>> Manuel(int id, int sonucId, ManuelPuanIstegi istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var sonuc = await db.SinavSonuclari.Include(s => s.Ogrenci).Include(s => s.Eklemeler)
            .FirstOrDefaultAsync(s => s.Id == sonucId && s.SinavId == id);
        if (sonuc is null) return NotFound(new { mesaj = "Öğrenci bulunamadı." });
        if (!sonuc.SinavaGirdi) return BadRequest(new { mesaj = "Sınava girmeyen öğrencinin puanı düzeltilemez." });
        if (istek.Puan is { } p && (p < 0 || p > sinav.MaksimumPuan))
            return BadRequest(new { mesaj = $"Puan 0 ile {sinav.MaksimumPuan:0.##} arasında olmalıdır." });
        if (NotGecmisi.GerekceHatasi(istek.Gerekce) is { } gerekceHatasi) return BadRequest(new { mesaj = gerekceHatasi });

        var ogrenci = sonuc.Ogrenci;
        string P(decimal? x) => x is { } v ? v.ToString("0.##") : "ham puan";
        HttpContext.IslemAyrintisi($"{ogrenci.OgrenciNo} {ogrenci.AdSoyad}: {P(sonuc.ManuelPuan ?? sonuc.HamPuan)} → {P(istek.Puan ?? sonuc.HamPuan)}" +
                                   (istek.Puan is null ? " (ham puana dönüldü)" : "") + $" — Gerekçe: {istek.Gerekce!.Trim()}");
        HttpContext.IslemDegisimi($"{ogrenci.OgrenciNo}: {P(sonuc.ManuelPuan ?? sonuc.HamPuan)}", $"{ogrenci.OgrenciNo}: {P(istek.Puan ?? sonuc.HamPuan)}");
        var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav, istek.Gerekce!);
        var eski = sonuc.DuzeltilmisPuan(sinav.MaksimumPuan);
        sonuc.ManuelPuan = istek.Puan;
        gecmis.Ekle(ogrenci, istek.Puan is null ? NotDegisiklikTuru.HamPuanaDonus : NotDegisiklikTuru.ElleDuzeltme, eski, sonuc.DuzeltilmisPuan(sinav.MaksimumPuan));
        await db.SaveChangesAsync();
        return await Liste(sinav);
    }

    [HttpPost("bonus")]
    [Islem(IslemKategorisi.Not, "Puan eklemesi yapıldı", IslemHedefi.Sinav)]
    public async Task<ActionResult<NotListesi>> Bonus(int id, BonusIstegi istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (istek.Puan == 0 || Math.Abs(istek.Puan) > sinav.MaksimumPuan)
            return BadRequest(new { mesaj = "Bonus puan sıfırdan farklı ve maksimum puandan küçük olmalıdır." });
        if (istek.SonucIdleri is null || istek.SonucIdleri.Count == 0)
            return BadRequest(new { mesaj = "Bonus eklenecek öğrencileri seçin." });
        if (NotGecmisi.GerekceHatasi(istek.Aciklama) is { } gerekceHatasi) return BadRequest(new { mesaj = gerekceHatasi });

        var sonuclar = await db.SinavSonuclari.Include(s => s.Ogrenci).Include(s => s.Eklemeler)
            .Where(s => s.SinavId == id && istek.SonucIdleri.Contains(s.Id)).ToListAsync();
        var girenler = sonuclar.Where(s => s.SinavaGirdi).ToList();
        if (girenler.Count == 0) return BadRequest(new { mesaj = "Seçilen öğrencilerin hiçbiri sınava girmemiş." });

        var gerekce = istek.Aciklama!.Trim();
        var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav, gerekce);
        foreach (var s in girenler)
        {
            var eski = s.DuzeltilmisPuan(sinav.MaksimumPuan);
            var ekleme = new PuanEklemesi { SinavSonucuId = s.Id, Tur = PuanEklemeTuru.Bonus, Puan = istek.Puan, Aciklama = gerekce };
            s.Eklemeler.Add(ekleme);
            gecmis.Ekle(s.Ogrenci, NotDegisiklikTuru.BonusEklendi, eski, s.DuzeltilmisPuan(sinav.MaksimumPuan));
        }
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{girenler.Count} öğrenciye {istek.Puan:+0.##;-0.##} puan — Gerekçe: {gerekce}");
        return await Liste(sinav);
    }

    [HttpDelete("eklemeler/{eklemeId:int}")]
    [Islem(IslemKategorisi.Not, "Puan eklemesi silindi", IslemHedefi.Sinav)]
    public async Task<ActionResult<NotListesi>> EklemeSil(int id, int eklemeId, [FromBody] GerekceIstegi? istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var ekleme = await db.PuanEklemeleri.FirstOrDefaultAsync(e => e.Id == eklemeId && e.SinavSonucu.SinavId == id);
        if (ekleme is null) return NotFound(new { mesaj = "Ekleme bulunamadı." });
        if (NotGecmisi.GerekceHatasi(istek?.Gerekce) is { } gerekceHatasi) return BadRequest(new { mesaj = gerekceHatasi });

        var sahibi = await db.SinavSonuclari.Include(s => s.Ogrenci).Include(s => s.Eklemeler).FirstAsync(s => s.Id == ekleme.SinavSonucuId);
        HttpContext.IslemAyrintisi($"{sahibi.Ogrenci.OgrenciNo} {sahibi.Ogrenci.AdSoyad}: {ekleme.Tur} {ekleme.Puan:+0.##;-0.##} puan" +
                                   (string.IsNullOrWhiteSpace(ekleme.Aciklama) ? "" : $" ({ekleme.Aciklama})") + $" — Gerekçe: {istek!.Gerekce!.Trim()}");
        var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav, istek.Gerekce!);
        var eski = sahibi.DuzeltilmisPuan(sinav.MaksimumPuan);
        sahibi.Eklemeler.Remove(ekleme);
        db.PuanEklemeleri.Remove(ekleme);
        gecmis.Ekle(sahibi.Ogrenci, NotDegisiklikTuru.EklemeSilindi, eski, sahibi.DuzeltilmisPuan(sinav.MaksimumPuan));
        await db.SaveChangesAsync();
        return await Liste(sinav);
    }

    /// <summary>
    /// Proje / ek sınav notları: OGRENCINO, ADSOYAD, SINAVNOTU sütunlu Excel. SINAVNOTU, öğrencinin notuna eklenir.
    /// Aynı dosya tekrar yüklenirse önceki proje eklemeleri silinip yenileri yazılır.
    /// </summary>
    [HttpPost("proje")]
    [RequestSizeLimit(DosyalarController.EnBuyukBoyut)]
    [Islem(IslemKategorisi.Not, "Proje / ek not dosyası yüklendi", IslemHedefi.Sinav)]
    public async Task<ActionResult<ProjeYuklemeSonucu>> Proje(int id, IFormFile dosya, [FromForm] string? gerekce)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (dosya is null || dosya.Length == 0 || !dosya.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { mesaj = "OGRENCINO, ADSOYAD ve SINAVNOTU sütunlarını içeren bir .xlsx dosyası yükleyin." });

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
        var sutun = tablo.Sutunlar.FirstOrDefault(s => Metin.Anahtar(s) is "sinavnotu" or "not" or "puan" or "projenotu") ?? tablo.Sutunlar[0];

        var sonuclar = await db.SinavSonuclari.Include(s => s.Ogrenci).Include(s => s.Eklemeler)
            .Where(s => s.SinavId == id).ToListAsync();
        var numaraIle = sonuclar.ToDictionary(s => s.Ogrenci.OgrenciNo);
        if (!string.IsNullOrWhiteSpace(gerekce) && NotGecmisi.GerekceHatasi(gerekce) is { } gerekceHatasi)
            return BadRequest(new { mesaj = gerekceHatasi });
        // Gerekçe yazılmadıysa dosyanın kendisi gerekçedir
        var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav,
            string.IsNullOrWhiteSpace(gerekce) ? $"Proje / ek not dosyası yüklendi ({Path.GetFileName(dosya.FileName)})" : gerekce);
        var eskiPuanlar = sonuclar.Where(s => s.SinavaGirdi).ToDictionary(s => s.Id, s => s.DuzeltilmisPuan(sinav.MaksimumPuan));

        foreach (var s in sonuclar)
        {
            var eskiler = s.Eklemeler.Where(e => e.Tur == PuanEklemeTuru.ProjeNotu).ToList();
            db.PuanEklemeleri.RemoveRange(eskiler);
            foreach (var e in eskiler) s.Eklemeler.Remove(e);
        }

        var eklenen = 0;
        var bulunamayan = new List<string>();
        var uyarilar = new List<string>(tablo.Uyarilar);
        foreach (var satir in tablo.Satirlar)
        {
            if (satir.Degerler[sutun] is not { } puan || puan == 0) continue;
            if (!numaraIle.TryGetValue(satir.OgrenciNo, out var sonuc)) { bulunamayan.Add(satir.OgrenciNo); continue; }
            if (!sonuc.SinavaGirdi) { uyarilar.Add($"{satir.OgrenciNo} sınava girmediği için proje notu eklenmedi."); continue; }
            sonuc.Eklemeler.Add(new PuanEklemesi { SinavSonucuId = sonuc.Id, Tur = PuanEklemeTuru.ProjeNotu, Puan = puan, Aciklama = dosya.FileName });
            eklenen++;
        }
        foreach (var s in sonuclar.Where(s => s.SinavaGirdi))
            gecmis.Ekle(s.Ogrenci, NotDegisiklikTuru.ProjeNotu, eskiPuanlar[s.Id], s.DuzeltilmisPuan(sinav.MaksimumPuan));
        await db.SaveChangesAsync();
        return new ProjeYuklemeSonucu(eklenen, bulunamayan, uyarilar);
    }

    /// <summary>Sınavdaki not değişikliklerinin geçmişi (yeniden eskiye); ogrenciNo verilirse yalnızca o öğrencinin.</summary>
    [HttpGet("degisiklikler")]
    public async Task<ActionResult<List<NotDegisiklikBilgisi>>> Degisiklikler(int id, string? ogrenciNo)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        return await GecmisListesi(db.NotDegisiklikleri.Where(d => d.SinavId == id && (ogrenciNo == null || d.OgrenciNo == ogrenciNo)));
    }

    internal static async Task<List<NotDegisiklikBilgisi>> GecmisListesi(IQueryable<NotDegisikligi> sorgu)
    {
        var kayitlar = await sorgu.AsNoTracking().OrderByDescending(d => d.Id).ToListAsync();
        return kayitlar.Select(d => new NotDegisiklikBilgisi(d.Id, d.Tarih, d.Kapsam, d.OgrenciNo, d.AdSoyad, d.Tur.ToString(),
            d.EskiPuan, d.YeniPuan, d.Gerekce, d.KullaniciAdi)).ToList();
    }

    [HttpPost("tamamla")]
    [Islem(IslemKategorisi.Not, "Not düzenleme tamamlandı", IslemHedefi.Sinav)]
    public async Task<IActionResult> Tamamla(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 3) return BadRequest(new { mesaj = "Önce veri eşleştirmeyi tamamlayın." });
        if (sinav.Format == SinavFormati.Karma && !sinav.KlasikNotlarYuklendi)
            return BadRequest(new { mesaj = "Karma sınavda önce klasik soruların notlarını yükleyin." });

        sinav.TamamlananAdim = Math.Max(sinav.TamamlananAdim, 4);
        sinav.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { tamamlananAdim = sinav.TamamlananAdim });
    }

    /// <summary>"Excel'e Aktar": not düzenleme tablosunun Excel çıktısı.</summary>
    [HttpGet("excel")]
    public async Task<IActionResult> Excel(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var ders = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == sinav.DersId);
        var liste = await Liste(sinav);
        var turAdi = ResmiFormUretici.Ascii(SinavAnahtari.DosyaAdi(SinavAnahtari.Ad(sinav)));

        using var wb = new ClosedXML.Excel.XLWorkbook();
        var ws = wb.AddWorksheet("SinavSonuclari");
        string[] basliklar = ["OGRENCINO", "ADSOYAD", "DURUM", "DOGRU", "YANLIS", "BOS", "HAMPUAN", "EKLEMELER", "SINAVNOTU", "HARFNOTU"];
        for (var c = 0; c < basliklar.Length; c++) ws.Cell(1, c + 1).Value = basliklar[c];
        ws.Row(1).Style.Font.SetBold();

        var r = 2;
        foreach (var x in liste.Satirlar)
        {
            ws.Cell(r, 1).Value = x.OgrenciNo;
            ws.Cell(r, 1).Style.NumberFormat.Format = "@";
            ws.Cell(r, 2).Value = x.AdSoyad;
            ws.Cell(r, 3).Value = x.SinavaGirdi ? "Girdi" : "Girmedi";
            if (x.SinavaGirdi)
            {
                ws.Cell(r, 4).Value = x.Dogru;
                ws.Cell(r, 5).Value = x.Yanlis;
                ws.Cell(r, 6).Value = x.Bos;
                ws.Cell(r, 7).Value = x.ManuelPuan ?? x.HamPuan;
                ws.Cell(r, 8).Value = x.Eklemeler.Sum(e => e.Puan);
                ws.Cell(r, 9).Value = x.DuzeltilmisPuan;
                ws.Cell(r, 10).Value = x.HarfNotu;
            }
            r++;
        }
        if (sinav.Format == SinavFormati.AcikUclu)
        {
            ws.Cell(1, 4).Value = "TAM PUANLI SORU";
            ws.Cell(1, 5).Value = "KISMI PUANLI SORU";
            ws.Cell(1, 6).Value = "BOS SORU";
        }
        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);

        // Yönerge: not değişikliklerinde eski/yeni değer, kullanıcı, tarih ve gerekçe
        var gecmis = await GecmisListesi(db.NotDegisiklikleri.Where(d => d.SinavId == sinav.Id));
        var wg = wb.AddWorksheet("NotDegisiklikleri");
        string[] gb = ["TARIH", "OGRENCINO", "ADSOYAD", "ISLEM", "ESKIPUAN", "YENIPUAN", "GEREKCE", "KULLANICI"];
        for (var c = 0; c < gb.Length; c++) wg.Cell(1, c + 1).Value = gb[c];
        wg.Row(1).Style.Font.SetBold();
        var tz = TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "Turkey Standard Time" : "Europe/Istanbul");
        for (var i = 0; i < gecmis.Count; i++)
        {
            var d = gecmis[i];
            wg.Cell(i + 2, 1).Value = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(d.Tarih, DateTimeKind.Utc), tz);
            wg.Cell(i + 2, 1).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
            wg.Cell(i + 2, 2).Value = d.OgrenciNo;
            wg.Cell(i + 2, 2).Style.NumberFormat.Format = "@";
            wg.Cell(i + 2, 3).Value = d.AdSoyad;
            wg.Cell(i + 2, 4).Value = TurAdi(Enum.Parse<NotDegisiklikTuru>(d.Tur));
            if (d.EskiPuan is { } e) wg.Cell(i + 2, 5).Value = e;
            if (d.YeniPuan is { } y) wg.Cell(i + 2, 6).Value = y;
            wg.Cell(i + 2, 7).Value = d.Gerekce;
            wg.Cell(i + 2, 8).Value = d.KullaniciAdi;
        }
        wg.Columns().AdjustToContents();
        wg.SheetView.FreezeRows(1);

        var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{ders.Kod}_{turAdi}_Sinav_Notlari.xlsx");
    }

    /// <summary>Not listesi (PDF, Word veya Excel). Kimlikli olduğu için yalnızca ders ekibi indirir ve indirme işlem kaydına yazılır.</summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor(int id, [FromServices] IslemGunlugu gunluk, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var ders = await RaporImzalari.DersiAsync(db, sinav.DersId);
        await gunluk.YazAsync(IslemKategorisi.Not, "Not listesi indirildi", $"{ders.Kod} {ders.Ad} / {SinavAnahtari.Ad(sinav)}", RaporBicimleri.Uzanti(b).ToUpperInvariant(), sinav.DersId, sinav.Id);
        if (b == RaporBicimi.Excel) return await Excel(id);
        var gecmis = await GecmisListesi(db.NotDegisiklikleri.Where(d => d.SinavId == id));
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporEkBelgeleri.NotListesi(ders, sinav, await Liste(sinav), gecmis) with { Imzalar = [RaporImzalari.Sorumlu(ders)] }, b);
        return File(icerik, mime, ad);
    }

    internal static string TurAdi(NotDegisiklikTuru t) => t switch
    {
        NotDegisiklikTuru.ElleDuzeltme => "Elle düzeltme",
        NotDegisiklikTuru.HamPuanaDonus => "Ham puana dönüş",
        NotDegisiklikTuru.BonusEklendi => "Bonus eklendi",
        NotDegisiklikTuru.EklemeSilindi => "Ekleme silindi",
        NotDegisiklikTuru.ProjeNotu => "Proje notu",
        NotDegisiklikTuru.SoruPuani => "Soru puanı düzeltildi",
        NotDegisiklikTuru.NotDosyasi => "Not dosyası yeniden yüklendi",
        NotDegisiklikTuru.CevapAnahtari => "Cevap anahtarı değişti",
        NotDegisiklikTuru.Eslestirme => "Eşleştirme değişti",
        _ => "Bileşen notu",
    };

    private async Task<NotListesi> Liste(Sinav sinav)
    {
        var degisiklikSayilari = await db.NotDegisiklikleri.Where(d => d.SinavId == sinav.Id)
            .GroupBy(d => d.OgrenciId).Select(g => new { g.Key, Sayi = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Sayi);
        var harfler = (await KuralServisi.SinavIcinAsync(db, sinav)).Harfler;
        var sonuclar = await db.SinavSonuclari.AsNoTracking()
            .Include(s => s.Ogrenci).Include(s => s.Eklemeler)
            .Where(s => s.SinavId == sinav.Id)
            .OrderBy(s => s.Ogrenci.OgrenciNo)
            .ToListAsync();

        var satirlar = sonuclar.Select(s =>
        {
            decimal? duzeltilmis = s.SinavaGirdi ? s.DuzeltilmisPuan(sinav.MaksimumPuan) : null;
            // Harf notu 100 üzerinden hesaplanır
            var harf = duzeltilmis is { } d ? HarfNotu.Bul(d * 100 / sinav.MaksimumPuan, harfler) : null;
            return new NotSatirBilgisi(s.Id, s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad, s.SinavaGirdi, s.Kitapcik,
                s.DogruSayisi, s.YanlisSayisi, s.BosSayisi, s.HamPuan, s.ManuelPuan,
                s.Eklemeler.OrderBy(e => e.Tarih).Select(e => new EklemeBilgisi(e.Id, e.Tur.ToString(), e.Puan, e.Aciklama)).ToList(),
                duzeltilmis, harf?.Harf, degisiklikSayilari.GetValueOrDefault(s.OgrenciId), harf?.Durum);
        }).ToList();

        var ozet = Istatistik.Hesapla(satirlar.Count, satirlar.Where(x => x.DuzeltilmisPuan.HasValue).Select(x => x.DuzeltilmisPuan!.Value).ToList());
        return new NotListesi(sinav.MaksimumPuan, satirlar, ozet);
    }
}

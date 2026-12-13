using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record IslemKaydiSatiri(
    long Id, DateTime Tarih, string KullaniciAdi, int? KullaniciId, string Kategori, string Islem, string? Hedef,
    int? DersId, int? SinavId, string? Ayrinti, bool Basarili, string? IpAdresi, string? Onceki = null, string? Yeni = null);

/// <param name="Kapsam">Kullanıcının hangi kayıtları gördüğünün açıklaması (İşlem Geçmişi ekranı için)</param>
public record IslemKaydiSayfasi(int Toplam, int Sayfa, int SayfaBoyutu, List<IslemKaydiSatiri> Kayitlar, string? Kapsam = null);

/// <summary>İşlem kaydı listesinin filtreleri (yönetim ve İşlem Geçmişi ekranları ortak)</summary>
public record IslemFiltresi(
    string? Kategori, string? Arama, DateOnly? Baslangic, DateOnly? Bitis, bool? Basarisiz, int? DersId, bool? SadeceDegisiklik);

/// <summary>
/// Kayıtları okuyan kişi. Bölüm başkanı ve dekanlık öğrenci kimliği görmez: dersi yürütmeyen okuyucuya, başkasının ders kayıtlarındaki
/// öğrenci numarası maskeli, adı gizli gösterilir. Aramada da bu kayıtların ayrıntısı taranmaz (arama kimliği ele vermesin).
/// </summary>
public sealed record KayitOkuyucu(int Id, IReadOnlyCollection<int> Dersleri, bool TumIpler)
{
    public static async Task<KayitOkuyucu> AlAsync(SdsDbContext db, int id, bool tumIpler) => new(id,
        await db.DersEgitmenleri.IgnoreQueryFilters().Where(e => e.KullaniciId == id).Select(e => e.DersId).Distinct().ToListAsync(), tumIpler);

    public bool IpGorur(IslemKaydi k) => TumIpler || k.KullaniciId == Id;
    public bool KimlikGorur(IslemKaydi k) => k.DersId is not { } d || k.KullaniciId == Id || Dersleri.Contains(d);

    // "213301042 AYŞE DEMİR: 44 → 48" veya "213301042: 44"; 7 haneli ders kodlarına dokunmaz
    private static readonly Regex Ogrenci = new(@"\b(\d{8,12})\b(?: \p{L}[\p{L}'’.\- ]*(?=:|\s\(|$))?", RegexOptions.Compiled);

    public static string? Gizle(string? metin) =>
        string.IsNullOrEmpty(metin) ? metin : Ogrenci.Replace(metin, m => KimlikGizleyici.MaskeliNo(m.Groups[1].Value));
}

/// <summary>
/// İşlem kayıtları (audit log): yalnızca okunur. Kayıt ekleme işlemlerin kendisinde yapılır; güncelleme veya silme
/// uç noktası yoktur ve veritabanı da reddeder. Bilgi işlem hesap ve sistem kayıtlarını, dekanlık fakültesinin derslerine veya hesaplarına ait
/// kayıtları görür.
/// </summary>
[ApiController]
[Route("api/yonetim/islem-kayitlari")]
[Authorize(Policy = Yetki.KayitOkuma)]
public class IslemKayitlariController(SdsDbContext db) : ControllerBase
{
    public const int SayfaBoyutu = 50;

    [HttpGet]
    public async Task<IslemKaydiSayfasi> Listele([FromQuery] IslemFiltresi filtre, [FromQuery] int sayfa = 1)
    {
        var okuyucu = await OkuyucuAsync();
        return await SayfalaAsync(Filtrele(await KapsamAsync(), filtre, okuyucu), sayfa, okuyucu);
    }

    private Task<KayitOkuyucu> OkuyucuAsync() => KayitOkuyucu.AlAsync(db, User.KullaniciId(), tumIpler: true);

    /// <summary>Sorgunun istenen sayfası; okuyucunun göremeyeceği IP adresi ve öğrenci kimliği gizlenir.</summary>
    public static async Task<IslemKaydiSayfasi> SayfalaAsync(IQueryable<IslemKaydi> sorgu, int sayfa, KayitOkuyucu okuyucu, string? kapsam = null)
    {
        var toplam = await sorgu.CountAsync();
        sayfa = Math.Max(1, sayfa);
        var kayitlar = await sorgu.OrderByDescending(k => k.Tarih).ThenByDescending(k => k.Id)
            .Skip((sayfa - 1) * SayfaBoyutu).Take(SayfaBoyutu).ToListAsync();
        return new IslemKaydiSayfasi(toplam, sayfa, SayfaBoyutu, kayitlar.Select(k => Satir(k, okuyucu)).ToList(), kapsam);
    }

    /// <summary>Filtreye uyan kayıtların Excel çıktısı (en fazla 10.000 satır).</summary>
    [HttpGet("excel")]
    public async Task<IActionResult> Excel([FromQuery] IslemFiltresi filtre)
    {
        var okuyucu = await OkuyucuAsync();
        return await ExcelAsync(this, Filtrele(await KapsamAsync(), filtre, okuyucu), okuyucu);
    }

    /// <summary>Filtreye uyan kayıtların Excel dosyası; okuyucunun göremeyeceği IP adresi ve öğrenci kimliği yazılmaz.</summary>
    public static async Task<IActionResult> ExcelAsync(ControllerBase c, IQueryable<IslemKaydi> sorgu, KayitOkuyucu okuyucu)
    {
        var kayitlar = await sorgu.OrderByDescending(k => k.Tarih).ThenByDescending(k => k.Id).Take(10_000).ToListAsync();

        using var kitap = new XLWorkbook();
        var sayfa = kitap.Worksheets.Add("İşlem Kayıtları");
        string[] basliklar = ["Tarih", "Kullanıcı", "Kategori", "İşlem", "Hedef", "Ayrıntı", "Önceki değer", "Yeni değer", "Sonuç", "IP adresi"];
        for (var i = 0; i < basliklar.Length; i++) sayfa.Cell(1, i + 1).Value = basliklar[i];
        sayfa.Row(1).Style.Font.Bold = true;
        var tr = TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "Turkey Standard Time" : "Europe/Istanbul");
        for (var r = 0; r < kayitlar.Count; r++)
        {
            var k = Satir(BelgeIcin(kayitlar[r]), okuyucu);
            sayfa.Cell(r + 2, 1).Value = TimeZoneInfo.ConvertTimeFromUtc(k.Tarih, tr);
            sayfa.Cell(r + 2, 1).Style.DateFormat.Format = "dd.MM.yyyy HH:mm:ss";
            sayfa.Cell(r + 2, 2).Value = k.KullaniciAdi;
            sayfa.Cell(r + 2, 3).Value = KategoriAdi(kayitlar[r].Kategori);
            sayfa.Cell(r + 2, 4).Value = k.Islem;
            sayfa.Cell(r + 2, 5).Value = k.Hedef ?? "";
            sayfa.Cell(r + 2, 6).Value = k.Ayrinti ?? "";
            sayfa.Cell(r + 2, 7).Value = k.Onceki ?? "";
            sayfa.Cell(r + 2, 8).Value = k.Yeni ?? "";
            sayfa.Cell(r + 2, 9).Value = k.Basarili ? "Başarılı" : "Başarısız";
            sayfa.Cell(r + 2, 10).Value = k.IpAdresi ?? "";
        }
        sayfa.Columns().AdjustToContents(1, Math.Min(kayitlar.Count + 1, 200));
        foreach (var sutun in new[] { 6, 7, 8 }) sayfa.Column(sutun).Width = Math.Min(sayfa.Column(sutun).Width, 60);

        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return c.File(akis.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Islem_Kayitlari_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }

    /// <summary>Filtreye uyan kayıtların belgesi (PDF, Word veya Excel).</summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor([FromQuery] IslemFiltresi filtre, [FromQuery] string? bicim = null)
    {
        var okuyucu = await OkuyucuAsync();
        return await RaporAsync(this, db, Filtrele(await KapsamAsync(), filtre, okuyucu), okuyucu, bicim);
    }

    /// <summary>PDF ve Word'de en yeni <see cref="RaporEkBelgeleri.EnFazlaIslemKaydi"/> kayıt, Excel'de tamamı (en fazla 10.000) yazılır.</summary>
    public static async Task<IActionResult> RaporAsync(ControllerBase c, SdsDbContext db, IQueryable<IslemKaydi> sorgu, KayitOkuyucu okuyucu, string? bicim)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return c.BadRequest(new { mesaj = RaporBicimleri.Hata });
        if (b == RaporBicimi.Excel) return await ExcelAsync(c, sorgu, okuyucu);
        var toplam = await sorgu.CountAsync();
        var kayitlar = await sorgu.OrderByDescending(k => k.Tarih).ThenByDescending(k => k.Id).Take(RaporEkBelgeleri.EnFazlaIslemKaydi).ToListAsync();
        var kim = await db.Kullanicilar.AsNoTracking().Include(k => k.Fakulte).Include(k => k.Bolum).ThenInclude(x => x!.Fakulte).FirstAsync(k => k.Id == c.User.KullaniciId());
        var rapor = RaporEkBelgeleri.IslemKayitlari(kayitlar.Select(k => Satir(BelgeIcin(k), okuyucu)).ToList(), toplam, kim.TamAd, (kim.Fakulte ?? kim.Bolum?.Fakulte)?.Ad ?? "");
        var (icerik, mime, ad) = RaporCizici.Ciz(rapor, b);
        return c.File(icerik, mime, ad);
    }

    private async Task<IQueryable<IslemKaydi>> KapsamAsync()
    {
        var q = db.IslemKayitlari.AsNoTracking().AsQueryable();
        // Bilgi işlem hesap ve sistem kayıtlarını görür; ders, sınav ve not kayıtları fakültenin iç işleyişidir
        if (User.IsInRole(nameof(KullaniciRolu.Admin)))
            return q.Where(k => k.DersId == null && k.Kategori != IslemKategorisi.Ders && k.Kategori != IslemKategorisi.Sinav && k.Kategori != IslemKategorisi.Not);
        var kapsam = await YonetimKapsami.AlAsync(db, User);
        var dersler = kapsam.Dersler(db);
        var kullanicilar = kapsam.Kullanicilar(db);
        return q.Where(k => (k.DersId != null && dersler.Contains(k.DersId.Value)) || (k.KullaniciId != null && kullanicilar.Contains(k.KullaniciId.Value)));
    }

    public static IQueryable<IslemKaydi> Filtrele(IQueryable<IslemKaydi> q, IslemFiltresi f, KayitOkuyucu okuyucu)
    {
        var (kategori, arama, baslangic, bitis, basarisiz, dersId, sadeceDegisiklik) = f;
        if (Enum.TryParse<IslemKategorisi>(kategori, true, out var kat)) q = q.Where(k => k.Kategori == kat);
        if (basarisiz == true) q = q.Where(k => !k.Basarili);
        if (dersId is { } d) q = q.Where(k => k.DersId == d);
        if (sadeceDegisiklik == true) q = q.Where(k => k.Onceki != null || k.Yeni != null);
        // Tarihler Türkiye saatine göre gün olarak verilir (UTC+3)
        if (baslangic is { } b) { var t = b.ToDateTime(TimeOnly.MinValue).AddHours(-3); q = q.Where(k => k.Tarih >= t); }
        if (bitis is { } e) { var t = e.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3); q = q.Where(k => k.Tarih < t); }
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var a = arama.Trim().ToLower();
            var (ben, dersleri) = (okuyucu.Id, okuyucu.Dersleri);
            q = q.Where(k => k.KullaniciAdi.ToLower().Contains(a) || k.Islem.ToLower().Contains(a) || (k.Hedef != null && k.Hedef.ToLower().Contains(a))
                             || ((k.DersId == null || k.KullaniciId == ben || dersleri.Contains(k.DersId.Value)
                                  || (k.Kategori != IslemKategorisi.Not && k.Kategori != IslemKategorisi.Sinav))
                                 && ((k.Ayrinti != null && k.Ayrinti.ToLower().Contains(a)) || (k.Onceki != null && k.Onceki.ToLower().Contains(a))
                                     || (k.Yeni != null && k.Yeni.ToLower().Contains(a)))));
        }
        return q;
    }

    public static string KategoriAdi(IslemKategorisi k) => k switch
    {
        IslemKategorisi.Oturum => "Oturum",
        IslemKategorisi.Kullanici => "Kullanıcı",
        IslemKategorisi.Kurum => "Kurum",
        IslemKategorisi.Ayar => "Ayar",
        IslemKategorisi.Ders => "Ders",
        IslemKategorisi.Sinav => "Sınav",
        IslemKategorisi.Sistem => "Sistem",
        _ => "Not",
    };

    /// <summary>
    /// İndirilen belgelerde yapay zekâ, model ve çağrı bilgisi yer almaz; ayrıntısı ekrandaki kayıtta izlenir. Bilgi işlemin teknik
    /// ayar kayıtları (hangi ayarın değiştiği) olduğu gibi kalır. Kayıt izlenmeden okunduğu için veritabanı değişmez.
    /// </summary>
    private static IslemKaydi BelgeIcin(IslemKaydi k) => k.Kategori == IslemKategorisi.Ayar ? k : new IslemKaydi
    {
        Id = k.Id, Tarih = k.Tarih, KullaniciId = k.KullaniciId, KullaniciAdi = k.KullaniciAdi, Kategori = k.Kategori,
        Islem = BelgeMetni(k.Islem)!, Hedef = k.Hedef, DersId = k.DersId, SinavId = k.SinavId, Ayrinti = BelgeMetni(k.Ayrinti),
        Basarili = k.Basarili, IpAdresi = k.IpAdresi, Onceki = BelgeMetni(k.Onceki), Yeni = BelgeMetni(k.Yeni),
    };

    public static string? BelgeMetni(string? metin)
    {
        if (string.IsNullOrEmpty(metin)) return metin;
        metin = Regex.Replace(metin, @"\s*\([^()]*çağrı #\d+[^()]*\)", "");
        metin = Regex.Replace(metin, @"[;,]?\s*(model\s+)?[^\s,;()]+, çağrı #\d+", "");
        return metin.Replace("yapay zekâ ile", "otomatik olarak").Replace("yapay zekâ önerisinden", "otomatik öneriden").Replace("yapay zekâ taslağından", "otomatik taslaktan")
            .Replace("yapay zekâ", "otomatik").Replace("Yapay zekâ", "Otomatik");
    }

    private static IslemKaydiSatiri Satir(IslemKaydi k, KayitOkuyucu okuyucu)
    {
        string? M(string? metin) => okuyucu.KimlikGorur(k) ? metin : KayitOkuyucu.Gizle(metin);
        return new(k.Id, DateTime.SpecifyKind(k.Tarih, DateTimeKind.Utc), k.KullaniciAdi, k.KullaniciId, k.Kategori.ToString(), k.Islem, M(k.Hedef),
            k.DersId, k.SinavId, M(k.Ayrinti), k.Basarili, okuyucu.IpGorur(k) ? k.IpAdresi : null, M(k.Onceki), M(k.Yeni));
    }
}

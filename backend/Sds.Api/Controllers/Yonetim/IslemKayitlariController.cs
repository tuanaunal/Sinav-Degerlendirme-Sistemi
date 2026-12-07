using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record IslemKaydiSatiri(
    long Id, DateTime Tarih, string KullaniciAdi, int? KullaniciId, string Kategori, string Islem, string? Hedef,
    int? DersId, int? SinavId, string? Ayrinti, bool Basarili, string? IpAdresi);

public record IslemKaydiSayfasi(int Toplam, int Sayfa, int SayfaBoyutu, List<IslemKaydiSatiri> Kayitlar);

/// <summary>
/// İşlem kayıtları (audit log): yalnızca okunur. Kayıt ekleme işlemlerin kendisinde yapılır; güncelleme veya silme
/// uç noktası yoktur ve veritabanı da reddeder. Yönetici tüm kayıtları, dekanlık fakültesinin derslerine veya hesaplarına ait
/// kayıtları görür.
/// </summary>
[ApiController]
[Route("api/yonetim/islem-kayitlari")]
[Authorize(Policy = Yetki.DekanlikYonetimi)]
public class IslemKayitlariController(SdsDbContext db) : ControllerBase
{
    public const int SayfaBoyutu = 50;

    [HttpGet]
    public async Task<IslemKaydiSayfasi> Listele(
        [FromQuery] string? kategori, [FromQuery] string? arama, [FromQuery] DateOnly? baslangic, [FromQuery] DateOnly? bitis,
        [FromQuery] bool? basarisiz, [FromQuery] int? dersId, [FromQuery] int sayfa = 1)
    {
        var sorgu = await FiltreleAsync(kategori, arama, baslangic, bitis, basarisiz, dersId);
        var toplam = await sorgu.CountAsync();
        sayfa = Math.Max(1, sayfa);
        var kayitlar = await sorgu.OrderByDescending(k => k.Tarih).ThenByDescending(k => k.Id)
            .Skip((sayfa - 1) * SayfaBoyutu).Take(SayfaBoyutu).ToListAsync();
        return new IslemKaydiSayfasi(toplam, sayfa, SayfaBoyutu, kayitlar.Select(Satir).ToList());
    }

    /// <summary>Filtreye uyan kayıtların Excel çıktısı (en fazla 10.000 satır).</summary>
    [HttpGet("excel")]
    public async Task<IActionResult> Excel(
        [FromQuery] string? kategori, [FromQuery] string? arama, [FromQuery] DateOnly? baslangic, [FromQuery] DateOnly? bitis,
        [FromQuery] bool? basarisiz, [FromQuery] int? dersId)
    {
        var kayitlar = await (await FiltreleAsync(kategori, arama, baslangic, bitis, basarisiz, dersId))
            .OrderByDescending(k => k.Tarih).ThenByDescending(k => k.Id).Take(10_000).ToListAsync();

        using var kitap = new XLWorkbook();
        var sayfa = kitap.Worksheets.Add("İşlem Kayıtları");
        string[] basliklar = ["Tarih", "Kullanıcı", "Kategori", "İşlem", "Hedef", "Ayrıntı", "Sonuç", "IP adresi"];
        for (var i = 0; i < basliklar.Length; i++) sayfa.Cell(1, i + 1).Value = basliklar[i];
        sayfa.Row(1).Style.Font.Bold = true;
        var tr = TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "Turkey Standard Time" : "Europe/Istanbul");
        for (var r = 0; r < kayitlar.Count; r++)
        {
            var k = kayitlar[r];
            sayfa.Cell(r + 2, 1).Value = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(k.Tarih, DateTimeKind.Utc), tr);
            sayfa.Cell(r + 2, 1).Style.DateFormat.Format = "dd.MM.yyyy HH:mm:ss";
            sayfa.Cell(r + 2, 2).Value = k.KullaniciAdi;
            sayfa.Cell(r + 2, 3).Value = KategoriAdi(k.Kategori);
            sayfa.Cell(r + 2, 4).Value = k.Islem;
            sayfa.Cell(r + 2, 5).Value = k.Hedef ?? "";
            sayfa.Cell(r + 2, 6).Value = k.Ayrinti ?? "";
            sayfa.Cell(r + 2, 7).Value = k.Basarili ? "Başarılı" : "Başarısız";
            sayfa.Cell(r + 2, 8).Value = k.IpAdresi ?? "";
        }
        sayfa.Columns().AdjustToContents(1, Math.Min(kayitlar.Count + 1, 200));
        sayfa.Column(6).Width = Math.Min(sayfa.Column(6).Width, 80);

        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return File(akis.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Islem_Kayitlari_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }

    private async Task<IQueryable<IslemKaydi>> FiltreleAsync(string? kategori, string? arama, DateOnly? baslangic, DateOnly? bitis, bool? basarisiz, int? dersId)
    {
        var q = db.IslemKayitlari.AsNoTracking().AsQueryable();
        var kapsam = (await YonetimKapsami.AlAsync(db, User))!;
        if (!kapsam.Tum)
        {
            var dersler = kapsam.Dersler(db);
            var kullanicilar = kapsam.Kullanicilar(db);
            q = q.Where(k => (k.DersId != null && dersler.Contains(k.DersId.Value)) || (k.KullaniciId != null && kullanicilar.Contains(k.KullaniciId.Value)));
        }
        if (Enum.TryParse<IslemKategorisi>(kategori, true, out var kat)) q = q.Where(k => k.Kategori == kat);
        if (basarisiz == true) q = q.Where(k => !k.Basarili);
        if (dersId is { } d) q = q.Where(k => k.DersId == d);
        // Tarihler Türkiye saatine göre gün olarak verilir (UTC+3)
        if (baslangic is { } b) { var t = b.ToDateTime(TimeOnly.MinValue).AddHours(-3); q = q.Where(k => k.Tarih >= t); }
        if (bitis is { } e) { var t = e.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3); q = q.Where(k => k.Tarih < t); }
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var a = arama.Trim().ToLower();
            q = q.Where(k => k.KullaniciAdi.ToLower().Contains(a) || k.Islem.ToLower().Contains(a)
                             || (k.Hedef != null && k.Hedef.ToLower().Contains(a)) || (k.Ayrinti != null && k.Ayrinti.ToLower().Contains(a)));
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

    private static IslemKaydiSatiri Satir(IslemKaydi k) => new(
        k.Id, DateTime.SpecifyKind(k.Tarih, DateTimeKind.Utc), k.KullaniciAdi, k.KullaniciId, k.Kategori.ToString(), k.Islem, k.Hedef,
        k.DersId, k.SinavId, k.Ayrinti, k.Basarili, k.IpAdresi);
}

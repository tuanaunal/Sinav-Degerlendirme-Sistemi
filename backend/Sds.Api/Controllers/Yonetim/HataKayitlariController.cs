using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record HataKaydiSatiri(long Id, string Kod, DateTime Tarih, string Yontem, string Yol, int DurumKodu, int? KullaniciId,
    string KullaniciAdi, string HataTuru, string Mesaj, string? IzKimligi);
public record HataKaydiAyrintisi(HataKaydiSatiri Kayit, string? Ayrinti);
public record HataKaydiSayfasi(int Toplam, int Sayfa, int SayfaBoyutu, List<HataKaydiSatiri> Kayitlar);

/// <summary>
/// Hata kayıtları: beklenmeyen hatalar (<see cref="Altyapi.HataYakalayici"/>). Yalnızca okunur. Yönetici tüm kayıtları, dekanlık
/// fakültesindeki hesapların karşılaştığı hataları görür.
/// </summary>
[ApiController]
[Route("api/yonetim/hata-kayitlari")]
[Authorize(Policy = Yetki.DekanlikYonetimi)]
public class HataKayitlariController(SdsDbContext db) : ControllerBase
{
    public const int SayfaBoyutu = 50;

    /// <summary>Arama: hata kodu (H123), mesaj, yol, hata türü veya kullanıcı adı.</summary>
    [HttpGet]
    public async Task<HataKaydiSayfasi> Listele([FromQuery] string? arama, [FromQuery] DateOnly? baslangic, [FromQuery] DateOnly? bitis,
        [FromQuery] int sayfa = 1)
    {
        var q = await KapsamAsync();
        if (baslangic is { } b) { var t = b.ToDateTime(TimeOnly.MinValue).AddHours(-3); q = q.Where(k => k.Tarih >= t); }
        if (bitis is { } e) { var t = e.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3); q = q.Where(k => k.Tarih < t); }
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var a = arama.Trim().ToLower();
            if (a.Length > 1 && a[0] == 'h' && long.TryParse(a[1..], out var kodId)) q = q.Where(k => k.Id == kodId);
            else q = q.Where(k => k.Mesaj.ToLower().Contains(a) || k.Yol.ToLower().Contains(a) || k.HataTuru.ToLower().Contains(a)
                                  || k.KullaniciAdi.ToLower().Contains(a));
        }
        var toplam = await q.CountAsync();
        sayfa = Math.Max(1, sayfa);
        var kayitlar = await q.OrderByDescending(k => k.Id).Skip((sayfa - 1) * SayfaBoyutu).Take(SayfaBoyutu).ToListAsync();
        return new HataKaydiSayfasi(toplam, sayfa, SayfaBoyutu, kayitlar.Select(Satir).ToList());
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<HataKaydiAyrintisi>> Ayrinti(long id)
    {
        var k = await (await KapsamAsync()).FirstOrDefaultAsync(x => x.Id == id);
        if (k is null) return NotFound(new { mesaj = "Hata kaydı bulunamadı." });
        return new HataKaydiAyrintisi(Satir(k), k.Ayrinti);
    }

    private async Task<IQueryable<HataKaydi>> KapsamAsync()
    {
        var q = db.HataKayitlari.AsNoTracking().AsQueryable();
        var kapsam = (await YonetimKapsami.AlAsync(db, User))!;
        if (kapsam.Tum) return q;
        var kullanicilar = kapsam.Kullanicilar(db);
        return q.Where(k => k.KullaniciId != null && kullanicilar.Contains(k.KullaniciId.Value));
    }

    private static HataKaydiSatiri Satir(HataKaydi k) => new(k.Id, $"H{k.Id}", DateTime.SpecifyKind(k.Tarih, DateTimeKind.Utc), k.Yontem,
        k.Yol, k.DurumKodu, k.KullaniciId, k.KullaniciAdi, k.HataTuru, k.Mesaj, k.IzKimligi);
}

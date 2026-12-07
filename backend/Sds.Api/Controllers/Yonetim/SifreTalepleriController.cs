using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record SifreTalebiSatiri(
    int Id, string AdSoyad, string Eposta, DateTime TalepTarihi, string Durum, DateTime? IslemTarihi, string? IsleyenKullanici);

/// <summary>Şifresini unutan öğretim üyelerinin taleplerini onaylama / reddetme.</summary>
/// <summary>Onaylanan talep: yöneticiye bir kez gösterilecek geçici şifre.</summary>
public record SifreSifirlandi(string Mesaj, string AdSoyad, string Eposta, string GeciciSifre);

[ApiController]
[Route("api/yonetim/sifre-talepleri")]
[Authorize(Policy = Yetki.HesapYonetimi)]
public class SifreTalepleriController(SdsDbContext db) : ControllerBase
{
    /// <summary>Yönetici tüm talepleri, bölüm başkanı kendi bölümünün öğretim elemanlarının taleplerini görür.</summary>
    private async Task<IQueryable<SifreSifirlamaTalebi>> Talepler()
    {
        var kapsam = (await HesapKapsami.AlAsync(db, User))!;
        var kullanicilar = kapsam.Filtrele(db.Kullanicilar).Select(k => k.Id);
        return kapsam.Tum ? db.SifreSifirlamaTalepleri : db.SifreSifirlamaTalepleri.Where(t => kullanicilar.Contains(t.KullaniciId));
    }

    [HttpGet]
    public async Task<ActionResult<List<SifreTalebiSatiri>>> Listele([FromQuery] TalepDurumu durum = TalepDurumu.Bekliyor)
    {
        var talepler = await (await Talepler())
            .Where(t => t.Durum == durum)
            .Include(t => t.Kullanici)
            .Include(t => t.IsleyenKullanici)
            .OrderByDescending(t => t.TalepTarihi)
            .ToListAsync();

        return talepler.Select(t => new SifreTalebiSatiri(
            t.Id, t.Kullanici.TamAd, t.Kullanici.Eposta, t.TalepTarihi, t.Durum.ToString(), t.IslemTarihi,
            t.IsleyenKullanici?.TamAd)).ToList();
    }

    /// <summary>Bekleyen talep sayısı (menüde rozet olarak gösterilir).</summary>
    [HttpGet("bekleyen-sayisi")]
    public async Task<int> BekleyenSayisi() =>
        await (await Talepler()).CountAsync(t => t.Durum == TalepDurumu.Bekliyor);

    /// <summary>
    /// Onaylanınca rastgele geçici şifre üretilir ve yalnızca bu yanıtta döner; yönetici şifreyi kullanıcıya iletir.
    /// Kullanıcı ilk girişte yeni şifre belirlemek zorunda kalır.
    /// </summary>
    [HttpPost("{id:int}/onayla")]
    [Islem(IslemKategorisi.Kullanici, "Şifre sıfırlama talebi onaylandı")]
    public async Task<IActionResult> Onayla(int id)
    {
        var talep = await (await Talepler()).Include(t => t.Kullanici).FirstOrDefaultAsync(t => t.Id == id);
        if (talep is null) return NotFound(new { mesaj = "Talep bulunamadı." });
        if (talep.Durum != TalepDurumu.Bekliyor) return BadRequest(new { mesaj = "Bu talep daha önce işlenmiş." });

        var k = talep.Kullanici;
        var geciciSifre = GeciciSifre.Uret();
        k.SifreHash = BCrypt.Net.BCrypt.HashPassword(geciciSifre);
        k.SifreDegistirmeli = true;
        Isle(talep, TalepDurumu.Onaylandi);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(k.TamAd);
        HttpContext.IslemAyrintisi("Geçici şifre üretildi (şifre kayda yazılmaz).");

        return Ok(new SifreSifirlandi($"{k.TamAd} kullanıcısının şifresi sıfırlandı.", k.TamAd, k.Eposta, geciciSifre));
    }

    [HttpPost("{id:int}/reddet")]
    [Islem(IslemKategorisi.Kullanici, "Şifre sıfırlama talebi reddedildi")]
    public async Task<IActionResult> Reddet(int id)
    {
        var talep = await (await Talepler()).Include(t => t.Kullanici).FirstOrDefaultAsync(t => t.Id == id);
        if (talep is null) return NotFound(new { mesaj = "Talep bulunamadı." });
        if (talep.Durum != TalepDurumu.Bekliyor) return BadRequest(new { mesaj = "Bu talep daha önce işlenmiş." });

        HttpContext.IslemHedefAdi(talep.Kullanici.TamAd);
        Isle(talep, TalepDurumu.Reddedildi);
        await db.SaveChangesAsync();
        return Ok(new { mesaj = "Talep reddedildi." });
    }

    private void Isle(SifreSifirlamaTalebi talep, TalepDurumu durum)
    {
        talep.Durum = durum;
        talep.IslemTarihi = DateTime.UtcNow;
        talep.IsleyenKullaniciId = User.KullaniciId();
    }
}

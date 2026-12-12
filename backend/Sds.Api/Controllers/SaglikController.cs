using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;

namespace Sds.Api.Controllers;

/// <summary>Sistemin ve veritabanının ayakta olduğunu kontrol etmek için basit uç nokta.</summary>
[ApiController]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
[Route("api/saglik")]
public class SaglikController(SdsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        object veritabani;
        try
        {
            veritabani = new
            {
                bagli = await db.Database.CanConnectAsync(),
                kullaniciSayisi = await db.Kullanicilar.CountAsync(),
                dersSayisi = await db.Dersler.CountAsync(),
                harfNotuSayisi = (await KuralServisi.GuncelAsync(db)).Harfler.Count,
                kuralSurumuSayisi = await db.KuralSurumleri.CountAsync(),
                uygulananMigrationlar = (await db.Database.GetAppliedMigrationsAsync()).Count(),
            };
        }
        catch (Exception)
        {
            veritabani = new { bagli = false };
        }

        return Ok(new
        {
            durum = "calisiyor",
            sistem = "Sınav Değerlendirme Sistemi",
            kurum = "Selçuk Üniversitesi",
            zaman = DateTime.UtcNow,
            veritabani,
        });
    }
}

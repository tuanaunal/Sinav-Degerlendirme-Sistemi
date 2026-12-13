using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

/// <summary>
/// İşlem Geçmişi: işlem kayıtlarının (audit log) akademik hiyerarşiye göre okunması. Yalnızca okunur.
/// <list type="bullet">
/// <item>Her öğretim elemanı kendi işlemlerini görür.</item>
/// <item>Dersin sorumlu öğretim elemanı, dersindeki tüm işlemleri (yardımcılarının yaptıkları dahil) görür.</item>
/// <item>Bölüm başkanı bölümünün derslerindeki ve bölüm hesaplarının işlemlerini görür.</item>
/// <item>Dekanlık fakültesinin derslerindeki ve hesaplarının işlemlerini görür.</item>
/// </list>
/// Dersi yürütmeyen okuyucu (bölüm başkanı, dekanlık) kayıtlardaki öğrenci kimliğini maskeli görür.
/// Başkasının oturum kayıtları (giriş/çıkış, başarısız giriş) ve IP adresleri yalnızca Sistem Yönetimi ekranında görülür.
/// </summary>
[ApiController]
[Route("api/islem-gecmisi")]
[Authorize(Policy = Yetki.Okuyucu)]
public class IslemGecmisiController(SdsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IslemKaydiSayfasi> Listele([FromQuery] IslemFiltresi filtre, [FromQuery] int sayfa = 1)
    {
        var (sorgu, kapsam) = await KapsamAsync();
        var okuyucu = await KayitOkuyucu.AlAsync(db, User.KullaniciId(), tumIpler: false);
        return await IslemKayitlariController.SayfalaAsync(IslemKayitlariController.Filtrele(sorgu, filtre, okuyucu), sayfa, okuyucu, kapsam);
    }

    [HttpGet("excel")]
    public async Task<IActionResult> Excel([FromQuery] IslemFiltresi filtre)
    {
        var (sorgu, _) = await KapsamAsync();
        var okuyucu = await KayitOkuyucu.AlAsync(db, User.KullaniciId(), tumIpler: false);
        return await IslemKayitlariController.ExcelAsync(this, IslemKayitlariController.Filtrele(sorgu, filtre, okuyucu), okuyucu);
    }

    /// <summary>Filtreye uyan kayıtların belgesi (PDF, Word veya Excel).</summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor([FromQuery] IslemFiltresi filtre, [FromQuery] string? bicim = null)
    {
        var (sorgu, _) = await KapsamAsync();
        var okuyucu = await KayitOkuyucu.AlAsync(db, User.KullaniciId(), tumIpler: false);
        return await IslemKayitlariController.RaporAsync(this, db, IslemKayitlariController.Filtrele(sorgu, filtre, okuyucu), okuyucu, bicim);
    }

    /// <summary>Kullanıcının görebildiği kayıtlar ve bunun açıklaması</summary>
    private async Task<(IQueryable<IslemKaydi> Sorgu, string Kapsam)> KapsamAsync()
    {
        var ben = User.KullaniciId();
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum).Include(x => x.Fakulte).FirstAsync(x => x.Id == ben);

        // Sorumlusu olduğu dersler (silinmiş dersler dahil: kayıtlar silinen derse de bağlı kalır)
        var sorumlu = db.DersEgitmenleri.IgnoreQueryFilters()
            .Where(e => e.KullaniciId == ben && e.Gorev == EgitmenGorevi.Sorumlu).Select(e => e.DersId);
        int? bolum = k.Rol == KullaniciRolu.BolumBaskani ? k.BolumId : null;
        int? fakulte = k.Rol == KullaniciRolu.Dekanlik ? k.FakulteId : null;
        var birimDersleri = db.Dersler.IgnoreQueryFilters()
            .Where(d => (bolum != null && d.BolumId == bolum) || (fakulte != null && d.Bolum.FakulteId == fakulte)).Select(d => d.Id);
        var birimKisileri = db.Kullanicilar
            .Where(u => (bolum != null && u.BolumId == bolum)
                        || (fakulte != null && (u.FakulteId == fakulte || (u.Bolum != null && u.Bolum.FakulteId == fakulte))))
            .Select(u => u.Id);

        var sorgu = db.IslemKayitlari.AsNoTracking().Where(x =>
            x.KullaniciId == ben
            || (x.Kategori != IslemKategorisi.Oturum
                && ((x.DersId != null && (sorumlu.Contains(x.DersId.Value) || birimDersleri.Contains(x.DersId.Value)))
                    || (x.KullaniciId != null && birimKisileri.Contains(x.KullaniciId.Value)))));

        var aciklama = bolum is not null
            ? $"Kendi işlemleriniz, sorumlusu olduğunuz derslerdeki işlemler ve {k.Bolum?.Ad ?? "bölümünüzün"} derslerindeki ve hesaplarındaki işlemler"
            : fakulte is not null
                ? $"Kendi işlemleriniz, sorumlusu olduğunuz derslerdeki işlemler ve {k.Fakulte?.Ad ?? "fakültenizin"} derslerindeki ve hesaplarındaki işlemler"
                : "Kendi işlemleriniz ve sorumlusu olduğunuz derslerdeki işlemler (yardımcılarınızın yaptıkları dahil)";
        return (sorgu, aciklama);
    }
}

using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Hesap ve şifre yönetiminde kullanıcının hangi hesaplara dokunabileceği. Yönerge (bölüm başkanlığı): "Kurumsal kimlik servisi yoksa
/// hesap ve şifre sıfırlamayı yönetir." Yönetici yetkisi olan tüm hesapları, dekanlık kendi fakültesinin (bölümlerindeki ve dekanlık)
/// hesaplarını, bölüm başkanı yalnızca kendi bölümünün hesaplarını yönetir. Bölüm başkanı rol veya yönetici yetkisi veremez, hesabı
/// başka bölüme taşıyamaz; dekanlık yalnızca bölüm başkanı rolünü verip alabilir ve hesabı fakülte dışına taşıyamaz.
/// </summary>
public sealed record HesapKapsami(bool Tum, int? BolumId, string? BolumAdi, int? FakulteId = null, string? FakulteAdi = null)
{
    public bool Dekanlik => FakulteId is not null;

    public static async Task<HesapKapsami?> AlAsync(SdsDbContext db, ClaimsPrincipal kullanici)
    {
        if (kullanici.HasClaim(Yetki.ClaimYonetici, "true")) return new HesapKapsami(true, null, null);
        var id = kullanici.KullaniciId();
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum).Include(x => x.Fakulte).FirstOrDefaultAsync(x => x.Id == id);
        return k switch
        {
            { Rol: KullaniciRolu.BolumBaskani, BolumId: { } b } => new HesapKapsami(false, b, k.Bolum?.Ad),
            { Rol: KullaniciRolu.Dekanlik, FakulteId: { } f } => new HesapKapsami(false, null, null, f, k.Fakulte?.Ad),
            _ => null,
        };
    }

    public IQueryable<Kullanici> Filtrele(IQueryable<Kullanici> q) =>
        Tum ? q
        : Dekanlik ? q.Where(k => k.Rol != KullaniciRolu.Admin && (k.FakulteId == FakulteId || (k.Bolum != null && k.Bolum.FakulteId == FakulteId)))
        : q.Where(k => k.BolumId == BolumId && k.Rol != KullaniciRolu.Admin);

    /// <summary>Dekanlık kapsamı için hesabın <c>Bolum</c> gezintisi yüklenmiş olmalıdır.</summary>
    public bool Kapsar(Kullanici k) =>
        Tum || (k.Rol != KullaniciRolu.Admin && (Dekanlik
            ? k.FakulteId == FakulteId || k.Bolum?.FakulteId == FakulteId
            : k.BolumId == BolumId));
}

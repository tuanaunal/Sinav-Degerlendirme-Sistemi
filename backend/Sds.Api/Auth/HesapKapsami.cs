using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Hesap ve şifre yönetiminde kullanıcının hangi hesaplara dokunabileceği. Yönerge (bölüm başkanlığı): "Kurumsal kimlik servisi yoksa
/// hesap ve şifre sıfırlamayı yönetir." Yönetici yetkisi olan tüm hesapları, bölüm başkanı yalnızca kendi bölümünün hesaplarını
/// yönetir; bölüm başkanı rol veya yönetici yetkisi veremez, hesabı başka bölüme taşıyamaz.
/// </summary>
public sealed record HesapKapsami(bool Tum, int? BolumId, string? BolumAdi)
{
    public static async Task<HesapKapsami?> AlAsync(SdsDbContext db, ClaimsPrincipal kullanici)
    {
        if (kullanici.HasClaim(Yetki.ClaimYonetici, "true")) return new HesapKapsami(true, null, null);
        var id = kullanici.KullaniciId();
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum).FirstOrDefaultAsync(x => x.Id == id);
        return k is { Rol: KullaniciRolu.BolumBaskani, BolumId: { } b } ? new HesapKapsami(false, b, k.Bolum?.Ad) : null;
    }

    public IQueryable<Kullanici> Filtrele(IQueryable<Kullanici> q) => Tum ? q : q.Where(k => k.BolumId == BolumId && k.Rol != KullaniciRolu.Admin);

    public bool Kapsar(Kullanici k) => Tum || (k.BolumId == BolumId && k.Rol != KullaniciRolu.Admin);
}

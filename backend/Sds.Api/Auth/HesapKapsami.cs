using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Hesap ve şifre yönetiminde merdiven kuralı: herkes yalnızca bir alt kademenin hesaplarını açar, düzenler ve şifresini sıfırlar.
/// <list type="bullet">
/// <item>Bilgi işlem (sistem yöneticisi) → dekanlık hesapları</item>
/// <item>Dekanlık → kendi fakültesinin bölüm başkanları</item>
/// <item>Bölüm başkanı → kendi bölümünün öğretim elemanları</item>
/// </list>
/// Hiç kimse kendi kademesine, bir alttan daha aşağısına veya başka birime dokunamaz.
/// </summary>
/// <param name="Hedef">Yönetilen hesapların rolü</param>
/// <param name="BirimId">Dekanlıkta fakülte, bölüm başkanında bölüm; bilgi işlemde boş (tüm fakülteler)</param>
public sealed record HesapKapsami(KullaniciRolu Hedef, int? BirimId)
{
    public static async Task<HesapKapsami> AlAsync(SdsDbContext db, ClaimsPrincipal kullanici)
    {
        var id = kullanici.KullaniciId();
        var k = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Aktif);
        return k switch
        {
            { Rol: KullaniciRolu.Admin } => new(KullaniciRolu.Dekanlik, null),
            { Rol: KullaniciRolu.Dekanlik, FakulteId: { } f } => new(KullaniciRolu.BolumBaskani, f),
            { Rol: KullaniciRolu.BolumBaskani, BolumId: { } b } => new(KullaniciRolu.OgretimUyesi, b),
            // Rolü oturum sürerken değişen kullanıcı (ör. görevi biten bölüm başkanı) hiçbir hesabı kapsamaz
            _ => new(KullaniciRolu.OgretimUyesi, 0),
        };
    }

    public IQueryable<Kullanici> Filtrele(IQueryable<Kullanici> q) => Hedef switch
    {
        KullaniciRolu.Dekanlik => q.Where(k => k.Rol == KullaniciRolu.Dekanlik),
        KullaniciRolu.BolumBaskani => q.Where(k => k.Rol == KullaniciRolu.BolumBaskani && k.Bolum != null && k.Bolum.FakulteId == BirimId),
        _ => q.Where(k => k.Rol == KullaniciRolu.OgretimUyesi && k.BolumId == BirimId),
    };
}

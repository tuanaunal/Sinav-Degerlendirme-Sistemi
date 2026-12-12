using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Dekanlık Yönetimi kapsamı. Yönerge: "Dekanlık Yönetimi: dönemleri, bölümleri, bölüm başkanlarını, optik form ve notlandırma
/// kurallarını, raporları, işlem ve hata kayıtlarını yönetir." Dekanlık hesabı yalnızca kendi fakültesinin bölümlerini ve kayıtlarını
/// yönetir. Bilgi işlem fakültenin iç işleyişine karışmaz; fakülte tanımı, yedekleme ve yapay zekâ bağlantısı ondadır.
/// </summary>
public sealed record YonetimKapsami(int FakulteId)
{
    /// <summary>Dekanlık hesabının fakültesi; hesap artık dekanlık değilse hiçbir fakülteyi kapsamaz.</summary>
    public static async Task<YonetimKapsami> AlAsync(SdsDbContext db, ClaimsPrincipal kullanici)
    {
        var id = kullanici.KullaniciId();
        return new(await db.Kullanicilar.AsNoTracking().Where(x => x.Id == id && x.Aktif && x.Rol == KullaniciRolu.Dekanlik)
            .Select(x => x.FakulteId).FirstOrDefaultAsync() ?? 0);
    }

    /// <summary>Kapsamdaki kullanıcıların kimlikleri (fakültenin bölümlerindeki hesaplar ve dekanlık hesapları).</summary>
    public IQueryable<int> Kullanicilar(SdsDbContext db) => db.Kullanicilar
        .Where(k => k.FakulteId == FakulteId || (k.Bolum != null && k.Bolum.FakulteId == FakulteId)).Select(k => k.Id);

    /// <summary>Kapsamdaki dersler (silinmiş olanlar dahil: kayıtlar silinen derse de bağlı kalır).</summary>
    public IQueryable<int> Dersler(SdsDbContext db) => db.Dersler.IgnoreQueryFilters()
        .Where(d => d.Bolum.FakulteId == FakulteId).Select(d => d.Id);

    public const string FakulteDisiHatasi = "Bu işlem yalnızca kendi fakültenizin bölümlerinde yapılabilir.";
}

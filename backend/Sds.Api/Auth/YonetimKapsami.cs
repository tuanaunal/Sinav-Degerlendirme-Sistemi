using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Dekanlık Yönetimi kapsamı: dönemler, bölümler, bölüm başkanları, raporlar, işlem ve hata kayıtları. Optik form ve notlandırma
/// kuralları derslerle ilgili olduğu için bölüm başkanındadır (<see cref="BolumKapsami"/>). Dekanlık hesabı yalnızca kendi fakültesinin
/// bölümlerini ve kayıtlarını yönetir. Bilgi işlem fakültenin iç işleyişine karışmaz; fakülte tanımı, yedekleme ve yapay zekâ bağlantısı ondadır.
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

/// <summary>
/// Bölüm başkanının yönettiği bölüm: notlandırma kuralları ve optik form şablonları yalnızca bu bölümün dersleri için tanımlanır.
/// Hesap artık bölüm başkanı değilse veya bölümü yoksa hiçbir bölümü kapsamaz (0).
/// </summary>
public sealed record BolumKapsami(int BolumId, int FakulteId, string BolumAdi)
{
    public static async Task<BolumKapsami> AlAsync(SdsDbContext db, ClaimsPrincipal kullanici)
    {
        var id = kullanici.KullaniciId();
        return await db.Kullanicilar.AsNoTracking()
            .Where(x => x.Id == id && x.Aktif && x.Rol == KullaniciRolu.BolumBaskani && x.Bolum != null)
            .Select(x => new BolumKapsami(x.Bolum!.Id, x.Bolum.FakulteId, x.Bolum.Ad)).FirstOrDefaultAsync() ?? new(0, 0, "");
    }

    public const string BolumDisiHatasi = "Bu işlem yalnızca kendi bölümünüzde yapılabilir.";
    public const string BolumYokHatasi = "Hesabınız bir bölüme bağlı değil; dekanlıkla görüşün.";
}

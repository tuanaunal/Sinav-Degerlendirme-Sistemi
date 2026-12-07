using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Dekanlık Yönetimi kapsamı. Yönerge: "Dekanlık Yönetimi: dönemleri, bölümleri, bölüm başkanlarını, optik form ve notlandırma
/// kurallarını, raporları, işlem ve hata kayıtlarını yönetir." Yönetici yetkisi olan her şeyi görür; dekanlık hesabı yalnızca kendi
/// fakültesinin bölümlerini, hesaplarını ve kayıtlarını yönetir. Fakülte tanımı, yedekleme, yapay zekâ ayarları, KVKK ve çöp kutusu
/// teknik işlerdir, Sistem Yöneticisinde kalır.
/// </summary>
public sealed record YonetimKapsami(bool Tum, int? FakulteId, string? FakulteAdi)
{
    public static async Task<YonetimKapsami?> AlAsync(SdsDbContext db, ClaimsPrincipal kullanici)
    {
        if (kullanici.HasClaim(Yetki.ClaimYonetici, "true")) return new YonetimKapsami(true, null, null);
        if (!kullanici.IsInRole(nameof(KullaniciRolu.Dekanlik))) return null;
        var id = kullanici.KullaniciId();
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Fakulte).FirstOrDefaultAsync(x => x.Id == id && x.Aktif);
        return k is { Rol: KullaniciRolu.Dekanlik, FakulteId: { } f } ? new YonetimKapsami(false, f, k.Fakulte?.Ad) : null;
    }

    /// <summary>Bölüm bu kapsamın fakültesinde mi?</summary>
    public bool BolumuKapsar(Bolum b) => Tum || b.FakulteId == FakulteId;

    /// <summary>Kapsamdaki kullanıcıların kimlikleri (fakültenin bölümlerindeki hesaplar ve dekanlık hesapları).</summary>
    public IQueryable<int> Kullanicilar(SdsDbContext db) => db.Kullanicilar
        .Where(k => Tum || k.FakulteId == FakulteId || (k.Bolum != null && k.Bolum.FakulteId == FakulteId)).Select(k => k.Id);

    /// <summary>Kapsamdaki dersler (silinmiş olanlar dahil: kayıtlar silinen derse de bağlı kalır).</summary>
    public IQueryable<int> Dersler(SdsDbContext db) => db.Dersler.IgnoreQueryFilters()
        .Where(d => Tum || d.Bolum.FakulteId == FakulteId).Select(d => d.Id);

    public const string FakulteDisiHatasi = "Bu işlem yalnızca kendi fakültenizin bölümlerinde yapılabilir.";
}

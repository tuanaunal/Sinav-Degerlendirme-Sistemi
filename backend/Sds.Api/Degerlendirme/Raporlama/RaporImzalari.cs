using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme.Raporlama;

/// <summary>Raporun sonundaki imza alanı: "Hazırlayan" / "Onaylayan", kişinin adı ve görevi. Tarih ve imza elle doldurulur.</summary>
public record RaporImzasi(string Baslik, string Ad, string Gorev);

/// <summary>Raporların imza alanlarındaki kişiler: dersin sorumlusu, bölüm başkanı ve dekan.</summary>
public static class RaporImzalari
{
    private const string Atanmamis = "………………………………";

    /// <summary>Üst bilgi ve imza alanı için gereken ilişkileriyle ders</summary>
    public static Task<Ders> DersiAsync(SdsDbContext db, int dersId) => db.Dersler.AsNoTracking()
        .Include(d => d.Bolum).ThenInclude(b => b.Fakulte).Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici).FirstAsync(d => d.Id == dersId);

    public static RaporImzasi Sorumlu(Ders ders) => new("Hazırlayan",
        ders.Egitmenler.OrderBy(e => e.Gorev).Select(e => e.Kullanici.TamAd).FirstOrDefault() ?? Atanmamis, "Dersin Sorumlu Öğretim Elemanı");

    /// <summary>Ders raporları: sorumlu öğretim elemanı hazırlar, bölüm başkanı onaylar.</summary>
    public static async Task<List<RaporImzasi>> DersAsync(SdsDbContext db, Ders ders) =>
        [Sorumlu(ders), new("Onaylayan", await AdAsync(db, k => k.Rol == KullaniciRolu.BolumBaskani && k.BolumId == ders.BolumId), "Bölüm Başkanı")];

    /// <summary>Bölüm raporunu bölüm başkanı, fakülte raporunu dekan imzalar.</summary>
    public static async Task<List<RaporImzasi>> BirimAsync(SdsDbContext db, int bolumId, bool fakulteRaporu)
    {
        if (!fakulteRaporu) return [new("Hazırlayan", await AdAsync(db, k => k.Rol == KullaniciRolu.BolumBaskani && k.BolumId == bolumId), "Bölüm Başkanı")];
        var fakulteId = await db.Bolumler.Where(b => b.Id == bolumId).Select(b => b.FakulteId).FirstAsync();
        return [new("Onaylayan", await AdAsync(db, k => k.Rol == KullaniciRolu.Dekanlik && k.FakulteId == fakulteId), "Dekan")];
    }

    private static async Task<string> AdAsync(SdsDbContext db, System.Linq.Expressions.Expression<Func<Kullanici, bool>> kosul) =>
        (await db.Kullanicilar.AsNoTracking().Where(k => k.Aktif).Where(kosul).FirstOrDefaultAsync())?.TamAd ?? Atanmamis;
}

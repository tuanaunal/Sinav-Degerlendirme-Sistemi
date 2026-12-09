using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Dersin öğretim elemanı ekibini (bir sorumlu, isteğe bağlı yardımcılar) verilen listeyle değiştirir. Sistem yöneticisi ve bölüm
/// başkanı (kendi bölümünün dersleri için) aynı kuralları kullanır. Yönerge (bölüm başkanlığı): "Derslere bir veya birden fazla
/// öğretim elemanı atar."
/// </summary>
public static class EgitmenAtamaServisi
{
    /// <summary>Başarılıysa işlem kaydına yazılacak ayrıntıyı, değilse hata mesajını döner.</summary>
    public static async Task<(string? Hata, string? Ayrinti)> UygulaAsync(SdsDbContext db, Ders ders, List<int>? kullaniciIdleri, int? sorumluId)
    {
        var idler = (kullaniciIdleri ?? []).Distinct().ToList();
        if (idler.Count == 0) return ("Derse en az bir eğitmen atanmalıdır.", null);

        var gecerli = await db.Kullanicilar
            .Where(k => idler.Contains(k.Id) && k.Aktif && (k.Rol == KullaniciRolu.OgretimUyesi || k.Rol == KullaniciRolu.BolumBaskani || k.Rol == KullaniciRolu.Dekanlik))
            .Select(k => k.Id).ToListAsync();
        if (gecerli.Count != idler.Count)
            return ("Derslere yalnızca aktif öğretim elemanları ve bölüm başkanları eğitmen olarak atanabilir.", null);
        if (sorumluId is { } s && !idler.Contains(s))
            return ("Sorumlu öğretim elemanı eğitmenler arasında olmalıdır.", null);

        var eskiSorumlu = ders.Egitmenler.FirstOrDefault(e => e.Gorev == EgitmenGorevi.Sorumlu)?.KullaniciId;
        var sorumlu = sorumluId ?? (eskiSorumlu is { } es && idler.Contains(es) ? es : idler[0]);

        ders.Egitmenler.RemoveAll(e => !idler.Contains(e.KullaniciId));
        foreach (var kid in idler.Where(kid => ders.Egitmenler.All(e => e.KullaniciId != kid)))
            ders.Egitmenler.Add(new DersEgitmen { DersId = ders.Id, KullaniciId = kid, Gorev = EgitmenGorevi.Yardimci });
        // Önce herkes yardımcı yapılır, sonra tek sorumlu atanır: veritabanındaki "tek sorumlu" kuralı ara adımda bozulmasın
        // diye iki kayıt, ikisi tek işlemde (transaction)
        await using var islem = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
        foreach (var e in ders.Egitmenler) e.Gorev = EgitmenGorevi.Yardimci;
        await db.SaveChangesAsync();
        ders.Egitmenler.Single(e => e.KullaniciId == sorumlu).Gorev = EgitmenGorevi.Sorumlu;
        await db.SaveChangesAsync();
        if (islem is not null) await islem.CommitAsync();

        var adlar = await db.Kullanicilar.Where(k => idler.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => k.TamAd);
        return (null, $"Sorumlu: {adlar[sorumlu]}" + (idler.Count > 1 ? $"; Yardımcı: {string.Join(", ", idler.Where(x => x != sorumlu).Select(x => adlar[x]))}" : ""));
    }
}

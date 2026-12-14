using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Bir dönemde yürürlükte olan notlandırma kuralı sürümünü bulur. Sürümler yürürlük dönemine göre sıralanır; ders,
/// yürürlük dönemi kendi döneminden sonra olmayan en yeni sürümle değerlendirilir (aynı dönemde birden çok sürüm varsa
/// numarası büyük olan). Böylece yeni bir sürüm, yürürlük döneminden önceki derslerin sonuçlarını değiştirmez.
/// </summary>
public static class KuralServisi
{
    /// <summary>Dönem sıralama anahtarı: "2026-2027" Güz → 20261, Bahar → 20262.</summary>
    public static int DonemAnahtari(string akademikYil, Donem donem) =>
        int.Parse(akademikYil[..4]) * 10 + (int)donem;

    /// <summary>Dersin dönemi ve bölümü için yürürlükteki sürüm (bölümün kendi sürümü, yoksa fakültenin, o da yoksa ortak sürüm).</summary>
    public static async Task<KuralSurumu> DersIcinAsync(SdsDbContext db, Ders ders)
    {
        var fakulte = ders.Bolum?.FakulteId ?? await db.Bolumler.AsNoTracking().Where(b => b.Id == ders.BolumId).Select(b => (int?)b.FakulteId).FirstOrDefaultAsync();
        return await DonemIcinAsync(db, ders.AkademikYil, ders.Donem, fakulte, ders.BolumId);
    }

    public static async Task<KuralSurumu> SinavIcinAsync(SdsDbContext db, Sinav sinav)
    {
        var ders = await db.Dersler.IgnoreQueryFilters().AsNoTracking().Where(d => d.Id == sinav.DersId)
            .Select(d => new { d.AkademikYil, d.Donem, d.Bolum.FakulteId, d.BolumId }).FirstAsync();
        return await DonemIcinAsync(db, ders.AkademikYil, ders.Donem, ders.FakulteId, ders.BolumId);
    }

    /// <summary>Bugünün akademik döneminde yürürlükteki sürüm (bölüm veya fakülte verilirse onun).</summary>
    public static Task<KuralSurumu> GuncelAsync(SdsDbContext db, DateTime? tarih = null, int? fakulteId = null, int? bolumId = null)
    {
        var t = tarih ?? DateTime.UtcNow;
        return DonemIcinAsync(db, AkademikTakvim.AkademikYil(t), AkademikTakvim.Donem(t), fakulteId, bolumId);
    }

    public static async Task<KuralSurumu> DonemIcinAsync(SdsDbContext db, string akademikYil, Donem donem, int? fakulteId = null, int? bolumId = null)
    {
        var surumler = await db.KuralSurumleri.AsNoTracking().Include(k => k.Harfler).ToListAsync();
        if (surumler.Count == 0) throw new InvalidOperationException("Notlandırma kuralı tanımlı değil.");
        var surum = Sec(surumler, DonemAnahtari(akademikYil, donem), fakulteId, bolumId)
                    ?? surumler.Where(k => k.FakulteId == null && k.BolumId == null).DefaultIfEmpty(surumler[0])
                        .OrderBy(k => DonemAnahtari(k.YururlukAkademikYil, k.YururlukDonem)).ThenBy(k => k.SurumNo).First();
        surum.Harfler = surum.Harfler.OrderBy(h => h.Sira).ToList();
        return surum;
    }

    /// <summary>
    /// Dönem anahtarına ve bölüme göre yürürlükteki sürüm: bölümün o döneme kadar yürürlüğe girmiş kendi sürümü varsa en yenisi, yoksa
    /// fakültenin, o da yoksa ortak sürümlerin en yenisi; o dönemden önce hiçbir sürüm yoksa null.
    /// </summary>
    public static KuralSurumu? Sec(IEnumerable<KuralSurumu> surumler, int donemAnahtari, int? fakulteId = null, int? bolumId = null)
    {
        KuralSurumu? EnYeni(IEnumerable<KuralSurumu> k) => k.Where(x => DonemAnahtari(x.YururlukAkademikYil, x.YururlukDonem) <= donemAnahtari)
            .OrderByDescending(x => DonemAnahtari(x.YururlukAkademikYil, x.YururlukDonem)).ThenByDescending(x => x.SurumNo).FirstOrDefault();
        var liste = surumler as IList<KuralSurumu> ?? surumler.ToList();
        return (bolumId is { } b ? EnYeni(liste.Where(k => k.BolumId == b)) : null)
               ?? (fakulteId is { } f ? EnYeni(liste.Where(k => k.FakulteId == f && k.BolumId == null)) : null)
               ?? EnYeni(liste.Where(k => k.FakulteId == null && k.BolumId == null));
    }

    /// <summary>Geçme sınırı: başarısız olmayan en düşük harfin alt sınırı (Selçuk: DD = 50).</summary>
    public static int GecmeSiniri(KuralSurumu k) =>
        k.Harfler.Where(h => h.Durum != "Başarısız").Select(h => h.AltSinir).DefaultIfEmpty(50).Min();

    public static string DonemAdi(string akademikYil, Donem donem) => $"{akademikYil} {(donem == Donem.Guz ? "Güz" : "Bahar")}";
}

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

    /// <summary>Dersin dönemi ve fakültesi için yürürlükteki sürüm (fakültenin kendi sürümü, yoksa ortak sürüm).</summary>
    public static async Task<KuralSurumu> DersIcinAsync(SdsDbContext db, Ders ders)
    {
        var fakulte = ders.Bolum?.FakulteId ?? await db.Bolumler.AsNoTracking().Where(b => b.Id == ders.BolumId).Select(b => (int?)b.FakulteId).FirstOrDefaultAsync();
        return await DonemIcinAsync(db, ders.AkademikYil, ders.Donem, fakulte);
    }

    public static async Task<KuralSurumu> SinavIcinAsync(SdsDbContext db, Sinav sinav)
    {
        var ders = await db.Dersler.IgnoreQueryFilters().AsNoTracking().Where(d => d.Id == sinav.DersId)
            .Select(d => new { d.AkademikYil, d.Donem, d.Bolum.FakulteId }).FirstAsync();
        return await DonemIcinAsync(db, ders.AkademikYil, ders.Donem, ders.FakulteId);
    }

    /// <summary>Bugünün akademik döneminde yürürlükteki sürüm (fakülte verilirse o fakültenin).</summary>
    public static Task<KuralSurumu> GuncelAsync(SdsDbContext db, DateTime? tarih = null, int? fakulteId = null)
    {
        var t = tarih ?? DateTime.UtcNow;
        return DonemIcinAsync(db, AkademikTakvim.AkademikYil(t), AkademikTakvim.Donem(t), fakulteId);
    }

    public static async Task<KuralSurumu> DonemIcinAsync(SdsDbContext db, string akademikYil, Donem donem, int? fakulteId = null)
    {
        var surumler = await db.KuralSurumleri.AsNoTracking().Include(k => k.Harfler).ToListAsync();
        if (surumler.Count == 0) throw new InvalidOperationException("Notlandırma kuralı tanımlı değil.");
        var surum = Sec(surumler, DonemAnahtari(akademikYil, donem), fakulteId)
                    ?? surumler.Where(k => k.FakulteId == null).DefaultIfEmpty(surumler[0])
                        .OrderBy(k => DonemAnahtari(k.YururlukAkademikYil, k.YururlukDonem)).ThenBy(k => k.SurumNo).First();
        surum.Harfler = surum.Harfler.OrderBy(h => h.Sira).ToList();
        return surum;
    }

    /// <summary>
    /// Dönem anahtarına ve fakülteye göre yürürlükteki sürüm: fakültenin o döneme kadar yürürlüğe girmiş kendi sürümü varsa en yenisi,
    /// yoksa ortak sürümlerin en yenisi; o dönemden önce hiçbir sürüm yoksa null.
    /// </summary>
    public static KuralSurumu? Sec(IEnumerable<KuralSurumu> surumler, int donemAnahtari, int? fakulteId = null)
    {
        KuralSurumu? EnYeni(IEnumerable<KuralSurumu> k) => k.Where(x => DonemAnahtari(x.YururlukAkademikYil, x.YururlukDonem) <= donemAnahtari)
            .OrderByDescending(x => DonemAnahtari(x.YururlukAkademikYil, x.YururlukDonem)).ThenByDescending(x => x.SurumNo).FirstOrDefault();
        var liste = surumler as IList<KuralSurumu> ?? surumler.ToList();
        return (fakulteId is { } f ? EnYeni(liste.Where(k => k.FakulteId == f)) : null) ?? EnYeni(liste.Where(k => k.FakulteId == null));
    }

    /// <summary>Geçme sınırı: başarısız olmayan en düşük harfin alt sınırı (Selçuk: DD = 50).</summary>
    public static int GecmeSiniri(KuralSurumu k) =>
        k.Harfler.Where(h => h.Durum != "Başarısız").Select(h => h.AltSinir).DefaultIfEmpty(50).Min();

    public static string DonemAdi(string akademikYil, Donem donem) => $"{akademikYil} {(donem == Donem.Guz ? "Güz" : "Bahar")}";
}

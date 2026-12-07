using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Çöp kutusu (işlem geri alma). Yönerge: "yedekleme, veri kurtarma ve işlem geri alma mekanizmaları bulunur." Silinen ders veya
/// sınav hemen yok edilmez: silinme tarihi yazılır ve genel sorgu filtresiyle tüm ekranlardan gizlenir. Saklama süresi içinde geri
/// alınabilir; süre dolunca (veya kalıcı silme istenince) tüm verileriyle birlikte veritabanından kaldırılır.
/// </summary>
public static class CopKutusu
{
    public const int VarsayilanSaklamaGun = 30;

    public static int SaklamaGun(IConfiguration ayar) => ayar.GetValue("CopKutusu:SaklamaGun", VarsayilanSaklamaGun);

    /// <summary>Sınavı tüm verileriyle kalıcı olarak siler (dosyalar, anahtar, sonuçlar, eklemeler, çıktı eşleştirmesi).</summary>
    public static async Task SinavKaliciSilAsync(SdsDbContext db, int sinavId)
    {
        var sinav = await db.Sinavlar.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == sinavId);
        if (sinav is null) return;
        await SinavVerileriniSilAsync(db, [sinavId]);
        db.Sinavlar.Remove(sinav);
        await db.SaveChangesAsync();
    }

    /// <summary>Dersi tüm sınavları, sonuçları ve öğrenme çıktılarıyla birlikte kalıcı olarak siler.</summary>
    public static async Task DersKaliciSilAsync(SdsDbContext db, int dersId)
    {
        var ders = await db.Dersler.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.Id == dersId);
        if (ders is null) return;
        var sinavlar = await db.Sinavlar.IgnoreQueryFilters().Where(s => s.DersId == dersId).ToListAsync();
        await SinavVerileriniSilAsync(db, sinavlar.Select(s => s.Id).ToList());
        db.Sinavlar.RemoveRange(sinavlar);
        db.OgrenmeCiktilari.RemoveRange(await db.OgrenmeCiktilari.Where(c => c.DersId == dersId).ToListAsync());
        db.DersEgitmenleri.RemoveRange(await db.DersEgitmenleri.Where(e => e.DersId == dersId).ToListAsync());
        db.Dersler.Remove(ders);
        await db.SaveChangesAsync();
    }

    private static async Task SinavVerileriniSilAsync(SdsDbContext db, List<int> sinavIdleri)
    {
        db.SinavSonuclari.RemoveRange(await db.SinavSonuclari.Where(s => sinavIdleri.Contains(s.SinavId))
            .Include(s => s.SoruCevaplari).Include(s => s.Eklemeler).ToListAsync());
        db.OptikKayitlari.RemoveRange(await db.OptikKayitlari.Where(s => sinavIdleri.Contains(s.SinavId)).ToListAsync());
        db.KitapcikSorulari.RemoveRange(await db.KitapcikSorulari.Where(s => sinavIdleri.Contains(s.SinavId)).ToListAsync());
        db.SinavSorulari.RemoveRange(await db.SinavSorulari.Where(s => sinavIdleri.Contains(s.SinavId)).ToListAsync());
        db.SoruOgrenmeCiktilari.RemoveRange(await db.SoruOgrenmeCiktilari.Where(s => sinavIdleri.Contains(s.SinavId)).ToListAsync());
    }

    /// <summary>Saklama süresi dolan ders ve sınavları kalıcı olarak siler; silinen kayıt sayısını döner.</summary>
    public static async Task<int> TemizleAsync(SdsDbContext db, int saklamaGun)
    {
        var sinir = DateTime.UtcNow.AddDays(-saklamaGun);
        var dersler = await db.Dersler.IgnoreQueryFilters().Where(d => d.SilinmeTarihi != null && d.SilinmeTarihi < sinir).Select(d => d.Id).ToListAsync();
        var sinavlar = await db.Sinavlar.IgnoreQueryFilters()
            .Where(s => s.SilinmeTarihi != null && s.SilinmeTarihi < sinir && !dersler.Contains(s.DersId)).Select(s => s.Id).ToListAsync();
        foreach (var id in sinavlar) await SinavKaliciSilAsync(db, id);
        foreach (var id in dersler) await DersKaliciSilAsync(db, id);
        return dersler.Count + sinavlar.Count;
    }
}

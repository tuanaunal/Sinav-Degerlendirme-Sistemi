using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Yapay zekâya gönderilecek bir sınav verisi için kimliksizleştiriciyi hazırlar. Yönerge: "Yapay zekâya gönderilen veriler
/// kimliksizleştirilir, onaysız kişisel veri aktarılmaz." Kalıpla yakalanan numara ve e-postalara ek olarak dersin öğretim
/// elemanlarının adları ve sınavdaki öğrencilerin numara ve adları takma adlarla tanıtılır; metinde geçerlerse maskelenir.
/// </summary>
public static class KimlikHazirlayici
{
    public static async Task<Kimliksizlestirici> SinavIcinAsync(SdsDbContext db, Sinav sinav, CancellationToken iptal = default)
    {
        var kimlik = new Kimliksizlestirici();
        foreach (var e in await db.DersEgitmenleri.AsNoTracking().Include(e => e.Kullanici).Where(e => e.DersId == sinav.DersId).ToListAsync(iptal))
        {
            kimlik.Ekle(e.Kullanici.TamAd, "OGRETIM_ELEMANI");
            kimlik.Ekle($"{e.Kullanici.Ad} {e.Kullanici.Soyad}", "OGRETIM_ELEMANI");
        }
        var ogrenciler = await db.SinavSonuclari.AsNoTracking().Where(s => s.SinavId == sinav.Id)
            .Select(s => new { s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad }).ToListAsync(iptal);
        foreach (var o in ogrenciler) kimlik.OgrenciEkle(o.OgrenciNo, o.AdSoyad);
        return kimlik;
    }

    /// <summary>Dersin bütün sınavlarındaki öğrenciler ve dersin öğretim elemanları (dönem değerlendirmesi için).</summary>
    public static async Task<Kimliksizlestirici> DersIcinAsync(SdsDbContext db, int dersId, CancellationToken iptal = default)
    {
        var kimlik = new Kimliksizlestirici();
        foreach (var e in await db.DersEgitmenleri.AsNoTracking().Include(e => e.Kullanici).Where(e => e.DersId == dersId).ToListAsync(iptal))
        {
            kimlik.Ekle(e.Kullanici.TamAd, "OGRETIM_ELEMANI");
            kimlik.Ekle($"{e.Kullanici.Ad} {e.Kullanici.Soyad}", "OGRETIM_ELEMANI");
        }
        var ogrenciler = await db.SinavSonuclari.AsNoTracking().Where(s => s.Sinav.DersId == dersId)
            .Select(s => new { s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad }).Distinct().ToListAsync(iptal);
        foreach (var o in ogrenciler) kimlik.OgrenciEkle(o.OgrenciNo, o.AdSoyad);
        return kimlik;
    }
}

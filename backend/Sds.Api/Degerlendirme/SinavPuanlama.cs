using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

public static class SinavPuanlama
{
    /// <summary>
    /// Sınava giren (eşleşmiş) tüm öğrencilerin doğru/yanlış/boş sayılarını, ham puanlarını ve soru bazlı cevaplarını
    /// yeniden hesaplar. Cevap anahtarı veya kitapçık soru eşleştirmesi değiştiğinde çağrılır; SaveChanges çağıran tarafa aittir.
    /// </summary>
    public static async Task YenidenHesaplaAsync(SdsDbContext db, Sinav sinav)
    {
        // Açık uçlu sınavın puanları optikten değil not dosyasından gelir; yeniden hesaplanacak bir şey yok
        if (sinav.Format == SinavFormati.AcikUclu) return;

        var anahtar = await db.KitapcikSorulari.Where(k => k.SinavId == sinav.Id).ToListAsync();
        var sorular = await db.SinavSorulari.Where(s => s.SinavId == sinav.Id).ToListAsync();
        var sonuclar = await db.SinavSonuclari
            .Where(s => s.SinavId == sinav.Id)
            .Include(s => s.SoruCevaplari)
            .ToListAsync();

        // Karma sınavda klasik soruların puanı not dosyasından gelir; optikten yeniden hesaplanırken korunur
        var klasikNolar = sorular.Where(q => q.Klasik).Select(q => q.SoruNo).ToHashSet();
        foreach (var s in sonuclar)
        {
            var silinecek = s.SoruCevaplari.Where(c => !klasikNolar.Contains(c.SoruNo) || !s.SinavaGirdi).ToList();
            db.SoruCevaplari.RemoveRange(silinecek);
            s.SoruCevaplari.RemoveAll(silinecek.Contains);

            if (!s.SinavaGirdi || s.OptikCevaplar is null)
            {
                (s.DogruSayisi, s.YanlisSayisi, s.BosSayisi, s.HamPuan) = (0, 0, 0, s.SoruCevaplari.Sum(c => c.Puan));
                continue;
            }

            var kitapcik = sinav.KitapcikSayisi == 1 ? 'A' : s.Kitapcik ?? 'A';
            var p = PuanHesaplayici.Hesapla(s.OptikCevaplar, kitapcik, anahtar, sorular.Where(q => !q.Klasik).ToList());
            (s.DogruSayisi, s.YanlisSayisi, s.BosSayisi, s.HamPuan) = (p.Dogru, p.Yanlis, p.Bos, p.HamPuan + s.SoruCevaplari.Sum(c => c.Puan));
            foreach (var q in p.Sorular)
                s.SoruCevaplari.Add(new SoruCevabi { SoruNo = q.SoruNo, VerilenCevap = q.VerilenCevap, DogruMu = q.DogruMu, Puan = q.Puan });
        }
    }
}

/// <summary>Kayıt yapılmadan hesaplanan yeni ham puan (sınava girmediyse null) ve puanı değişen soru numaraları.</summary>
public record PuanOnizlemesi(decimal? YeniHam, List<int> DegisenSorular);

public static class PuanlamaOnizlemesi
{
    /// <summary>
    /// Yeni cevap anahtarı ve soru puanlarıyla her öğrencinin ham puanını kaydetmeden hesaplar (sınav girişi verisi değişmez).
    /// klasikSifirlanir: karma sınavda test soru sayısı değiştiği için klasik not puanları silinecek.
    /// </summary>
    public static Dictionary<int, PuanOnizlemesi> Hesapla(int kitapcikSayisi, IReadOnlyList<KitapcikSorusu> anahtar, IReadOnlyList<SinavSorusu> sorular,
        IEnumerable<SinavSonucu> sonuclar, bool klasikSifirlanir)
    {
        var test = sorular.Where(q => !q.Klasik).ToList();
        var klasikNolar = sorular.Where(q => q.Klasik).Select(q => q.SoruNo).ToHashSet();
        var sonuc = new Dictionary<int, PuanOnizlemesi>();
        foreach (var s in sonuclar)
        {
            if (!s.SinavaGirdi) { sonuc[s.Id] = new PuanOnizlemesi(null, []); continue; }
            var klasik = klasikSifirlanir ? 0 : s.SoruCevaplari.Where(c => klasikNolar.Contains(c.SoruNo)).Sum(c => c.Puan);
            if (s.OptikCevaplar is null) { sonuc[s.Id] = new PuanOnizlemesi(klasik, []); continue; }
            try
            {
                var kitapcik = kitapcikSayisi == 1 ? 'A' : s.Kitapcik ?? 'A';
                var p = PuanHesaplayici.Hesapla(s.OptikCevaplar, kitapcik, anahtar, test);
                var degisen = p.Sorular.Where(q => s.SoruCevaplari.FirstOrDefault(c => c.SoruNo == q.SoruNo)?.Puan != q.Puan).Select(q => q.SoruNo).ToList();
                sonuc[s.Id] = new PuanOnizlemesi(p.HamPuan + klasik, degisen);
            }
            catch (InvalidOperationException) { /* kitapçığın anahtarı yoksa yeniden hesaplama da hata verir; önizlemeye alınmaz */ }
        }
        return sonuc;
    }
}

public static class HarfNotu
{
    /// <summary>Puan tam sayıya yuvarlanır (49,5 → 50) ve harf notu aralığından bulunur.</summary>
    public static HarfNotuAraligi? Bul(decimal puan, IEnumerable<HarfNotuAraligi> araliklar)
    {
        var p = (int)Math.Round(puan, 0, MidpointRounding.AwayFromZero);
        return araliklar.FirstOrDefault(a => p >= a.AltSinir && p <= a.UstSinir);
    }
}

public static class SinavErisimi
{
    /// <summary>Kullanıcının eğitmeni olduğu derse ait sınav; değilse null.</summary>
    public static Task<Sinav?> ErisilebilirSinavAsync(this SdsDbContext db, int sinavId, int kullaniciId) =>
        db.Sinavlar.FirstOrDefaultAsync(s => s.Id == sinavId && s.Ders.Egitmenler.Any(e => e.KullaniciId == kullaniciId));
}

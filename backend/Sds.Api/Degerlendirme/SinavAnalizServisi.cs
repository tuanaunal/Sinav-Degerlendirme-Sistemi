using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Analiz raporu ve resmi formun ortak hesaplaması; iki çıktı da aynı sayıları gösterir.</summary>
public static class SinavAnalizServisi
{
    private const string Siklar = "ABCDE";

    public static async Task<SinavAnaliziYaniti> HesaplaAsync(SdsDbContext db, Sinav sinav)
    {
        var id = sinav.Id;
        var ders = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == sinav.DersId);
        var kural = await KuralServisi.DersIcinAsync(db, ders);
        var harfler = kural.Harfler;
        var sorular = await db.SinavSorulari.AsNoTracking().Where(s => s.SinavId == id).OrderBy(s => s.SoruNo).ToListAsync();
        var anahtarA = await db.KitapcikSorulari.AsNoTracking().Where(k => k.SinavId == id && k.Kitapcik == 'A')
            .ToDictionaryAsync(k => k.SoruNo, k => k.DogruCevap);
        var sonuclar = await db.SinavSonuclari.AsNoTracking()
            .Include(s => s.Ogrenci).Include(s => s.Eklemeler).Include(s => s.SoruCevaplari)
            .Where(s => s.SinavId == id).OrderBy(s => s.Ogrenci.OgrenciNo).ToListAsync();
        var girenler = sonuclar.Where(s => s.SinavaGirdi).ToList();

        // Puanlar raporda 100 üzerinden gösterilir
        decimal Yuzluk(SinavSonucu s) => s.DuzeltilmisPuan(sinav.MaksimumPuan) * 100 / sinav.MaksimumPuan;
        var puanlar = girenler.Select(Yuzluk).ToList();
        var ozet = Istatistik.Hesapla(sonuclar.Count, puanlar);

        // Geçme sınırı: başarısız olmayan en düşük harfin alt sınırı (Selçuk: DD = 50)
        var gecme = KuralServisi.GecmeSiniri(kural);
        decimal? basari = puanlar.Count == 0 ? null : Yuzde(puanlar.Count(p => Math.Round(p, MidpointRounding.AwayFromZero) >= gecme), puanlar.Count);

        var dagilim = Enumerable.Range(0, 10).Select(i =>
        {
            var alt = i * 10;
            var ust = i == 9 ? 100 : alt + 10;
            var sayi = puanlar.Count(p => p >= alt && (i == 9 ? p <= 100 : p < ust));
            return new DagilimAraligi($"{alt}-{ust}", alt, ust, sayi);
        }).ToList();

        // Madde analizi (iptal edilenler hariç): güçlük, üst/alt %27 ayırt edicilik ve Cronbach alfa
        var maddeSorulari = sorular.Where(q => !q.Iptal).ToDictionary(q => q.SoruNo, q => q.Puan);
        var (maddeler, maddeOzeti) = MaddeAnalizi.Hesapla(
            girenler.Select(g => (IReadOnlyDictionary<int, decimal>)g.SoruCevaplari.GroupBy(c => c.SoruNo).ToDictionary(x => x.Key, x => x.First().Puan)).ToList(),
            maddeSorulari);

        var soruAnalizleri = sorular.Select(q =>
        {
            var cevaplar = girenler.Select(g => g.SoruCevaplari.FirstOrDefault(c => c.SoruNo == q.SoruNo)).Where(c => c is not null).Select(c => c!).ToList();
            var n = cevaplar.Count;
            var siklar = new Dictionary<string, decimal>();
            // Karma sınavda test soruları çoktan seçmeli, klasik sorular açık uçlu gibi değerlendirilir
            var test = sinav.Format == SinavFormati.CoktanSecmeli || (sinav.Format == SinavFormati.Karma && !q.Klasik);
            if (test)
            {
                foreach (var h in Siklar) siklar[h.ToString()] = Yuzde(cevaplar.Count(c => c.VerilenCevap == h), n);
                siklar["Çoklu"] = Yuzde(cevaplar.Count(c => c.VerilenCevap == '*'), n);
                siklar["Boş"] = Yuzde(cevaplar.Count(c => c.VerilenCevap is null), n);
            }
            var ort = n == 0 ? 0 : cevaplar.Average(c => c.Puan);
            // Çoktan seçmelide doğru oranı; açık uçluda ortalama puanın soru puanına oranı
            var oran = test
                ? Yuzde(cevaplar.Count(c => c.DogruMu == true), n)
                : q.Puan == 0 ? 0 : Math.Round(ort * 100 / q.Puan, 1);
            // Çoktan seçmeli: doğru / yanlış / boş. Açık uçlu: tam puan / kısmi puan / boş (DogruMu null).
            var (dogru, yanlis, bos) = test
                ? (cevaplar.Count(c => c.DogruMu == true), cevaplar.Count(c => c.DogruMu != true && c.VerilenCevap is not null),
                   cevaplar.Count(c => c.DogruMu != true && c.VerilenCevap is null))
                : (cevaplar.Count(c => c.DogruMu == true), cevaplar.Count(c => c.DogruMu == false), cevaplar.Count(c => c.DogruMu is null));
            var madde = maddeler.GetValueOrDefault(q.SoruNo);
            return new SoruAnalizi(q.SoruNo, q.Puan, anahtarA.GetValueOrDefault(q.SoruNo), oran, Math.Round(ort, 2),
                dogru, yanlis, bos, siklar, q.Iptal, q.Klasik, madde?.Guclik, madde?.AyirtEdicilik,
                test ? null : MaddeAnalizi.PuanDagilimi(cevaplar.Select(c => c.Puan).ToList(), q.Puan));
        }).ToList();

        // Öğrenme çıktısı başarısı (paylarla ağırlıklı; ölçülmeyen çıktılar da durumuyla döner)
        var ciktiEslesme = await db.SoruOgrenmeCiktilari.AsNoTracking().Where(s => s.SinavId == id).ToListAsync();
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking().Where(c => c.DersId == sinav.DersId).OrderBy(c => c.SiraNo).ToListAsync();
        var esikler = CiktiHesabi.Esikler(kural);
        var ciktiAnalizi = CiktiHesabi.Hesapla(ciktilar, ciktiEslesme, sorular, girenler, esikler);

        var harfDagilimi = harfler.Select(h => new HarfSayisi(h.Harf, h.Durum,
            girenler.Count(g => HarfNotu.Bul(Yuzluk(g), harfler)?.Harf == h.Harf))).ToList();

        var genel = new AnalizGenelBilgi(ders.Kod, ders.Ad, ders.AkademikYil, ders.Donem == Donem.Guz ? "Güz" : "Bahar",
            sinav.Tur.ToString(), sinav.Format.ToString(), sinav.SoruSayisi, sinav.MaksimumPuan, sinav.KitapcikSayisi, sinav.Tarih,
            SinavAnahtari.Ad(sinav), SinavAnahtari.Yol(sinav));

        // Program çıktısı başarısı: Bologna katkı matrisiyle öğrenme çıktısı başarılarının ağırlıklı ortalaması
        var programCiktilari = await ProgramCiktisiHesabi.HesaplaAsync(db, sinav.DersId, CiktiHesabi.Yorumlanabilir(ciktiAnalizi), esikler.ProgramCiktisiEsigi);

        return new SinavAnaliziYaniti(genel, ozet, basari, gecme, dagilim, soruAnalizleri, ciktiAnalizi, harfDagilimi,
            sonuclar.Select(s => new OgrenciSecenegi(s.Id, s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad, s.SinavaGirdi)).ToList(),
            programCiktilari, maddeOzeti, esikler, false, OrnekKagitlar(girenler, Yuzluk));
    }

    /// <summary>
    /// İÖK örnek kâğıtları: en yüksek, medyana en yakın ve en düşük puanı alan öğrenciler (eşitlikte numarası küçük olan).
    /// Resmi formun "İÖK Kağıt" sayfasıyla aynı seçim kuralı.
    /// </summary>
    private static List<OrnekKagit> OrnekKagitlar(List<SinavSonucu> girenler, Func<SinavSonucu, decimal> yuzluk)
    {
        if (girenler.Count == 0) return [];
        var puanli = girenler.Select(g => (g, p: Math.Round(yuzluk(g), MidpointRounding.AwayFromZero))).OrderBy(x => x.g.Ogrenci.OgrenciNo).ToList();
        var sirali = puanli.Select(x => x.p).Order().ToList();
        var medyan = sirali.Count % 2 == 1 ? sirali[sirali.Count / 2] : (sirali[sirali.Count / 2 - 1] + sirali[sirali.Count / 2]) / 2;
        var orta = sirali.MinBy(p => Math.Abs(p - medyan));
        OrnekKagit Ornek(string duzey, decimal puan)
        {
            var x = puanli.First(y => y.p == puan);
            return new OrnekKagit(duzey, x.g.Id, x.g.Ogrenci.OgrenciNo, x.g.Ogrenci.AdSoyad, puan);
        }
        return [Ornek("Yuksek", sirali[^1]), Ornek("Orta", orta), Ornek("Dusuk", sirali[0])];
    }

    public const int EnFazlaOrnek = 5;

    /// <summary>
    /// Grup başına seçilebilir sayıda örnek kâğıt (İÖK): Yüksek = en yüksek puanlı N öğrenci, Düşük = en düşük puanlı N öğrenci,
    /// Orta = kalanlar arasından medyana en yakın N öğrenci. Bir öğrenci yalnızca bir grupta yer alır; sınava girenler 3N'den azsa
    /// N kısaltılır (en az 1). Eşitlikte numarası küçük olan önce gelir. Puanlar 100 üzerinden, tam sayıya yuvarlanarak karşılaştırılır.
    /// </summary>
    public static (int Sayi, decimal Medyan, List<(string Duzey, SinavSonucu Sonuc, decimal Puan)> Secim) OrnekSecimi(
        List<SinavSonucu> girenler, decimal maksimumPuan, int istenen)
    {
        if (girenler.Count == 0 || maksimumPuan <= 0) return (0, 0, []);
        var n = Math.Clamp(Math.Min(istenen, girenler.Count / 3), 1, EnFazlaOrnek);
        var puanli = girenler.Select(g => (g, p: Math.Round(g.DuzeltilmisPuan(maksimumPuan) * 100 / maksimumPuan, MidpointRounding.AwayFromZero)))
            .OrderBy(x => x.g.Ogrenci.OgrenciNo, StringComparer.Ordinal).ToList();
        var sirali = puanli.Select(x => x.p).Order().ToList();
        var medyan = sirali.Count % 2 == 1 ? sirali[sirali.Count / 2] : (sirali[sirali.Count / 2 - 1] + sirali[sirali.Count / 2]) / 2;
        var secilen = new HashSet<int>();
        var sonuc = new List<(string, SinavSonucu, decimal)>();
        void Sec(string duzey, IEnumerable<(SinavSonucu g, decimal p)> sira)
        {
            foreach (var x in sira.Where(x => !secilen.Contains(x.g.Id)).Take(n))
            {
                secilen.Add(x.g.Id);
                sonuc.Add((duzey, x.g, x.p));
            }
        }
        Sec("Yuksek", puanli.OrderByDescending(x => x.p));
        Sec("Dusuk", puanli.OrderBy(x => x.p));
        Sec("Orta", puanli.OrderBy(x => Math.Abs(x.p - medyan)).ThenBy(x => x.p));
        var sira = new Dictionary<string, int> { ["Yuksek"] = 0, ["Orta"] = 1, ["Dusuk"] = 2 };
        return (n, medyan, sonuc.OrderBy(x => sira[x.Item1]).ThenByDescending(x => x.Item3).ToList());
    }

    public static decimal Yuzde(int pay, int payda) => payda == 0 ? 0 : Math.Round(pay * 100m / payda, 1);
}

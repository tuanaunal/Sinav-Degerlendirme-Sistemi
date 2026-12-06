namespace Sds.Api.Degerlendirme;

/// <summary>Açık uçlu sorunun puan dağılımındaki bir dilim (ör. "Tam puan": 12 öğrenci).</summary>
public record PuanDilimi(string Etiket, int Sayi);

/// <summary>
/// Sınav düzeyinde madde analizi özeti. Yeterli: ayırt edicilik ve güvenirlik için öğrenci sayısı yeterli mi.
/// GrupBuyuklugu: üst ve alt grupların (%27) her birindeki öğrenci sayısı. Guvenirlik: Cronbach alfa (çoktan seçmelide KR-20'ye eşittir).
/// </summary>
public record MaddeAnaliziOzeti(bool Yeterli, int OgrenciSayisi, int MinimumOgrenci, int GrupBuyuklugu,
    decimal? OrtalamaGuclik, decimal? OrtalamaAyirtEdicilik, decimal? Guvenirlik, string? GuvenirlikYorumu);

/// <summary>Bir sorunun madde istatistikleri.</summary>
public record MaddeIstatistigi(decimal? Guclik, decimal? AyirtEdicilik);

/// <summary>
/// Klasik test kuramına göre madde analizi. Yönerge: "yeterli veri varsa madde güçlük ve ayırt edicilik".
/// - Güçlük indeksi p = sorudan alınan ortalama puan / soru puanı (0–1; büyüdükçe soru kolaylaşır).
/// - Ayırt edicilik indeksi D = (üst %27 grubun ortalama puanı − alt %27 grubun ortalama puanı) / soru puanı (−1…1).
///   Gruplar öğrencilerin sınavdaki toplam puanına göre oluşturulur.
/// - Güvenirlik: Cronbach alfa = k/(k−1) × (1 − Σ madde varyansı / toplam puan varyansı).
/// İptal edilen sorular hesaba katılmaz. Ayırt edicilik ve güvenirlik en az <see cref="MinimumOgrenci"/> öğrenciyle hesaplanır.
/// </summary>
public static class MaddeAnalizi
{
    public const int MinimumOgrenci = 20;
    public const decimal GrupOrani = 0.27m;

    /// <summary>
    /// puanlar[öğrenci][soruNo] = öğrencinin o sorudan aldığı puan. soruPuanlari: soruNo → tam puan (iptal edilenler hariç).
    /// </summary>
    public static (Dictionary<int, MaddeIstatistigi> Maddeler, MaddeAnaliziOzeti Ozet) Hesapla(
        IReadOnlyList<IReadOnlyDictionary<int, decimal>> puanlar, IReadOnlyDictionary<int, decimal> soruPuanlari)
    {
        var n = puanlar.Count;
        var yeterli = n >= MinimumOgrenci;
        var grup = yeterli ? (int)Math.Round(n * GrupOrani, MidpointRounding.AwayFromZero) : 0;
        var toplamlar = puanlar.Select(p => soruPuanlari.Keys.Sum(no => p.GetValueOrDefault(no))).ToList();
        var sirali = Enumerable.Range(0, n).OrderByDescending(i => toplamlar[i]).ToList();
        var ust = sirali.Take(grup).ToList();
        var alt = sirali.Skip(n - grup).ToList();

        var maddeler = new Dictionary<int, MaddeIstatistigi>();
        foreach (var (no, tam) in soruPuanlari)
        {
            if (n == 0 || tam <= 0) { maddeler[no] = new MaddeIstatistigi(null, null); continue; }
            var p = puanlar.Average(x => x.GetValueOrDefault(no)) / tam;
            decimal? d = yeterli && grup > 0
                ? (ust.Average(i => puanlar[i].GetValueOrDefault(no)) - alt.Average(i => puanlar[i].GetValueOrDefault(no))) / tam
                : null;
            maddeler[no] = new MaddeIstatistigi(Math.Round(p, 2), d is { } x ? Math.Round(x, 2) : null);
        }

        decimal? alfa = null;
        var k = soruPuanlari.Count;
        if (yeterli && k >= 2)
        {
            var toplamVaryans = Varyans(toplamlar);
            if (toplamVaryans > 0)
            {
                var maddeVaryanslari = soruPuanlari.Keys.Sum(no => Varyans(puanlar.Select(x => x.GetValueOrDefault(no)).ToList()));
                alfa = Math.Round((decimal)k / (k - 1) * (1 - maddeVaryanslari / toplamVaryans), 2);
            }
        }
        var gecerli = maddeler.Values.Where(m => m.Guclik is not null).ToList();
        var ozet = new MaddeAnaliziOzeti(yeterli, n, MinimumOgrenci, grup,
            gecerli.Count == 0 ? null : Math.Round(gecerli.Average(m => m.Guclik!.Value), 2),
            gecerli.Any(m => m.AyirtEdicilik is not null) ? Math.Round(gecerli.Where(m => m.AyirtEdicilik is not null).Average(m => m.AyirtEdicilik!.Value), 2) : null,
            alfa, alfa is { } a ? GuvenirlikYorumu(a) : null);
        return (maddeler, ozet);
    }

    /// <summary>Açık uçlu soruda öğrencilerin aldığı puanın tam puana oranına göre dağılımı.</summary>
    public static List<PuanDilimi> PuanDagilimi(IReadOnlyCollection<decimal> puanlar, decimal tam)
    {
        int Say(Func<decimal, bool> f) => puanlar.Count(p => f(tam <= 0 ? 0 : p / tam));
        return
        [
            new("0", Say(o => o <= 0)),
            new("%1–25", Say(o => o > 0 && o <= 0.25m)),
            new("%26–50", Say(o => o > 0.25m && o <= 0.50m)),
            new("%51–75", Say(o => o > 0.50m && o <= 0.75m)),
            new("%76–99", Say(o => o > 0.75m && o < 1)),
            new("Tam puan", Say(o => o >= 1)),
        ];
    }

    /// <summary>Güçlük yorumu: p &lt; 0,30 zor; 0,30–0,70 orta; 0,70'ten büyük kolay.</summary>
    public static string GuclikYorumu(decimal p) => p < 0.30m ? "Zor" : p <= 0.70m ? "Orta" : "Kolay";

    /// <summary>Ayırt edicilik yorumu (Ebel): ≥0,40 çok iyi; 0,30–0,39 iyi; 0,20–0,29 düzeltilmeli; &lt;0,20 zayıf; negatif ise sorun var.</summary>
    public static string AyirtEdicilikYorumu(decimal d) => d switch
    {
        < 0 => "Negatif: başarılı öğrenciler daha çok yanlış yapmış; cevap anahtarı veya soru ifadesi incelenmeli",
        < 0.20m => "Zayıf: soru çıkarılmalı veya yeniden yazılmalı",
        < 0.30m => "Düzeltilmeli",
        < 0.40m => "İyi",
        _ => "Çok iyi",
    };

    public static string GuvenirlikYorumu(decimal a) => a switch
    {
        >= 0.80m => "Yüksek",
        >= 0.70m => "Kabul edilebilir",
        >= 0.50m => "Düşük",
        _ => "Çok düşük",
    };

    private static decimal Varyans(IReadOnlyList<decimal> x)
    {
        if (x.Count < 2) return 0;
        var ort = x.Average();
        return x.Sum(v => (v - ort) * (v - ort)) / x.Count;
    }
}

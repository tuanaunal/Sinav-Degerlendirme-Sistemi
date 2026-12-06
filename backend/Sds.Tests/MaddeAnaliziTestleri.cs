using Sds.Api.Degerlendirme;

namespace Sds.Tests;

/// <summary>Yönerge: soru analizinde açık uçlu puan dağılımı; yeterli veri varsa madde güçlük ve ayırt edicilik.</summary>
public class MaddeAnaliziTestleri
{
    /// <summary>
    /// 30 öğrenci, 4 soru (her biri 1 puan). S1 ayırt edici (yalnız iyi öğrenciler doğru), S2 ters (yalnız zayıflar doğru),
    /// S3 herkes doğru, S4 çeldirici tarzı (ilk 20 doğru). Toplam puanı S1+S3+S4 belirler.
    /// </summary>
    private static List<IReadOnlyDictionary<int, decimal>> Veri(int n) =>
        Enumerable.Range(0, n).Select(i => (IReadOnlyDictionary<int, decimal>)new Dictionary<int, decimal>
        {
            [1] = i < n / 2 ? 1 : 0,
            [2] = i >= n - 5 ? 1 : 0,
            [3] = 1,
            [4] = i < 20 ? 1 : 0,
        }).ToList();

    private static readonly Dictionary<int, decimal> Puanlar = new() { [1] = 1, [2] = 1, [3] = 1, [4] = 1 };

    [Fact]
    public void GuclikVeAyirtEdicilik_UstAltYuzde27GruplarlaHesaplanir()
    {
        var (m, ozet) = MaddeAnalizi.Hesapla(Veri(30), Puanlar);
        Assert.True(ozet.Yeterli);
        Assert.Equal(8, ozet.GrupBuyuklugu); // 30 × 0,27 = 8,1
        Assert.Equal((0.50m, 1.00m), (m[1].Guclik!.Value, m[1].AyirtEdicilik!.Value)); // üst grubun hepsi doğru, alt grubun hiçbiri
        Assert.True(m[2].AyirtEdicilik < 0); // ters soru: negatif
        Assert.Equal((1.00m, 0.00m), (m[3].Guclik!.Value, m[3].AyirtEdicilik!.Value)); // herkes doğru: ayırt etmez
        Assert.Equal("Kolay", MaddeAnalizi.GuclikYorumu(m[3].Guclik!.Value));
        Assert.Equal("Zor", MaddeAnalizi.GuclikYorumu(m[2].Guclik!.Value)); // 5/30 = 0,17
        Assert.StartsWith("Negatif", MaddeAnalizi.AyirtEdicilikYorumu(m[2].AyirtEdicilik!.Value));
        Assert.Equal("Çok iyi", MaddeAnalizi.AyirtEdicilikYorumu(m[1].AyirtEdicilik!.Value));
        Assert.NotNull(ozet.Guvenirlik);
        Assert.Equal(Math.Round(new[] { 0.50m, 0.17m, 1.00m, 0.67m }.Average(), 2), ozet.OrtalamaGuclik);
    }

    [Fact]
    public void YetersizVeri_AyirtEdicilikVeGuvenirlikHesaplanmaz_GuclikHesaplanir()
    {
        var (m, ozet) = MaddeAnalizi.Hesapla(Veri(12), Puanlar);
        Assert.False(ozet.Yeterli);
        Assert.Equal((12, 20, 0), (ozet.OgrenciSayisi, ozet.MinimumOgrenci, ozet.GrupBuyuklugu));
        Assert.All(m.Values, x => Assert.Null(x.AyirtEdicilik));
        Assert.Null(ozet.Guvenirlik);
        Assert.Equal(0.50m, m[1].Guclik);
    }

    [Fact]
    public void AcikUcluPuanDagilimi_DilimlereAyrilir()
    {
        var d = MaddeAnalizi.PuanDagilimi([0, 0, 2, 5, 6, 8, 9.5m, 10, 10], 10);
        Assert.Equal(["0", "%1–25", "%26–50", "%51–75", "%76–99", "Tam puan"], d.Select(x => x.Etiket));
        Assert.Equal([2, 1, 1, 1, 2, 2], d.Select(x => x.Sayi));
    }
}

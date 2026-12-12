using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Örnek kâğıt seçim kuralı: yüksek / orta / düşük gruplar ayrık, az öğrencide grup başına sayı kısalır.</summary>
public class OrnekKagitTestleri
{
    private static List<SinavSonucu> Sonuclar(params decimal[] puanlar) => puanlar.Select((p, i) => new SinavSonucu
    {
        Id = i + 1, Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = p, Ogrenci = new Ogrenci { OgrenciNo = $"9{i:D8}", AdSoyad = $"Öğrenci {i + 1}" },
    }).ToList();

    [Fact]
    public void GruplarAyrik_MedyanaEnYakinlarOrtada()
    {
        var (n, medyan, secim) = SinavAnalizServisi.OrnekSecimi(Sonuclar(10, 95, 50, 55, 30, 80, 60, 45, 20, 70), 100, 2);
        Assert.Equal((2, 52.5m), (n, medyan));
        Assert.Equal([("Yuksek", 95m), ("Yuksek", 80m), ("Orta", 55m), ("Orta", 50m), ("Dusuk", 20m), ("Dusuk", 10m)],
            secim.Select(x => (x.Duzey, x.Puan)));
    }

    /// <summary>Puanlar tam sayıya yuvarlanmaz: 99 alan, numarası daha büyük olsa da 98,5 alandan önce seçilir.</summary>
    [Fact]
    public void YarimPuanFarki_SecimdeSayilir()
    {
        var (_, _, secim) = SinavAnalizServisi.OrnekSecimi(Sonuclar(98.5m, 99, 60, 11.5m, 11), 100, 1);
        Assert.Equal([("Yuksek", 99m), ("Orta", 60m), ("Dusuk", 11m)], secim.Select(x => (x.Duzey, x.Puan)));
    }

    [Fact]
    public void AzOgrencide_GrupBasinaSayiKisalir()
    {
        var (n, _, secim) = SinavAnalizServisi.OrnekSecimi(Sonuclar(40, 70, 90, 60), 100, 5);
        Assert.Equal(1, n);
        Assert.Equal(3, secim.Select(x => x.Sonuc.Id).Distinct().Count());
        Assert.Empty(SinavAnalizServisi.OrnekSecimi([], 100, 3).Secim);
    }
}

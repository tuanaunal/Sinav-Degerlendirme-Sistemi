using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge: öğrenme çıktısı için ölçen soru sayısı, toplam puan, başarı oranı, ilişkili öğrenci sayısı ve hesabın soru dökümü;
/// başarı eşikleri ayarlanabilir; ölçülmeyen çıktılar "Ölçülmedi / Yetersiz veri"; öğrenci bazlı çıktı başarısı.
/// </summary>
public class CiktiHesabiTestleri
{
    private static readonly List<OgrenmeCiktisi> Ciktilar =
    [
        new() { Id = 1, SiraNo = 1, Aciklama = "ÖÇ bir" },
        new() { Id = 2, SiraNo = 2, Aciklama = "ÖÇ iki" },
        new() { Id = 3, SiraNo = 3, Aciklama = "ÖÇ üç (ölçülmüyor)" },
    ];

    // S1 (10 puan) → ÖÇ1 %100; S2 (20 puan) → ÖÇ1 %40 ikincil, ÖÇ2 %60 birincil
    private static readonly List<SoruOgrenmeCiktisi> Eslesme =
    [
        new() { OgrenmeCiktisiId = 1, SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 },
        new() { OgrenmeCiktisiId = 1, SoruNo = 2, Duzey = CiktiDuzeyi.Ikincil, Pay = 40 },
        new() { OgrenmeCiktisiId = 2, SoruNo = 2, Duzey = CiktiDuzeyi.Birincil, Pay = 60 },
    ];

    private static readonly List<SinavSorusu> Sorular = [new() { SoruNo = 1, Puan = 10 }, new() { SoruNo = 2, Puan = 20 }];

    private static SinavSonucu Ogrenci(decimal s1, decimal s2) => new()
    {
        Eslesme = EslesmeDurumu.Otomatik,
        SoruCevaplari = [new() { SoruNo = 1, Puan = s1 }, new() { SoruNo = 2, Puan = s2 }],
    };

    [Fact]
    public void CiktiAnalizi_DurumToplamPuanOgrenciSayisiVeSoruDokumu()
    {
        // 6 öğrenci: S1 ortalaması 5 (10 üzerinden), S2 ortalaması 15 (20 üzerinden)
        var girenler = Enumerable.Range(0, 6).Select(i => i % 2 == 0 ? Ogrenci(10, 20) : Ogrenci(0, 10)).ToList();
        var a = CiktiHesabi.Hesapla(Ciktilar, Eslesme, Sorular, girenler, new CiktiEsikleri(60, 50, 5));

        var oc1 = a.Single(c => c.SiraNo == 1);
        // Toplam puan = 10 × 1 + 20 × 0,4 = 18; alınan ort. = 5 + 15 × 0,4 = 11 → %61,1
        Assert.Equal((18m, 6, 61.1m, CiktiHesabi.Basarili), (oc1.ToplamPuan, oc1.OgrenciSayisi, oc1.BasariOrani!.Value, oc1.Durum));
        Assert.Equal([1, 2], oc1.Sorular);
        Assert.Equal([(1, "Birincil", 10m, 5m, 50m), (2, "Ikincil", 8m, 6m, 75m)],
            oc1.Detay!.Select(d => (d.SoruNo, d.Duzey, d.AgirlikliPuan, d.OrtalamaPuan, d.Basari!.Value)));

        var oc2 = a.Single(c => c.SiraNo == 2);
        Assert.Equal((12m, 75m, CiktiHesabi.Basarili), (oc2.ToplamPuan, oc2.BasariOrani!.Value, oc2.Durum));

        var oc3 = a.Single(c => c.SiraNo == 3);
        Assert.Equal((CiktiHesabi.Olculmedi, (decimal?)null, 0), (oc3.Durum, oc3.BasariOrani, oc3.Sorular.Count));

        // Eşik ayarlanabilir: %65 eşikte ÖÇ1 hedefin altında kalır
        Assert.Equal(CiktiHesabi.HedefAltinda, CiktiHesabi.Hesapla(Ciktilar, Eslesme, Sorular, girenler, new CiktiEsikleri(65, 50, 5)).Single(c => c.SiraNo == 1).Durum);

        // Çift sayım yok: çıktılara dağıtılan toplam puan = soruların toplam puanı
        Assert.Equal(30m, a.Sum(c => c.ToplamPuan));

        // Program çıktısına yalnızca yorumlanabilir çıktılar girer
        Assert.Equal(new Dictionary<int, decimal?> { [1] = 61.1m, [2] = 75m, [3] = null }, CiktiHesabi.Yorumlanabilir(a));
    }

    [Fact]
    public void AzOgrenci_YetersizVeriOlarakIsaretlenir()
    {
        var girenler = new List<SinavSonucu> { Ogrenci(10, 20), Ogrenci(5, 10) };
        var a = CiktiHesabi.Hesapla(Ciktilar, Eslesme, Sorular, girenler, new CiktiEsikleri(50, 50, 5));
        Assert.All(a.Where(c => c.SiraNo != 3), c => Assert.Equal(CiktiHesabi.YetersizVeri, c.Durum));
        Assert.NotNull(a.Single(c => c.SiraNo == 1).BasariOrani); // değer gösterilir ama yorumlanmaz
        Assert.Null(CiktiHesabi.Yorumlanabilir(a)[1]);
    }

    [Fact]
    public void OgrenciBazliCiktiBasarisi()
    {
        var o = CiktiHesabi.Ogrenci(Ciktilar, Eslesme, Sorular, Ogrenci(10, 5), new CiktiEsikleri(50, 50, 5));
        Assert.Equal([1, 2], o.Select(x => x.SiraNo)); // ölçülmeyen ÖÇ3 yok
        // ÖÇ1: 10 + 5 × 0,4 = 12 / 18 → %66,7 başarılı; ÖÇ2: 5 × 0,6 = 3 / 12 → %25
        Assert.Equal((12m, 18m, 66.7m, true), (o[0].AlinanPuan, o[0].ToplamPuan, o[0].Basari!.Value, o[0].Basarili));
        Assert.Equal((3m, 12m, 25m, false), (o[1].AlinanPuan, o[1].ToplamPuan, o[1].Basari!.Value, o[1].Basarili));
    }
}

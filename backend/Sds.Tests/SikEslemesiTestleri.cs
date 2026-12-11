using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Kitapçıklarda şıklar karıştırıldığında: puanlama kendi anahtarıyla, cevap A kitapçığı şıkkına çevrilerek saklanır.</summary>
public class SikEslemesiTestleri
{
    private static readonly List<SinavSorusu> Sorular = [new() { SoruNo = 1, Puan = 50 }, new() { SoruNo = 2, Puan = 50 }];

    [Fact]
    public void Cevap_AKitapcigiSikkinaCevrilir_PuanKendiAnahtarindan()
    {
        // A kitapçığı: S1 doğru C, S2 doğru B. B kitapçığı aynı sırada; S1'in şıkları karıştırılmış: B'nin A şıkkı = A'nın C şıkkı
        List<KitapcikSorusu> anahtar =
        [
            new() { Kitapcik = 'A', SoruNo = 1, AnaSoruNo = 1, DogruCevap = "C" },
            new() { Kitapcik = 'A', SoruNo = 2, AnaSoruNo = 2, DogruCevap = "B" },
            new() { Kitapcik = 'B', SoruNo = 1, AnaSoruNo = 1, DogruCevap = "A", SikEslemesi = "CABDE" },
            new() { Kitapcik = 'B', SoruNo = 2, AnaSoruNo = 2, DogruCevap = "B" },
        ];
        var dogru = PuanHesaplayici.Hesapla("AB", 'B', anahtar, Sorular);
        Assert.Equal((2, 100m), (dogru.Dogru, dogru.HamPuan));
        Assert.Equal(['C', 'B'], dogru.Sorular.Select(s => s.VerilenCevap!.Value));   // B'deki A → A'daki C

        var yanlis = PuanHesaplayici.Hesapla("B*", 'B', anahtar, Sorular);
        Assert.Equal((0, 2), (yanlis.Dogru, yanlis.Yanlis));
        Assert.Equal(['A', '*'], yanlis.Sorular.Select(s => s.VerilenCevap!.Value));  // B'deki B → A'daki A; çoklu işaret aynı kalır
    }

    [Fact]
    public void Dogrulama_SikEslemesiyleCevaplarUyusmali()
    {
        var a = new Dictionary<int, string> { [1] = "C", [2] = "B" };
        var b = new Dictionary<(char, int), string> { [('B', 1)] = "A", [('B', 2)] = "B" };
        string? Dogrula(params string?[] e) =>
            OgrenmeCiktilariController.KitapcikEslestirmesiniDogrula(2, 2, a, b, [new('B', [1, 2], [.. e])]);

        Assert.Contains("uyuşmuyor", Dogrula(null, null));       // şıklar karışık ama eşleme girilmemiş
        Assert.Null(Dogrula("CABDE", null));
        Assert.Null(Dogrula("CABDE", "ABCDE"));                  // sıra değişmeyen eşleme de kabul edilir
        Assert.Contains("bir kez", Dogrula("AABDE", null));      // A-E permütasyonu değil
        Assert.Contains("uyuşmuyor", Dogrula("BACDE", null));    // B'nin A şıkkı A'da B olur; doğru cevap C ile uyuşmaz
        Assert.Equal("CABDE", OgrenmeCiktilariController.SikEslemesiNormal(" cabde "));
        Assert.Null(OgrenmeCiktilariController.SikEslemesiNormal("ABCDE"));
    }
}

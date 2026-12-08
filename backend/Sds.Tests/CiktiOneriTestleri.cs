using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;

namespace Sds.Tests;

/// <summary>
/// Yönerge: yapay zekâ her soruyu öğrenme çıktılarıyla eşleştirir, birincil/ikincil ilişki ve gerekçe önerir; öğretim elemanı
/// kabul eder, düzenler veya siler; birden fazla çıktı ölçülüyorsa puan dağılımı tanımlanır ve çift sayım yapılmaz.
/// </summary>
public class CiktiOneriTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private static ByteArrayContent Icerik(byte[] b)
    {
        var c = new ByteArrayContent(b);
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return c;
    }

    private static readonly List<OneriCiktisi> Ciktilar = [new(10, 1, "Birinci"), new(20, 2, "İkinci"), new(30, 3, "Üçüncü"), new(40, 4, "Dördüncü")];

    [Fact]
    public void Dogrulama_TekBirincilVeToplamYuzSaglar_BilinmeyenCiktiyiAtar()
    {
        const string json = """
            {"oneriler":[
              {"soruNo":1,"iliskiler":[{"ciktiNo":2,"duzey":"birincil","pay":100,"gerekce":"Yaşam döngüsü"}]},
              {"soruNo":2,"iliskiler":[{"ciktiNo":1,"duzey":"birincil","pay":50,"gerekce":"a"},{"ciktiNo":3,"duzey":"birincil","pay":30,"gerekce":"b"}]},
              {"soruNo":3,"iliskiler":[{"ciktiNo":9,"duzey":"birincil","pay":100,"gerekce":"yok"},{"ciktiNo":4,"duzey":"ikincil","pay":0,"gerekce":"c"}]},
              {"soruNo":4,"iliskiler":[{"ciktiNo":1,"duzey":"ikincil","pay":25,"gerekce":""},{"ciktiNo":2,"duzey":"ikincil","pay":25,"gerekce":""},
                                       {"ciktiNo":3,"duzey":"ikincil","pay":25,"gerekce":""},{"ciktiNo":4,"duzey":"ikincil","pay":25,"gerekce":""}]},
              {"soruNo":99,"iliskiler":[{"ciktiNo":1,"duzey":"birincil","pay":100,"gerekce":""}]}
            ],"uyarilar":[]}
            """;
        var (oneriler, uyarilar) = CiktiOnerici.Dogrula(json, Ciktilar, [1, 2, 3, 4, 5]);
        Assert.Equal([1, 2, 3, 4], oneriler.Select(o => o.SoruNo)); // 99 sınavda yok
        Assert.All(oneriler, o =>
        {
            Assert.Single(o.Iliskiler, i => i.Duzey == CiktiOnerici.Birincil);
            Assert.Equal(100m, o.Iliskiler.Sum(i => i.Pay));
            Assert.All(o.Iliskiler, i => Assert.True(i.YzOnerisi));
        });
        Assert.Equal(("Yaşam döngüsü", 20), (oneriler[0].Iliskiler[0].Gerekce, oneriler[0].Iliskiler[0].CiktiId));
        Assert.Equal([62.5m, 37.5m], oneriler[1].Iliskiler.Select(i => i.Pay)); // 50/30 orantılı düzeltildi
        Assert.Equal(40, Assert.Single(oneriler[2].Iliskiler).CiktiId); // ÖÇ9 yok; kalan tek çıktı birincil, %100
        Assert.Equal(3, oneriler[3].Iliskiler.Count); // en fazla 3 çıktı
        Assert.Contains(uyarilar, u => u.Contains("ÖÇ9"));
        Assert.Contains(uyarilar, u => u.Contains("birincil çıktı belirtilmemişti"));
        Assert.Contains(uyarilar, u => u.Contains("S5"));
    }

    [Fact]
    [Trait("Kabul", "K6")]
    public void IliskiKurallari_BirincilVePayToplamiDenetlenir()
    {
        SoruCiktiIliskisi I(int soru, int cikti, string duzey, decimal pay) => new(soru, cikti, duzey, pay);
        Assert.Null(OgrenmeCiktilariController.IliskileriDogrula([I(1, 10, "Birincil", 60), I(1, 20, "Ikincil", 40), I(2, 10, "Birincil", 100)]));
        Assert.Contains("birincil", OgrenmeCiktilariController.IliskileriDogrula([I(1, 10, "Ikincil", 100)]));
        Assert.Contains("birincil", OgrenmeCiktilariController.IliskileriDogrula([I(1, 10, "Birincil", 50), I(1, 20, "Birincil", 50)]));
        Assert.Contains("%100", OgrenmeCiktilariController.IliskileriDogrula([I(1, 10, "Birincil", 60), I(1, 20, "Ikincil", 30)]));
        Assert.Contains("aynı çıktı", OgrenmeCiktilariController.IliskileriDogrula([I(1, 10, "Birincil", 50), I(1, 10, "Ikincil", 50)]));
        Assert.Equal([33.33m, 33.33m, 33.34m], CiktiOnerici.PaylariDuzelt([1, 1, 1], out _));
    }

    [Fact]
    [Trait("Kabul", "K6")]
    public async Task Oneri_KabulDuzenleSil_PuanPaylariylaCiftSayimOlmaz()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var id = await NotDuzenlemeTamamSinav(elif);
        var yol = $"/api/sinavlar/{id}/ogrenme-ciktilari";

        // Çıktılar önceki dönemden getirilir (Bologna'daki 5 çıktı)
        var durum = (await (await elif.PostAsync($"{yol}/getir", null)).Content.ReadFromJsonAsync<CiktiDurumu>())!;
        Assert.Equal(5, durum.Ciktilar.Count);
        Assert.Equal(25, durum.MetniOlanSoruSayisi);
        var oc = durum.Ciktilar.ToDictionary(c => c.SiraNo, c => c.Id);

        // Öneri: kaydedilmez, her öneride tek birincil ve %100
        var oneriYaniti = await elif.PostAsJsonAsync($"{yol}/oneri", new CiktiOneriIstegi());
        Assert.True(oneriYaniti.IsSuccessStatusCode, await oneriYaniti.Content.ReadAsStringAsync());
        var oneri = (await oneriYaniti.Content.ReadFromJsonAsync<CiktiOnerisi>())!;
        Assert.True(oneri.Oneriler.Count >= 10, $"{oneri.Oneriler.Count} öneri");
        Assert.Equal("sds-deneme-1", oneri.Model);
        Assert.All(oneri.Oneriler, o => Assert.Equal(100m, o.Iliskiler.Sum(i => i.Pay)));
        var s1 = oneri.Oneriler.Single(o => o.SoruNo == 1);
        Assert.Equal(oc[2], s1.Iliskiler.Single(i => i.Duzey == "Birincil").CiktiId); // yaşam döngüsü sorusu → ÖÇ2
        Assert.NotNull(s1.Iliskiler[0].Gerekce);
        Assert.Empty((await elif.GetFromJsonAsync<CiktiDurumu>(yol))!.Iliskiler!);

        // Kurala aykırı ilişkiler reddedilir
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/eslestirme",
            new CiktiEslestirmeKaydi(null, false, [new(1, oc[2], "Ikincil", 100)]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/eslestirme",
            new CiktiEslestirmeKaydi(null, false, [new(1, oc[2], "Birincil", 60), new(1, oc[4], "Ikincil", 30)]))).StatusCode);

        // Kabul: önerilenler; düzenle: S1 = ÖÇ2 birincil %60 + ÖÇ4 ikincil %40; sil: S2 önerisi; önerisiz sorular elle ÖÇ1
        var iliskiler = oneri.Oneriler.Where(o => o.SoruNo is not (1 or 2)).SelectMany(o => o.Iliskiler).ToList();
        iliskiler.Add(new(1, oc[2], "Birincil", 60, "Gereksinim aşaması ÖÇ2'nin konusu", true));
        iliskiler.Add(new(1, oc[4], "Ikincil", 40, "Test aşamasına da değiniyor", false));
        foreach (var no in Enumerable.Range(3, 23).Where(n => oneri.Oneriler.All(o => o.SoruNo != n)))
            iliskiler.Add(new(no, oc[1], "Birincil", 100));
        (await elif.PutAsJsonAsync($"{yol}/eslestirme", new CiktiEslestirmeKaydi(null, true, iliskiler, oneri.CagriId))).EnsureSuccessStatusCode();

        durum = (await elif.GetFromJsonAsync<CiktiDurumu>(yol))!;
        Assert.Equal(iliskiler.Count, durum.Iliskiler!.Count);
        Assert.DoesNotContain(durum.Iliskiler, i => i.SoruNo == 2); // silinen öneri
        var kayitliS1 = durum.Iliskiler.Where(i => i.SoruNo == 1).ToList();
        Assert.Equal([(oc[2], "Birincil", 60m, true), (oc[4], "Ikincil", 40m, false)],
            kayitliS1.Select(i => (i.CiktiId, i.Duzey, i.Pay, i.YzOnerisi)));
        Assert.Equal("Gereksinim aşaması ÖÇ2'nin konusu", kayitliS1[0].Gerekce);

        // Çıktı başarısı paylarla ağırlıklı: Σ pay × ortalama puan / Σ pay × soru puanı
        var analiz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{id}/analiz"))!;
        var soru = analiz.Sorular.ToDictionary(s => s.SoruNo);
        foreach (var c in analiz.Ciktilar)
        {
            var paylar = durum.Iliskiler.Where(i => i.CiktiId == oc[c.SiraNo]).ToList();
            var beklenen = paylar.Sum(p => p.Pay * soru[p.SoruNo].OrtalamaPuan) * 100 / paylar.Sum(p => p.Pay * soru[p.SoruNo].Puan);
            Assert.True(Math.Abs(beklenen - c.BasariOrani!.Value) < 0.2m, $"ÖÇ{c.SiraNo}: beklenen {beklenen:0.0}, gelen {c.BasariOrani}");
        }
        // Çift sayım yok: tüm çıktılara dağıtılan puan, eşleşen soruların toplam puanına eşit
        var dagitilan = durum.Iliskiler.Sum(i => i.Pay / 100 * soru[i.SoruNo].Puan);
        var esleşen = durum.Iliskiler.Select(i => i.SoruNo).Distinct().Sum(n => soru[n].Puan);
        Assert.Equal(esleşen, dagitilan);
    }

    /// <summary>Örnek vize: anahtar soru dosyasından (soru metinleriyle) kaydedilir, eşleştirme ve not düzenleme tamamlanır.</summary>
    /// <summary>
    /// Soru metni kaydedilmemiş sorular (açık uçlu sınav, elle girilen anahtar) yüklenmiş soru dosyasından okunur; Word metni soru soru
    /// ayrılır. PDF ise kişisel veri onayı olmadan gönderilmez.
    /// </summary>
    [Fact]
    [Trait("Kabul", "K6")]
    public async Task AcikUcluSinav_SoruMetniYoksaSoruDosyasindanOnerilir_PdfOnaysizGonderilmez()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3304701" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("AcikUclu"), "format" } };
        form.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "OBIS_Sinif_Listesi_3304701_2026-2027_Guz.xlsx"))), "sinifListeleri", "liste.xlsx");
        var yukle = await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/final/dosyalar", form);
        Assert.True(yukle.IsSuccessStatusCode, await yukle.Content.ReadAsStringAsync());
        var id = (await yukle.Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/acik-uclu/soru-ayarlari", new SoruAyarlari(25, 100, true, []))).EnsureSuccessStatusCode();
        var yol = $"/api/sinavlar/{id}/ogrenme-ciktilari";
        (await elif.PostAsync($"{yol}/getir", null)).EnsureSuccessStatusCode();

        // Soru dosyası yokken öneri yapılamaz ve neden söylenir
        var yok = await elif.PostAsJsonAsync($"{yol}/oneri", new CiktiOneriIstegi());
        Assert.Equal(HttpStatusCode.BadRequest, yok.StatusCode);
        Assert.Contains("soru dosyasını", await yok.Content.ReadAsStringAsync());

        // Açık uçlu sınava soru dosyası yüklenebilir (cevap anahtarı ayrıştırılmaz)
        var word = new MultipartFormDataContent { { Icerik(File.ReadAllBytes(Path.Combine(Ornek, "Vize_Sorulari_3304701.docx"))), "dosya", "Sorular.docx" } };
        (await elif.PostAsync($"/api/sinavlar/{id}/soru-dosyasi", word)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/sinavlar/{id}/soru-dosyasi/ayristir", new AyristirmaIstegi(true))).StatusCode);

        // Öneri Word dosyasından soru soru okunan metinlerle yapılır
        var yanit = await elif.PostAsJsonAsync($"{yol}/oneri", new CiktiOneriIstegi());
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var oneri = (await yanit.Content.ReadFromJsonAsync<CiktiOnerisi>())!;
        Assert.True(oneri.Oneriler.Count >= 10, $"{oneri.Oneriler.Count} öneri");
        Assert.Contains(oneri.Uyarilar, u => u.Contains("25 sorunun metni soru dosyasından (Word) okundu"));
        Assert.Contains("Yazılım geliştirme yaşam döngüsünde", uygulama.Veritabani().YzCagrilari.OrderByDescending(c => c.Id).First().GonderilenMetin);

        // PDF soru dosyası: onaysız gönderilmez, onay istenir
        var pdf = new MultipartFormDataContent { { Icerik("%PDF-1.4 deneme"u8.ToArray()), "dosya", "Sorular.pdf" } };
        (await elif.PostAsync($"/api/sinavlar/{id}/soru-dosyasi", pdf)).EnsureSuccessStatusCode();
        var cagriSayisi = uygulama.Veritabani().YzCagrilari.Count();
        var onaysiz = await elif.PostAsJsonAsync($"{yol}/oneri", new CiktiOneriIstegi());
        Assert.Equal(HttpStatusCode.BadRequest, onaysiz.StatusCode);
        Assert.Contains("onayGerekli", await onaysiz.Content.ReadAsStringAsync());
        Assert.Equal(cagriSayisi, uygulama.Veritabani().YzCagrilari.Count()); // yapay zekâya hiçbir şey gönderilmedi
        var onayli = (await (await elif.PostAsJsonAsync($"{yol}/oneri", new CiktiOneriIstegi(null, true))).Content.ReadFromJsonAsync<CiktiOnerisi>())!;
        Assert.Contains(onayli.Uyarilar, u => u.Contains("Deneme sağlayıcısı PDF okuyamaz"));
    }

    private async Task<int> NotDuzenlemeTamamSinav(HttpClient istemci)
    {
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3304701" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "Optik_3304701_Vize.txt"))), "optik", "optik.txt");
        form.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "OBIS_Sinif_Listesi_3304701_2026-2027_Guz.xlsx"))), "sinifListeleri", "liste.xlsx");
        var id = (await (await istemci.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;

        var dosya = new MultipartFormDataContent { { Icerik(File.ReadAllBytes(Path.Combine(Ornek, "Vize_Sorulari_3304701.docx"))), "dosya", "Vize_Sorulari_3304701.docx" } };
        (await istemci.PostAsync($"/api/sinavlar/{id}/soru-dosyasi", dosya)).EnsureSuccessStatusCode();
        var oneri = (await (await istemci.PostAsJsonAsync($"/api/sinavlar/{id}/soru-dosyasi/ayristir", new AyristirmaIstegi(true))).Content.ReadFromJsonAsync<AnahtarOnerisi>())!;
        var anahtar = (await istemci.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        var b = anahtar.OptikSecenekleri.Single(o => o.CevapAnahtariMi && o.Kitapcik == 'B').Cevaplar.Select(c => c.ToString()).ToList();
        (await istemci.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [],
            [new KitapcikCevaplari('A', oneri.Sorular.Select(s => s.Cevap).ToList()), new KitapcikCevaplari('B', b)],
            oneri.Sorular.Select(s => new SoruMetniKaydi(s.SoruNo, s.Metin, s.Secenekler)).ToList(), oneri.CagriId))).EnsureSuccessStatusCode();

        var d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var k in d.BekleyenKagitlar)
            if (k.OneriSonucId is { } o) await istemci.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/eslestir", new ElleEslestir(k.Id, o));
            else await istemci.PostAsync($"/api/sinavlar/{id}/eslestirme/gozardi/{k.Id}", null);
        d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await istemci.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await istemci.PostAsync($"/api/sinavlar/{id}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();
        (await istemci.PostAsync($"/api/sinavlar/{id}/notlar/tamamla", null)).EnsureSuccessStatusCode();

        // İki kitapçıklı sınavda çıktı girişi kitapçık soru eşleştirmesinden sonra yapılır
        var bdenAya = File.ReadAllLines(Path.Combine(Ornek, "_dogrulama", "vize_cevap_anahtari.txt"))
            .Where(l => l.StartsWith('B') && l.Contains('→'))
            .Select(l => (int?)int.Parse(l.Split('→')[1].Trim()[1..])).ToList();
        (await istemci.PutAsJsonAsync($"/api/sinavlar/{id}/kitapcik-eslestirme", new KitapcikEslestirmeKaydi([new('B', bdenAya)]))).EnsureSuccessStatusCode();
        return id;
    }
}

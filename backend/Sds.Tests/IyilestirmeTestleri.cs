using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;

namespace Sds.Tests;

/// <summary>
/// Yönerge: yapay zekâ başarı verilerine dayanarak öneri üretir; her öneri ilgili soru, oran ve çıktıyla gerekçelendirilir;
/// öğretim elemanı öneriyi kabul eder, düzenler veya kendi değerlendirmesini yazar; öneriler gerçek sayısal analizlerle tutarlıdır.
/// </summary>
public class IyilestirmeTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private static ByteArrayContent Icerik(string ad)
    {
        var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Ornek, ad)));
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return c;
    }

    [Fact]
    [Trait("Kabul", "K8")]
    public async Task Oneriler_AnalizeDayanir_TutarlilikDenetlenir_KararlarKaydedilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var id = await NotDuzenlemesiTamamSinav(elif);
        var yol = $"/api/sinavlar/{id}/oneriler";
        var analiz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{id}/analiz"))!;

        // Üretim yalnızca eğitmene; Deneme sağlayıcısı analizden kural tabanlı öneri üretir
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PostAsync($"{yol}/uret", null)).StatusCode); // dersin eğitmeni değil
        var uretim = await elif.PostAsync($"{yol}/uret", null);
        Assert.True(uretim.IsSuccessStatusCode, await uretim.Content.ReadAsStringAsync());
        var oneriler = (await uretim.Content.ReadFromJsonAsync<List<OneriBilgisi>>())!;
        Assert.NotEmpty(oneriler);
        Assert.All(oneriler, o => { Assert.Equal("Bekliyor", o.Durum); Assert.NotEmpty(o.Dayanaklar); Assert.True(o.Tutarli, o.TutarlilikNotu); });

        // 17. soru: öğrencilerin çoğu B'yi seçti (anahtar D) → gerekçesinde S17'nin B oranı, analizle aynı
        var s17 = oneriler.Single(o => o.Baslik.StartsWith("S17: cevap"));
        var b = s17.Dayanaklar.Single(d => d.Tur == "sikOrani");
        Assert.Equal((17, "B"), (b.SoruNo, b.Sik));
        Assert.Equal(analiz.Sorular.Single(q => q.SoruNo == 17).SikOranlari["B"], b.GercekDeger);

        // Tutarlılık denetimi: yanlış sayı, olmayan soru ve gerekçesiz öneri işaretlenir
        var gercekB = analiz.Sorular.Single(q => q.SoruNo == 17).SikOranlari["B"];
        var json = $$"""
            {"oneriler":[
              {"tur":"soru","baslik":"Doğru","metin":"a","dayanaklar":[{"tur":"sikOrani","soruNo":17,"ciktiNo":0,"sik":"B","deger":{{(gercekB + 0.5m).ToString(System.Globalization.CultureInfo.InvariantCulture)}}}]},
              {"tur":"soru","baslik":"Yanlış sayı","metin":"b","dayanaklar":[{"tur":"sikOrani","soruNo":17,"ciktiNo":0,"sik":"B","deger":20}]},
              {"tur":"soru","baslik":"Olmayan soru","metin":"c","dayanaklar":[{"tur":"soruBasari","soruNo":99,"ciktiNo":0,"sik":"","deger":50}]},
              {"tur":"genel","baslik":"Gerekçesiz","metin":"d","dayanaklar":[]}
            ]}
            """;
        var t = OneriUretici.Dogrula(json, analiz);
        Assert.Equal([true, false, false, false], t.Select(x => x.Tutarli));
        Assert.Contains("analizde", t[1].TutarlilikNotu);
        Assert.Contains("böyle bir değer yok", t[2].TutarlilikNotu);
        Assert.StartsWith("Gerekçesiz", t[3].TutarlilikNotu);

        // Kararlar: düzenleme metin ister; kabul, düzenleme, ret
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/{s17.Id}", new OneriKarari("Duzenlendi", ""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/{s17.Id}", new OneriKarari("Bekliyor", null))).StatusCode);
        var kabul = (await (await elif.PutAsJsonAsync($"{yol}/{s17.Id}", new OneriKarari("Kabul", null))).Content.ReadFromJsonAsync<OneriBilgisi>())!;
        Assert.Equal(("Kabul", "Dr. Öğr. Üyesi Elif Yıldırım"), (kabul.Durum, kabul.KararVeren));
        var digerleri = oneriler.Where(o => o.Id != s17.Id).ToList();
        (await elif.PutAsJsonAsync($"{yol}/{digerleri[0].Id}", new OneriKarari("Duzenlendi", "Soruyu bir sonraki sınavda yeniden yazacağım."))).EnsureSuccessStatusCode();
        if (digerleri.Count > 1) (await elif.PutAsJsonAsync($"{yol}/{digerleri[1].Id}", new OneriKarari("Reddedildi", null))).EnsureSuccessStatusCode();

        // Öğretim elemanının kendi değerlendirmesi
        var kendi = (await (await elif.PostAsJsonAsync(yol, new YeniOneri("Konu", "Laboratuvar saatini artır", "Uygulama saatleri haftada bir saat artırılacak."))).Content.ReadFromJsonAsync<OneriBilgisi>())!;
        Assert.Equal(("Kabul", true), (kendi.Durum, kendi.OgretimElemaniYazdi));

        // Yeniden üretim: karar verilenler korunur, bekleyenler yenilenir
        var yeni = (await (await elif.PostAsync($"{yol}/uret", null)).Content.ReadFromJsonAsync<List<OneriBilgisi>>())!;
        Assert.Contains(yeni, o => o.Id == s17.Id && o.Durum == "Kabul");
        Assert.Contains(yeni, o => o.Id == kendi.Id);
        Assert.Contains(yeni, o => o.Id == digerleri[0].Id && o.DuzenlenmisMetin == "Soruyu bir sonraki sınavda yeniden yazacağım.");

        // Bölüm başkanı (rapor gönderildikten sonra) yalnızca kabul edilen / düzenlenen önerileri görür
        // Rapor yalnızca tamamlanmış sınav için gönderilir (bu test not düzenleme adımında kalan sınavı tamamlanmış sayar)
        using (var vt = uygulama.Veritabani())
        {
            vt.Sinavlar.Single(s => s.Id == id).Durum = Sds.Api.Domain.SinavDurumu.Tamamlandi;
            vt.SaveChanges();
        }
        await elif.SinavRaporunuGonderAsync(id);
        var baskanGorur = (await baskan.GetFromJsonAsync<List<OneriBilgisi>>(yol))!;
        Assert.Equal(3, baskanGorur.Count);
        Assert.All(baskanGorur, o => Assert.Contains(o.Durum, new[] { "Kabul", "Duzenlendi" }));
        // Gönderilmiş raporun önerileri değiştirilemez; ekip gönderimi geri çekince yeniden düzenler
        Assert.Equal(HttpStatusCode.Conflict, (await elif.DeleteAsync($"{yol}/{kendi.Id}")).StatusCode);
        Assert.True((await elif.PostAsJsonAsync($"/api/sinavlar/{id}/rapor-gonderimi/geri-cek", new { })).IsSuccessStatusCode);

        // Resmi formda kabul edilen öneriler sayfası
        using (var wb = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/sinavlar/{id}/resmi-form"))))
        {
            var ws = wb.Worksheet("İyileştirme Önerileri");
            Assert.Equal(3, Enumerable.Range(9, 10).Count(r => ws.Cell(r, 1).GetString().Length > 0 && int.TryParse(ws.Cell(r, 1).GetString(), out _)));
            Assert.Contains(Enumerable.Range(9, 3), r => ws.Cell(r, 3).GetString().Contains("S17 B şıkkı"));
        }

        // Yapay zekâ önerisi silinemez (reddedilir); kendi önerisi silinir
        Assert.Equal(HttpStatusCode.NotFound, (await elif.DeleteAsync($"{yol}/{s17.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await elif.DeleteAsync($"{yol}/{kendi.Id}")).StatusCode);
    }

    private async Task<int> NotDuzenlemesiTamamSinav(HttpClient istemci)
    {
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Icerik("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var id = (await (await istemci.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;
        var anahtar = (await istemci.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        var kitapciklar = anahtar.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList();
        (await istemci.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [], kitapciklar))).EnsureSuccessStatusCode();
        var d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var k in d.BekleyenKagitlar)
            if (k.OneriSonucId is { } o) await istemci.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/eslestir", new ElleEslestir(k.Id, o));
            else await istemci.PostAsync($"/api/sinavlar/{id}/eslestirme/gozardi/{k.Id}", null);
        d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await istemci.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await istemci.PostAsync($"/api/sinavlar/{id}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();
        (await istemci.PostAsync($"/api/sinavlar/{id}/notlar/tamamla", null)).EnsureSuccessStatusCode();
        return id;
    }
}

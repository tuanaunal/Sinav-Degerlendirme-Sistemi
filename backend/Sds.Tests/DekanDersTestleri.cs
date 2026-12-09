using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Dekan da öğretim üyesidir: bölüm başkanı onu bir derse atayabilir, dekan kendi dersinde sınav işlemlerini yapar; atanmadığı
/// dersin sınavına erişemez. (Selçuk Teknoloji Fakültesi'nde dekan, Bilgisayar Mühendisliği'nde ders vermektedir.)
/// </summary>
public class DekanDersTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    public async Task Dekan_DerseAtanir_KendiDersindeSinavGirer_BaskaDerseErisemez()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var dekan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        int dekanId, dersId, digerDersId;
        using (var db = uygulama.Veritabani())
        {
            dekanId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoDekanlik).Id;
            var bolumId = db.Bolumler.OrderBy(b => b.Id).First().Id;
            var ders = new Ders { Kod = "9996001", Ad = "Makine Öğrenmesi", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 3, BolumId = bolumId };
            db.Dersler.Add(ders);
            db.SaveChanges();
            dersId = ders.Id;
            digerDersId = db.Dersler.Single(d => d.Kod == "3304701" && d.AkademikYil == "2026-2027").Id;
        }

        // Bölüm başkanı dekanı adaylar arasında görür ve sorumlu atar
        var ekip = (await baskan.GetFromJsonAsync<DersEkibi>($"/api/birim/dersler/{dersId}/ekip"))!;
        Assert.Contains(ekip.Adaylar, a => a.Id == dekanId);
        (await baskan.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([dekanId], dekanId))).EnsureSuccessStatusCode();

        // Dekanın ders panosunda ders görünür; sınav dosyalarını yükler
        Assert.Contains((await dekan.GetFromJsonAsync<List<DersKarti>>("/api/dersler"))!, d => d.Id == dersId);
        var ornek = Path.Combine(KokKlasor(), "ornek-veriler");
        MultipartFormDataContent Form()
        {
            var f = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
            foreach (var (ad, alan) in new[] { ("Optik_3304701_Vize.txt", "optik"), ("OBIS_Sinif_Listesi_3304701_2026-2027_Guz.xlsx", "sinifListeleri") })
            {
                var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(ornek, ad)));
                c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                f.Add(c, alan, ad);
            }
            return f;
        }
        var yanit = await dekan.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", Form());
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());

        // Atanmadığı derste sınav işlemi yapamaz (dekanlık olarak sonuçları okuyabilir ama giremez)
        Assert.Contains((await dekan.PostAsync($"/api/dersler/{digerDersId}/sinavlar/final/dosyalar", Form())).StatusCode,
            new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
    }

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }
}

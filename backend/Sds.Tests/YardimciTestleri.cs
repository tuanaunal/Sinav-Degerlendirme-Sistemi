using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Sorumlu öğretim elemanı ve yardımcıları: yardımcı sınav girer, silme ve değerlendirme sorumluya aittir.</summary>
public class YardimciTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private Task<HttpClient> Admin() => uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
    private Task<HttpClient> Elif() => uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

    private int DersId(string kod) => uygulama.Veritabani().Dersler.Single(d => d.Kod == kod && d.AkademikYil == "2026-2027").Id;
    private int MehmetId => uygulama.Veritabani().Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
    private int ElifId => uygulama.Veritabani().Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;

    private static MultipartFormDataContent Form()
    {
        ByteArrayContent Dosya(string ad)
        {
            var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Ornek, ad)));
            c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return c;
        }
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Dosya("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Dosya("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        return form;
    }

    [Fact]
    [Trait("Kabul", "K2")]
    public async Task Yardimci_SinavGirer_SilmeVeDegerlendirmeSorumluya()
    {
        var elif = await Elif();
        var mehmet = await Mehmet();
        var dersId = DersId("3301104");

        // Yardımcı eklenmeden Mehmet dersi göremez
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/dersler/{dersId}")).StatusCode);

        // Sorumlu (Elif) adayları görür ve Mehmet'i yardımcı ekler
        var adaylar = await elif.GetFromJsonAsync<List<YardimciAdayi>>($"/api/dersler/{dersId}/yardimci-adaylari");
        Assert.Contains(adaylar!, a => a.Id == MehmetId);
        Assert.DoesNotContain(adaylar!, a => a.Id == ElifId);
        Assert.Equal(HttpStatusCode.OK, (await elif.PutAsJsonAsync($"/api/dersler/{dersId}/yardimcilar", new YardimciAtama([MehmetId]))).StatusCode);

        var detay = await elif.GetFromJsonAsync<DersDetayi>($"/api/dersler/{dersId}");
        Assert.Equal("Sorumlu", detay!.Gorevim);
        Assert.Equal(["Dr. Öğr. Üyesi Elif Yıldırım", "Dr. Öğr. Üyesi Mehmet Kaya (yardımcı)"], detay.Egitmenler);
        Assert.Equal([("Sorumlu", ElifId), ("Yardimci", MehmetId)], detay.Ekip!.Select(e => (e.Gorev, e.Id)));

        // Yardımcı dersi düzenleyebilir ve sınav girişini yapar
        var mehmetDetay = await mehmet.GetFromJsonAsync<DersDetayi>($"/api/dersler/{dersId}");
        Assert.Equal(("Yardimci", true), (mehmetDetay!.Gorevim, mehmetDetay.Duzenleyebilir));
        Assert.Contains(await mehmet.GetFromJsonAsync<List<DersKarti>>("/api/dersler"), d => d.Id == dersId && d.Gorevim == "Yardimci");
        var yukle = await mehmet.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", Form());
        Assert.Equal(HttpStatusCode.OK, yukle.StatusCode);
        var sinavId = (await yukle.Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;
        Assert.Equal(HttpStatusCode.OK, (await mehmet.GetAsync($"/api/sinavlar/{sinavId}/cevap-anahtari")).StatusCode);

        // Sorumluya ait işlemler yardımcıya kapalı
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.DeleteAsync($"/api/sinavlar/{sinavId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.DeleteAsync($"/api/dersler/{dersId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.PutAsJsonAsync($"/api/dersler/{dersId}/yardimcilar", new YardimciAtama([]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.GetAsync($"/api/dersler/{dersId}/yardimci-adaylari")).StatusCode);

        // Değerlendirme metnini yardımcı da yazar; son kaydeden ve zamanı saklanır, işlem kaydında görevi yazılır
        Assert.Equal(HttpStatusCode.NoContent, (await mehmet.PutAsJsonAsync($"/api/sinavlar/{sinavId}/degerlendirme", new { metin = "Yardımcının değerlendirmesi" })).StatusCode);
        using (var db = uygulama.Veritabani())
        {
            var s = db.Sinavlar.Single(x => x.Id == sinavId);
            Assert.Equal(("Yardımcının değerlendirmesi", "Dr. Öğr. Üyesi Mehmet Kaya"), (s.DegerlendirmeMetni, s.DegerlendirmeYazan));
            Assert.NotNull(s.DegerlendirmeTarihi);
            Assert.Contains(db.IslemKayitlari.Where(k => k.SinavId == sinavId && k.Islem == "Sınav değerlendirme metni kaydedildi").ToList(),
                k => k.KullaniciId == MehmetId && k.Ayrinti!.Contains("kaydeden: yardımcı"));
        }
        Assert.Equal(HttpStatusCode.NoContent, (await elif.PutAsJsonAsync($"/api/sinavlar/{sinavId}/degerlendirme", new { metin = "Sorumlunun düzeltmesi" })).StatusCode);
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal("Dr. Öğr. Üyesi Elif Yıldırım", db.Sinavlar.Single(x => x.Id == sinavId).DegerlendirmeYazan);
            Assert.Contains(db.IslemKayitlari.Where(k => k.SinavId == sinavId).ToList(),
                k => k.KullaniciId == ElifId && k.Ayrinti!.Contains("önceki yazan: Dr. Öğr. Üyesi Mehmet Kaya"));
        }

        // Sorumlu sınavı silebilir ve yardımcıyı çıkarır
        Assert.Equal(HttpStatusCode.OK, (await elif.DeleteAsync($"/api/sinavlar/{sinavId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await elif.PutAsJsonAsync($"/api/dersler/{dersId}/yardimcilar", new YardimciAtama([]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/dersler/{dersId}")).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K2")]
    public async Task Yonetici_SorumluyuSecer_DigerleriYardimciOlur()
    {
        var admin = await Admin();
        var dersId = DersId("3302205"); // Mehmet'in dersi
        List<EgitmenOzeti> Ekip() => uygulama.Veritabani().DersEgitmenleri.Where(e => e.DersId == dersId)
            .Select(e => new EgitmenOzeti(e.KullaniciId, "", e.Gorev.ToString())).OrderBy(e => e.Id).ToList();

        // Sorumlu belirtilmeden Elif eklenir: mevcut sorumlu (Mehmet) korunur, Elif yardımcı olur
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/yonetim/dersler/{dersId}/egitmenler", new EgitmenAtama([ElifId, MehmetId]))).StatusCode);
        Assert.Equal("Sorumlu", Ekip().Single(e => e.Id == MehmetId).Gorev);
        Assert.Equal("Yardimci", Ekip().Single(e => e.Id == ElifId).Gorev);

        // Sorumlu Elif yapılır; tek sorumlu kalır
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/yonetim/dersler/{dersId}/egitmenler", new EgitmenAtama([ElifId, MehmetId], ElifId))).StatusCode);
        Assert.Equal(["Sorumlu"], Ekip().Where(e => e.Id == ElifId).Select(e => e.Gorev));
        Assert.Single(Ekip(), e => e.Gorev == "Sorumlu");
        var satir = (await admin.GetFromJsonAsync<List<DersSatiri>>("/api/yonetim/dersler"))!.Single(d => d.Id == dersId);
        Assert.Equal("Sorumlu", satir.Egitmenler[0].Gorev);

        // Sorumlu listede olmalı
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync($"/api/yonetim/dersler/{dersId}/egitmenler", new EgitmenAtama([MehmetId], ElifId))).StatusCode);

        // Sorumlu çıkarılırsa listenin ilki sorumlu olur
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/yonetim/dersler/{dersId}/egitmenler", new EgitmenAtama([MehmetId]))).StatusCode);
        Assert.Equal([new EgitmenOzeti(MehmetId, "", "Sorumlu")], Ekip());
    }

    [Fact]
    public async Task YeniDersiAcan_SorumluOlur()
    {
        var mehmet = await Mehmet();
        var ders = await (await mehmet.PostAsJsonAsync("/api/dersler",
            new YeniDers("YRD101", "Yardımcı Test", "2026-2027", Donem.Bahar, OgretimTuru.NormalOgretim, 1))).Content.ReadFromJsonAsync<DersKarti>();
        Assert.Equal("Sorumlu", ders!.Gorevim);
        Assert.Equal(HttpStatusCode.OK, (await mehmet.DeleteAsync($"/api/dersler/{ders.Id}")).StatusCode);
    }
}

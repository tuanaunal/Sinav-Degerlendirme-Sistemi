using System.Net;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Fakülte, bölüm ve akademik dönem tanımları; derslerin ve öğretim elemanlarının bölüme bağlanması.</summary>
public class KurumTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private Task<HttpClient> Admin() => uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
    private Task<HttpClient> Elif() => uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

    private static async Task<int> Id(HttpResponseMessage y)
    {
        Assert.Equal(HttpStatusCode.OK, y.StatusCode);
        return (await y.Content.ReadFromJsonAsync<Dictionary<string, object>>())!["id"].ToString() is { } s ? int.Parse(s) : 0;
    }

    private static async Task<string> Mesaj(HttpResponseMessage y) =>
        (await y.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["mesaj"];

    [Fact]
    public async Task BaslangicVerisi_DerslerVeOgretimUyeleriBolumeBagli()
    {
        var mehmet = await Mehmet();

        var fakulteler = await mehmet.GetFromJsonAsync<List<FakulteBilgisi>>("/api/tanimlar/fakulteler");
        var bolum = fakulteler!.Single(f => f.Ad == BaslangicVerisi.VarsayilanFakulte).Bolumler.Single(b => b.Ad == BaslangicVerisi.VarsayilanBolum);
        Assert.True(bolum.DersSayisi >= 4);
        Assert.True(bolum.KullaniciSayisi >= 2); // Elif ve Mehmet
        Assert.Null(uygulama.Veritabani().Kullanicilar.Single(k => k.Eposta == "admin@selcuk.edu.tr").BolumId);

        var dersler = await mehmet.GetFromJsonAsync<List<DersKarti>>("/api/dersler");
        Assert.All(dersler!, d => Assert.Equal((BaslangicVerisi.VarsayilanBolum, BaslangicVerisi.VarsayilanFakulte), (d.Bolum, d.Fakulte)));

        var donemler = await mehmet.GetFromJsonAsync<List<DonemBilgisi>>("/api/tanimlar/donemler");
        Assert.Equal("2026-2027 Güz", donemler!.Single(d => d.Guncel).Ad);
        Assert.Equal(3, donemler.Single(d => d.Ad == "2026-2027 Güz").DersSayisi);
    }

    [Fact]
    public async Task FakulteVeBolum_YoneticiTanimlar_KullanimdakiSilinemez()
    {
        var admin = await Admin();

        // Öğretim üyesi tanım ekleyemez
        Assert.Equal(HttpStatusCode.Forbidden,
            (await (await Mehmet()).PostAsJsonAsync("/api/tanimlar/fakulteler", new FakulteKaydi("Tıp Fakültesi"))).StatusCode);

        var fakulteId = await Id(await admin.PostAsJsonAsync("/api/tanimlar/fakulteler", new FakulteKaydi("  Mühendislik   Fakültesi ")));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/tanimlar/fakulteler", new FakulteKaydi("mühendislik fakültesi"))).StatusCode);

        var bolumId = await Id(await admin.PostAsJsonAsync("/api/tanimlar/bolumler", new BolumKaydi(fakulteId, "Makine Mühendisliği")));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/tanimlar/bolumler", new BolumKaydi(fakulteId, "Makine Mühendisliği"))).StatusCode);

        var fakulteler = await admin.GetFromJsonAsync<List<FakulteBilgisi>>("/api/tanimlar/fakulteler");
        var yeni = fakulteler!.Single(f => f.Id == fakulteId);
        Assert.Equal("Mühendislik Fakültesi", yeni.Ad); // fazla boşluklar temizlenir
        Assert.Equal("Makine Mühendisliği", yeni.Bolumler.Single().Ad);

        // Bölümü olan fakülte silinemez; dersi olan bölüm silinemez
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/tanimlar/fakulteler/{fakulteId}")).StatusCode);
        var bilgisayar = fakulteler!.SelectMany(f => f.Bolumler).Single(b => b.Ad == BaslangicVerisi.VarsayilanBolum);
        var sil = await admin.DeleteAsync($"/api/tanimlar/bolumler/{bilgisayar.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, sil.StatusCode);
        Assert.Contains("silinemez", await Mesaj(sil));

        // Boş bölüm ve ardından boş fakülte silinir
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/tanimlar/bolumler/{bolumId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/tanimlar/fakulteler/{fakulteId}")).StatusCode);
    }

    [Fact]
    public async Task Ders_YalnizcaTanimliDonemdeAcilir_DersiOlanDonemSilinemez()
    {
        var admin = await Admin();
        var mehmet = await Mehmet();
        YeniDers Ders(string yil) => new("KRM101", "Kurum Test Dersi", yil, Donem.Guz, OgretimTuru.NormalOgretim, 1);

        // Tanımlı olmayan dönemde ders açılamaz
        var tanimsiz = await mehmet.PostAsJsonAsync("/api/dersler", Ders("2030-2031"));
        Assert.Equal(HttpStatusCode.BadRequest, tanimsiz.StatusCode);
        Assert.Contains("tanımlı değil", await Mesaj(tanimsiz));

        // Yönetici dönemi tanımlar; ders açılır ve öğretim üyesinin bölümüne bağlanır
        var donemId = await Id(await admin.PostAsJsonAsync("/api/tanimlar/donemler", new DonemKaydi("2030-2031", Donem.Guz)));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/tanimlar/donemler", new DonemKaydi("2030-2031", Donem.Guz))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/tanimlar/donemler", new DonemKaydi("2030-2032", Donem.Guz))).StatusCode);

        var ders = await mehmet.PostAsJsonAsync("/api/dersler", Ders("2030-2031"));
        Assert.Equal(HttpStatusCode.OK, ders.StatusCode);
        var kart = (await ders.Content.ReadFromJsonAsync<DersKarti>())!;
        Assert.Equal(BaslangicVerisi.VarsayilanBolum, kart.Bolum);

        // Güncel yapılınca panonun varsayılan yılı olur; güncel ve dersi olan dönem silinemez
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/tanimlar/donemler/{donemId}/guncel", null)).StatusCode);
        Assert.Equal("2030-2031", (await mehmet.GetFromJsonAsync<AkademikYillar>("/api/dersler/akademik-yillar"))!.Guncel);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/tanimlar/donemler/{donemId}")).StatusCode);

        var eski = (await admin.GetFromJsonAsync<List<DonemBilgisi>>("/api/tanimlar/donemler"))!.Single(d => d.Ad == "2026-2027 Güz");
        await admin.PostAsync($"/api/tanimlar/donemler/{eski.Id}/guncel", null);
        var dersVar = await admin.DeleteAsync($"/api/tanimlar/donemler/{donemId}");
        Assert.Equal(HttpStatusCode.BadRequest, dersVar.StatusCode);
        Assert.Contains("1 ders", await Mesaj(dersVar));

        // Ders silinince dönem de silinebilir
        Assert.Equal(HttpStatusCode.OK, (await mehmet.DeleteAsync($"/api/dersler/{kart.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/tanimlar/donemler/{donemId}")).StatusCode);
    }

    [Fact]
    public async Task BirdenCokBolumVarken_KullaniciVeDersIcinBolumSecilir()
    {
        var admin = await Admin();
        var fakulte = (await admin.GetFromJsonAsync<List<FakulteBilgisi>>("/api/tanimlar/fakulteler"))!.Single(f => f.Ad == BaslangicVerisi.VarsayilanFakulte);
        var ikinciBolum = await Id(await admin.PostAsJsonAsync("/api/tanimlar/bolumler", new BolumKaydi(fakulte.Id, "Elektrik-Elektronik Mühendisliği")));

        // Birden çok bölüm varken yeni öğretim üyesinin bölümü seçilmelidir
        var secilmedi = await admin.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "Ayşe", "Bölüm", "ayse.bolum@selcuk.edu.tr", "31001", false));
        Assert.Equal(HttpStatusCode.BadRequest, secilmedi.StatusCode);
        Assert.Contains("Bölüm seçilmelidir", await Mesaj(secilmedi));

        var eklendi = await admin.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "Ayşe", "Bölüm", "ayse.bolum@selcuk.edu.tr", "31001", false, ikinciBolum));
        var kullanici = (await eklendi.Content.ReadFromJsonAsync<KullaniciEklendi>())!.Kullanici;
        Assert.Equal((ikinciBolum, "Elektrik-Elektronik Mühendisliği"), (kullanici.BolumId, kullanici.Bolum));

        // Öğretim üyesinin açtığı ders kendi bölümüne bağlanır; istenirse başka bölüm seçilebilir
        var elif = await Elif();
        var kendi = (await (await elif.PostAsJsonAsync("/api/dersler",
            new YeniDers("KRM201", "Kendi Bölümü", "2026-2027", Donem.Bahar, OgretimTuru.NormalOgretim, 2))).Content.ReadFromJsonAsync<DersKarti>())!;
        Assert.Equal(BaslangicVerisi.VarsayilanBolum, kendi.Bolum);
        var baska = (await (await elif.PostAsJsonAsync("/api/dersler",
            new YeniDers("KRM202", "Servis Dersi", "2026-2027", Donem.Bahar, OgretimTuru.NormalOgretim, 2, ikinciBolum))).Content.ReadFromJsonAsync<DersKarti>())!;
        Assert.Equal("Elektrik-Elektronik Mühendisliği", baska.Bolum);

        // Kullanıcı başka bölüme taşınabilir
        var guncel = await admin.PutAsJsonAsync($"/api/yonetim/kullanicilar/{kullanici.Id}",
            new KullaniciGuncelleme("Dr.", "Ayşe", "Bölüm", "31001", false, true, fakulte.Bolumler.Single().Id));
        Assert.Equal(BaslangicVerisi.VarsayilanBolum, (await guncel.Content.ReadFromJsonAsync<KullaniciSatiri>())!.Bolum);
    }
}

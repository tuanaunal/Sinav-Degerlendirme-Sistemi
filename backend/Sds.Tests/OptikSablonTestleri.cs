using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;

namespace Sds.Tests;

/// <summary>Adlandırılmış optik şablonlar: yönetimi ve optik dosyanın seçilen şablonla okunması.</summary>
public class OptikSablonTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Liste = "/api/ayarlar/optik-sablonlar";
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private Task<HttpClient> Dekanlik() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
    private Task<HttpClient> Elif() => uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

    private static ByteArrayContent Dosya(string yol)
    {
        var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Ornek, yol)));
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return c;
    }

    private static List<OptikAlanBilgisi> Alanlar(int noBitis = 9, int? cevapBitis = null) =>
    [
        new("OgrenciNo", 1, noBitis),
        new("AdSoyad", 11, 30),
        new("KitapcikTuru", 31, 31),
        new("SinavTuru", 32, 32),
        new("Cevaplar", 33, cevapBitis),
    ];

    private static async Task<string> Mesaj(HttpResponseMessage y) =>
        (await y.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["mesaj"];

    [Fact]
    public async Task BaslangicSablonlari_BirTabanliKonumlarlaListelenir()
    {
        var sablonlar = await (await Mehmet()).GetFromJsonAsync<List<OptikSablonBilgisi>>(Liste);

        var standart = sablonlar!.Single(s => s.Ad == BaslangicVerisi.StandartSablonAdi);
        Assert.True(standart.Varsayilan);
        Assert.Equal(sablonlar![0].Id, standart.Id); // varsayılan listenin başında
        // Veritabanında 0 tabanlı (0–8) tutulan numara alanı ekranda 1–9 olarak görünür
        Assert.Equal(new OptikAlanBilgisi("OgrenciNo", 1, 9), standart.Alanlar.Single(a => a.Alan == "OgrenciNo"));
        Assert.Null(standart.Alanlar.Single(a => a.Alan == "Cevaplar").Bitis); // satır sonuna kadar

        var ornek = sablonlar.Single(s => s.Ad == BaslangicVerisi.OrnekSablonAdi);
        Assert.Equal(new OptikAlanBilgisi("Cevaplar", 43, 67), ornek.Alanlar.Single(a => a.Alan == "Cevaplar"));
    }

    [Fact]
    public async Task Sablon_EklenirDuzenlenirVarsayilanYapilirVeSilinir()
    {
        var dekanlik = await Dekanlik();

        var yanit = await dekanlik.PostAsJsonAsync(Liste, new OptikSablonKaydi("  Fen Fakültesi Formu ", "Deneme", Alanlar()));
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var yeni = (await yanit.Content.ReadFromJsonAsync<OptikSablonBilgisi>())!;
        Assert.Equal("Fen Fakültesi Formu", yeni.Ad);
        Assert.False(yeni.Varsayilan);
        // 1 tabanlı konumlar 0 tabanlı saklanır
        var kayit = uygulama.Veritabani().OptikFormAlanlari.Single(a => a.OptikSablonId == yeni.Id && a.Alan == Sds.Api.Domain.OptikAlan.OgrenciNo);
        Assert.Equal((0, 8), (kayit.Baslangic, kayit.Bitis));

        // Aynı ad (büyük-küçük harf farkıyla) ikinci kez kullanılamaz
        var ayniAd = await dekanlik.PostAsJsonAsync(Liste, new OptikSablonKaydi("fen fakültesi formu", null, Alanlar()));
        Assert.Equal(HttpStatusCode.BadRequest, ayniAd.StatusCode);

        // Düzenleme: cevaplar artık sabit bir konumda bitiyor
        var duzenle = await dekanlik.PutAsJsonAsync($"{Liste}/{yeni.Id}", new OptikSablonKaydi("Fen Fakültesi Formu", null, Alanlar(cevapBitis: 82)));
        Assert.Equal(HttpStatusCode.OK, duzenle.StatusCode);
        Assert.Equal(82, (await duzenle.Content.ReadFromJsonAsync<OptikSablonBilgisi>())!.Alanlar.Single(a => a.Alan == "Cevaplar").Bitis);

        // Fakültenin varsayılanı olur; sistemle gelen ortak varsayılan bozulmaz, dekanlık ortak şablonu değiştiremez ve silemez
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.PostAsync($"{Liste}/{yeni.Id}/varsayilan", null)).StatusCode);
        var liste = (await dekanlik.GetFromJsonAsync<List<OptikSablonBilgisi>>(Liste))!;
        Assert.Equal(yeni.Id, liste.Single(s => s.Varsayilan && s.FakulteId != null).Id);
        var standart = liste.Single(s => s.Ad == BaslangicVerisi.StandartSablonAdi);
        Assert.Equal((true, (int?)null), (standart.Varsayilan, standart.FakulteId));
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.DeleteAsync($"{Liste}/{standart.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsync($"{Liste}/{standart.Id}/varsayilan", null)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await dekanlik.DeleteAsync($"{Liste}/{yeni.Id}")).StatusCode);
        Assert.DoesNotContain((await dekanlik.GetFromJsonAsync<List<OptikSablonBilgisi>>(Liste))!, s => s.Id == yeni.Id);
    }

    [Theory]
    [InlineData("Ad Soyad ile Kitapçık Türü alanları çakışıyor")]
    [InlineData("yalnızca Cevaplar satır sonuna kadar okunabilir")]
    [InlineData("başlangıç konumu 1 veya daha büyük")]
    [InlineData("Cevaplar alanı diğer tüm alanlardan sonra")]
    public async Task Sablon_HataliKonumlarReddedilir(string beklenen)
    {
        var alanlar = Alanlar();
        alanlar = beklenen switch
        {
            var b when b.StartsWith("Ad Soyad") => [.. alanlar.Select(a => a.Alan == "KitapcikTuru" ? a with { Baslangic = 30, Bitis = 30 } : a)],
            var b when b.StartsWith("yalnızca") => [.. alanlar.Select(a => a.Alan == "AdSoyad" ? a with { Bitis = null } : a)],
            var b when b.StartsWith("başlangıç") => [.. alanlar.Select(a => a.Alan == "OgrenciNo" ? a with { Baslangic = 0 } : a)],
            _ => [.. alanlar.Select(a => a.Alan == "Cevaplar" ? a with { Baslangic = 20 } : a)],
        };

        var yanit = await (await Dekanlik()).PostAsJsonAsync(Liste, new OptikSablonKaydi("Hatalı Şablon", null, alanlar));

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Contains(beklenen, await Mesaj(yanit));
    }

    [Fact]
    public async Task OptikDosya_SecilenSablonlaOkunurVeSinavSablonuSaklar()
    {
        var elif = await Elif();
        var ornekId = (await elif.GetFromJsonAsync<List<OptikSablonBilgisi>>(Liste))!.Single(s => s.Ad == BaslangicVerisi.OrnekSablonAdi).Id;

        // Şablon seçilmezse varsayılan (standart) şablonla okunur: yönerge örneği bu düzene uymaz
        var varsayilanla = await elif.PostAsync("/api/dosyalar/optik/onizle",
            new MultipartFormDataContent { { Dosya("hoca-ornegi/ornek_optik_cikti.txt"), "dosya", "ornek.txt" } });
        Assert.Equal(HttpStatusCode.BadRequest, varsayilanla.StatusCode);
        var mesaj = await Mesaj(varsayilanla);
        Assert.Contains(BaslangicVerisi.StandartSablonAdi, mesaj);
        Assert.Contains("doğru optik şablonu seçin", mesaj);

        // Doğru şablon seçilince sorunsuz okunur
        var onizle = await elif.PostAsync("/api/dosyalar/optik/onizle", new MultipartFormDataContent
        {
            { Dosya("hoca-ornegi/ornek_optik_cikti.txt"), "dosya", "ornek.txt" },
            { new StringContent(ornekId.ToString()), "sablonId" },
        });
        Assert.Equal(HttpStatusCode.OK, onizle.StatusCode);
        var o = (await onizle.Content.ReadFromJsonAsync<OptikOnizleme>())!;
        Assert.Equal((ornekId, BaslangicVerisi.OrnekSablonAdi), (o.OptikSablonId, o.OptikSablonAdi));
        Assert.Equal(25, o.TahminiSoruSayisi);

        // Sınav yüklemesi seçilen şablonu ve adını saklar
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent
        {
            { new StringContent("CoktanSecmeli"), "format" },
            { new StringContent(ornekId.ToString()), "optikSablonId" },
            { Dosya("hoca-ornegi/ornek_optik_cikti.txt"), "optik", "ornek.txt" },
            { Dosya("hoca-ornegi/Sinif_Listesi.xlsx"), "sinifListeleri", "liste.xlsx" },
        };
        var yukle = await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form);
        Assert.Equal(HttpStatusCode.OK, yukle.StatusCode);
        var sinav = (await yukle.Content.ReadFromJsonAsync<SinavBilgisi>())!;
        Assert.Equal((ornekId, BaslangicVerisi.OrnekSablonAdi), (sinav.OptikSablonId, sinav.OptikSablonAdi));
        Assert.Equal(25, sinav.SoruSayisi);

        // Olmayan şablon seçilirse açık hata
        var yok = await elif.PostAsync("/api/dosyalar/optik/onizle", new MultipartFormDataContent
        {
            { Dosya("hoca-ornegi/ornek_optik_cikti.txt"), "dosya", "ornek.txt" },
            { new StringContent("9999"), "sablonId" },
        });
        Assert.Equal(HttpStatusCode.BadRequest, yok.StatusCode);
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;

namespace Sds.Tests;

/// <summary>Bölüm başkanı ve dekanlık rolleri: birime göre salt okunur erişim, rol atama kuralları.</summary>
public class RolTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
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
    private Task<HttpClient> Baskan() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
    private Task<HttpClient> Dekanlik() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");

    private int DersId(string kod) => uygulama.Veritabani().Dersler.Single(d => d.Kod == kod && d.AkademikYil == "2026-2027").Id;

    private static async Task<string> Mesaj(HttpResponseMessage y) =>
        (await y.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["mesaj"];

    /// <summary>Elif'in Ayrık Matematik dersine vize dosyaları yüklenir (sınav 1. adımda kalır).</summary>
    private async Task<int> ElifinSinavi()
    {
        var mevcut = uygulama.Veritabani().Sinavlar.FirstOrDefault(s => s.DersId == DersId("3301104"));
        if (mevcut is not null) return mevcut.Id;

        ByteArrayContent Dosya(string ad)
        {
            var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Ornek, ad)));
            c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return c;
        }
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Dosya("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Dosya("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var yanit = await (await Elif()).PostAsync($"/api/dersler/{DersId("3301104")}/sinavlar/vize/dosyalar", form);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        return (await yanit.Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;
    }

    [Fact]
    public async Task Giris_BirimBilgisiniDondurur()
    {
        var baskan = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*"));
        var b = (await baskan.Content.ReadFromJsonAsync<OturumYaniti>())!.Kullanici;
        Assert.Equal(("BolumBaskani", BaslangicVerisi.VarsayilanBolum), (b.Rol, b.Birim));

        var dekanlik = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*"));
        var d = (await dekanlik.Content.ReadFromJsonAsync<OturumYaniti>())!.Kullanici;
        Assert.Equal(("Dekanlik", BaslangicVerisi.VarsayilanFakulte), (d.Rol, d.Birim));
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task BolumBaskani_BolumundekiDersleriGorur_AmaNotGiremez()
    {
        var sinavId = await ElifinSinavi();
        var baskan = await Baskan();

        // Elif'in dersini salt okunur görür
        var ders = await baskan.GetFromJsonAsync<DersDetayi>($"/api/dersler/{DersId("3301104")}");
        Assert.False(ders!.Duzenleyebilir);
        Assert.Equal(HttpStatusCode.OK, (await baskan.GetAsync($"/api/dersler/{DersId("3301104")}/sinavlar/vize")).StatusCode);
        // Raporu öğretim elemanı bölüm başkanlığına göndermeden analize erişemez (403: "henüz gönderilmedi")
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/sinavlar/{sinavId}/analiz")).StatusCode);

        // Giriş işlemleri yalnızca eğitmene aittir
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync($"/api/sinavlar/{sinavId}/cevap-anahtari")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PutAsJsonAsync($"/api/sinavlar/{sinavId}/degerlendirme", new { metin = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.DeleteAsync($"/api/sinavlar/{sinavId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.DeleteAsync($"/api/dersler/{DersId("3301104")}")).StatusCode);

        // Ders veren biri olarak kendi dersini açabilir ve onun eğitmeni olur
        var kendi = await baskan.PostAsJsonAsync("/api/dersler",
            new YeniDers("BB101", "Bölüm Başkanının Dersi", "2026-2027", Sds.Api.Domain.Donem.Bahar, Sds.Api.Domain.OgretimTuru.NormalOgretim, 3));
        Assert.Equal(HttpStatusCode.OK, kendi.StatusCode);
        var kendiId = (await kendi.Content.ReadFromJsonAsync<DersKarti>())!.Id;
        Assert.True((await baskan.GetFromJsonAsync<DersDetayi>($"/api/dersler/{kendiId}"))!.Duzenleyebilir);

        // Öğretim elemanı başkasının dersini hâlâ göremez
        var mehmet = await Mehmet();
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/dersler/{DersId("3301104")}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/sinavlar/{sinavId}/analiz")).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task Dekanlik_FakultesindekiDersleriGorur_DersAcamazNotGiremez()
    {
        var sinavId = await ElifinSinavi();
        var dekanlik = await Dekanlik();

        Assert.False((await dekanlik.GetFromJsonAsync<DersDetayi>($"/api/dersler/{DersId("3302205")}"))!.Duzenleyebilir);
        // Rapor bölüm başkanlığına gönderilmeden dekanlık da analizi göremez
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync($"/api/sinavlar/{sinavId}/analiz")).StatusCode);

        // Dekan da ders verebilir: ders panosunda yalnızca kendisine atanmış dersler (burada yok) görünür. Ders açamaz; atanmadığı
        // dersin sınav girişine ve değerlendirmesine erişemez (yalnızca okur)
        Assert.Empty((await dekanlik.GetFromJsonAsync<List<DersKarti>>("/api/dersler"))!);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/dersler",
            new YeniDers("DK101", "Ders", "2026-2027", Sds.Api.Domain.Donem.Guz, Sds.Api.Domain.OgretimTuru.NormalOgretim, 1))).StatusCode);
        Assert.Contains((await dekanlik.GetAsync($"/api/sinavlar/{sinavId}/cevap-anahtari")).StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        Assert.Contains((await dekanlik.PutAsJsonAsync($"/api/sinavlar/{sinavId}/degerlendirme", new { metin = "x" })).StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task BirimPanosu_KapsamaGoreDersleriListeler()
    {
        var baskan = await (await Baskan()).GetFromJsonAsync<BirimOzeti>("/api/birim?akademikYil=2026-2027");
        Assert.Equal($"{BaslangicVerisi.VarsayilanBolum} Bölümü", baskan!.Kapsam);
        var bolum = Assert.Single(baskan.Bolumler);
        Assert.Equal("Prof. Dr. Ahmet Arslan", bolum.Baskan);
        Assert.Contains(bolum.Dersler, d => d.Kod == "3302205" && d.Egitmenler.SequenceEqual(["Dr. Öğr. Üyesi Mehmet Kaya"]));

        var dekanlik = await (await Dekanlik()).GetFromJsonAsync<BirimOzeti>("/api/birim?akademikYil=2026-2027");
        Assert.Equal(BaslangicVerisi.VarsayilanFakulte, dekanlik!.Kapsam);
        Assert.Contains(dekanlik.Bolumler, b => b.Ad == BaslangicVerisi.VarsayilanBolum && b.Dersler.Count >= 3);

        // Öğretim elemanı ve sistem yöneticisi birim panosunu göremez
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Mehmet()).GetAsync("/api/birim")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Admin()).GetAsync("/api/birim")).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task BilgiIslem_YalnizcaDekanlikHesaplariniYonetir()
    {
        var admin = await Admin();
        int bolumId, fakulteId, mehmetId, baskanId;
        using (var db = uygulama.Veritabani())
        {
            (bolumId, fakulteId) = (db.Bolumler.First().Id, db.Fakulteler.First().Id);
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
            baskanId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).Id;
        }
        KullaniciKaydi Kayit(string eposta, string? rol, int? bolum = null, int? fakulte = null) => new("Dr.", "Deneme", "Rol", eposta, "40001", bolum, rol, fakulte);

        // Bölüm başkanı, öğretim elemanı veya ikinci bilgi işlem hesabı açamaz
        foreach (var rol in new[] { "BolumBaskani", "OgretimUyesi", "Admin" })
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/yonetim/kullanicilar", Kayit("rol1@selcuk.edu.tr", rol, bolumId))).StatusCode);

        // Dekanlık için fakülte zorunlu
        Assert.Contains("fakülte seçilmelidir", await Mesaj(await admin.PostAsJsonAsync("/api/yonetim/kullanicilar", Kayit("rol4@selcuk.edu.tr", "Dekanlik"))));
        var dekan = await admin.PostAsJsonAsync("/api/yonetim/kullanicilar", Kayit("rol4@selcuk.edu.tr", null, fakulte: fakulteId));
        var satir = (await dekan.Content.ReadFromJsonAsync<KullaniciEklendi>())!.Kullanici;
        Assert.Equal(("Dekanlik", (int?)null, BaslangicVerisi.VarsayilanFakulte), (satir.Rol, satir.BolumId, satir.Fakulte));

        // Listesinde yalnızca dekanlıklar vardır; diğer hesapları düzenleyemez, şifrelerini sıfırlayamaz
        Assert.All((await admin.GetFromJsonAsync<List<KullaniciSatiri>>("/api/yonetim/kullanicilar"))!, k => Assert.Equal("Dekanlik", k.Rol));
        foreach (var id in new[] { mehmetId, baskanId })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/yonetim/kullanicilar/{id}/sifre-sifirla", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/api/yonetim/kullanicilar/{id}", new KullaniciGuncelleme("Dr.", "A", "B", "1", true))).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/yonetim/kullanicilar/{satir.Id}/sifre-sifirla", null)).StatusCode);

        // Şifre talebi bir üst kademeye düşer: dekanlık → bilgi işlem, bölüm başkanı → dekanlık
        var dekanlik = await Dekanlik();
        foreach (var e in new[] { BaslangicVerisi.DemoDekanlik, BaslangicVerisi.DemoBolumBaskani, "mehmet.kaya@selcuk.edu.tr" })
            await uygulama.CreateClient().PostAsJsonAsync("/api/auth/sifremi-unuttum", new SifremiUnuttumIstegi(e));
        async Task<string[]> Talepler(HttpClient c) => (await c.GetFromJsonAsync<List<SifreTalebiSatiri>>("/api/yonetim/sifre-talepleri"))!.Select(t => t.Eposta).ToArray();
        Assert.Equal([BaslangicVerisi.DemoDekanlik], await Talepler(admin));
        Assert.Equal([BaslangicVerisi.DemoBolumBaskani], await Talepler(dekanlik));
        Assert.Equal(["mehmet.kaya@selcuk.edu.tr"], await Talepler(await Baskan()));
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task BilgiIslem_FakulteninIcIsleyisineKarisamaz()
    {
        var admin = await Admin();
        var f = uygulama.Veritabani().Fakulteler.First().Id;
        var bolumId = uygulama.Veritabani().Bolumler.First().Id;
        var donemId = uygulama.Veritabani().AkademikDonemler.First().Id;
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/tanimlar/bolumler", new BolumKaydi(f, "Bilgi İşlemin Bölümü"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"/api/tanimlar/bolumler/{bolumId}", new BolumKaydi(f, "Yeni Ad"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"/api/tanimlar/bolumler/{bolumId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/tanimlar/donemler", new DonemKaydi("2033-2034", Sds.Api.Domain.Donem.Guz))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync($"/api/tanimlar/donemler/{donemId}/guncel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/yonetim/bolum-baskanlari")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/dersler")).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<List<CopOgesi>>("/api/cop-kutusu"))!);
        // Kendi işleri açıktır
        foreach (var yol in new[] { "/api/yonetim/yedekler", "/api/yonetim/yapay-zeka/ayarlar", "/api/yonetim/islem-kayitlari", "/api/yonetim/hata-kayitlari" })
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(yol)).StatusCode);
    }
}

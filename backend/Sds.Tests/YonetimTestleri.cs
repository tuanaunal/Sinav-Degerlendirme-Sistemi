using System.Net;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

public class YonetimTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private Task<HttpClient> Dekanlik() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
    private Task<HttpClient> Baskan() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task YetkisizOgretimUyesi_YonetimeErisemez()
    {
        var mehmet = await Mehmet();

        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.GetAsync("/api/yonetim/kullanicilar")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await mehmet.PostAsJsonAsync("/api/ayarlar/optik-sablonlar", new OptikSablonKaydi("X", null, []))).StatusCode);
    }

    [Fact]
    public async Task YeniOgretimUyesi_GeciciSifreyleGirerVeSifreDegistirmeliOlur()
    {
        var baskan = await Baskan();

        var yanit = await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Doç. Dr.", "Ali", "Veli", "Ali.Veli@selcuk.edu.tr", "12345"));
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var eklenen = await yanit.Content.ReadFromJsonAsync<KullaniciEklendi>();
        Assert.Equal("ali.veli@selcuk.edu.tr", eklenen!.Kullanici.Eposta);

        // Tahmin edilebilir eski kural (e-posta öneki + personel no + *) artık geçmez
        var eskiKural = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("ali.veli@selcuk.edu.tr", "ali.veli12345*"));
        Assert.Equal(HttpStatusCode.Unauthorized, eskiKural.StatusCode);

        var giris = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("ali.veli@selcuk.edu.tr", eklenen.GeciciSifre));
        var oturum = await giris.Content.ReadFromJsonAsync<OturumYaniti>();
        Assert.True(oturum!.Kullanici.SifreDegistirmeli);
        Assert.NotEqual(eklenen.GeciciSifre, uygulama.Veritabani().Kullanicilar.Single(k => k.Eposta == "ali.veli@selcuk.edu.tr").SifreHash);

        // Aynı e-posta ikinci kez eklenemez
        var tekrar = await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("", "Ali", "Veli", "ali.veli@selcuk.edu.tr", "99999"));
        Assert.Equal(HttpStatusCode.Conflict, tekrar.StatusCode);
    }

    [Fact]
    public async Task SifreTalebiOnaylaninca_GeciciSifreUretilir()
    {
        var db = uygulama.Veritabani();
        db.Kullanicilar.Add(new Kullanici
        {
            Ad = "Zeynep", Soyad = "Ak", Eposta = "zeynep.ak@selcuk.edu.tr", PersonelNo = "45678",
            SifreHash = BCrypt.Net.BCrypt.HashPassword("UnutulanSifre1"), Rol = KullaniciRolu.OgretimUyesi, SifreDegistirmeli = false,
            BolumId = db.Bolumler.Single(b => b.Ad == BaslangicVerisi.VarsayilanBolum).Id,
        });
        await db.SaveChangesAsync();
        await uygulama.CreateClient().PostAsJsonAsync("/api/auth/sifremi-unuttum", new SifremiUnuttumIstegi("zeynep.ak@selcuk.edu.tr"));

        var baskan = await Baskan();
        var talepler = await baskan.GetFromJsonAsync<List<SifreTalebiSatiri>>("/api/yonetim/sifre-talepleri?durum=Bekliyor");
        var talep = talepler!.Single(t => t.Eposta == "zeynep.ak@selcuk.edu.tr");

        // Talep beklerken eski şifre geçerlidir
        Assert.Equal(HttpStatusCode.OK, (await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("zeynep.ak@selcuk.edu.tr", "UnutulanSifre1"))).StatusCode);

        var onay = await baskan.PostAsync($"/api/yonetim/sifre-talepleri/{talep.Id}/onayla", null);
        Assert.Equal(HttpStatusCode.OK, onay.StatusCode);
        var sifirlanan = await onay.Content.ReadFromJsonAsync<SifreSifirlandi>();
        Assert.Equal("zeynep.ak@selcuk.edu.tr", sifirlanan!.Eposta);
        // İkinci kez işlenemez
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsync($"/api/yonetim/sifre-talepleri/{talep.Id}/reddet", null)).StatusCode);

        foreach (var eski in new[] { "UnutulanSifre1", "zeynep.ak45678*" })
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("zeynep.ak@selcuk.edu.tr", eski))).StatusCode);
        var giris = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("zeynep.ak@selcuk.edu.tr", sifirlanan.GeciciSifre));
        Assert.Equal(HttpStatusCode.OK, giris.StatusCode);
        Assert.True((await giris.Content.ReadFromJsonAsync<OturumYaniti>())!.Kullanici.SifreDegistirmeli);

        var onaylananlar = await baskan.GetFromJsonAsync<List<SifreTalebiSatiri>>("/api/yonetim/sifre-talepleri?durum=Onaylandi");
        Assert.Contains(onaylananlar!, t => t.Id == talep.Id && t.IsleyenKullanici != null);
    }

    [Fact]
    public async Task Notlandirma_ToplamYuzOlmazsaReddedilir_VarsayilanlarKaydedilebilir()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var mevcut = await baskan.GetFromJsonAsync<NotlandirmaBilgisi>("/api/ayarlar/notlandirma");
        Assert.Equal("AA – BA – BB – CB – CC – DC – FF", mevcut!.SemaAdi);
        Assert.Equal(mevcut.FinalAgirligi, mevcut.ButunlemeAgirligi);

        Assert.Equal(1, mevcut.SurumNo);

        var gelecek = DateTime.UtcNow.AddYears(2);
        var hatali = await baskan.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler",
            new KuralSurumuKaydi(gelecek, 50, 60, 30, mevcut.Harfler, "Senato kararı"));
        Assert.Equal(HttpStatusCode.BadRequest, hatali.StatusCode);

        var dogru = await baskan.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler",
            new KuralSurumuKaydi(gelecek, 40, 60, 30, mevcut.Harfler, "Senato kararı"));
        Assert.Equal(HttpStatusCode.OK, dogru.StatusCode);
        Assert.Equal("Mükemmel", mevcut.Harfler[0].Aciklama);

        // Başka bir kurumun tablosu: farklı harf sayısı, katsayı ve anlamlar kaydedilir ve olduğu gibi geri okunur
        List<HarfAraligi> kurum = [new("AA", 4, 90, 100, "Başarılı", "Pekiyi"), new("BB", 3, 75, 89, "Başarılı", "İyi"),
            new("CC", 2, 60, 74, "Başarılı", "Orta"), new("DD", 1, 50, 59, "Şartlı Geçer", "Geçer"), new("FF", 0, 0, 49, "Başarısız", "Başarısız")];
        var ozel = await baskan.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler", new KuralSurumuKaydi(gelecek.AddYears(1), 40, 60, 30, kurum, "Senato kararı 2029/1"));
        Assert.Equal(HttpStatusCode.OK, ozel.StatusCode);
        var kayit = await ozel.Content.ReadFromJsonAsync<KuralSurumuBilgisi>();
        Assert.Equal(kurum, kayit!.Harfler);

        // Tutarsız tablo reddedilir: en alttaki harf başarısız olmalıdır
        List<HarfAraligi> tutarsiz = [new("AA", 4, 50, 100, "Başarılı"), new("BB", 3, 0, 49, "Başarılı")];
        var red = await baskan.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler", new KuralSurumuKaydi(gelecek.AddYears(1), 40, 60, 30, tutarsiz, "Senato kararı 2029/2"));
        Assert.Equal(HttpStatusCode.BadRequest, red.StatusCode);
    }

    [Fact]
    public void HarfAraliklari_BoslukVeyaCakismaKabulEdilmez()
    {
        HarfAraligi H(string h, int alt, int ust, decimal k = 0, string d = "Başarılı") => new(h, k, alt, ust, d);

        Assert.Null(AyarlarController.HarfTablosunuDogrula([H("AA", 80, 100, 4), H("BA", 50, 79, 3), H("FF", 0, 49, 0, "Başarısız")]));
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 80, 100, 4), H("BA", 50, 78, 3), H("FF", 0, 49, 0, "Başarısız")]));
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 80, 100, 4), H("BA", 50, 79, 3), H("FF", 5, 49, 0, "Başarısız")]));
    }

    [Fact]
    public void HarfTablosu_KurumaGoreDegistirilebilirAmaTutarliOlmali()
    {
        HarfAraligi H(string h, int alt, int ust, decimal k, string d, string a = "") => new(h, k, alt, ust, d, a);

        // Selçuk Üniversitesi 2023 tablosu ve harf sayısı farklı bir kurum tablosu kabul edilir
        Assert.Null(AyarlarController.HarfTablosunuDogrula(Sds.Api.Data.BaslangicVerisi.VarsayilanHarfler()
            .Select(x => H(x.Harf, x.AltSinir, x.UstSinir, x.Katsayi, x.Durum, x.Aciklama)).ToList()));
        Assert.Null(AyarlarController.HarfTablosunuDogrula([H("AB", 90, 100, 4, "Başarılı"), H("B", 70, 89, 3, "Başarılı"), H("C", 55, 69, 2, "Şartlı Geçer"),
            H("F", 0, 54, 0, "Başarısız", "Başarısız")]));

        // Tekrarlanan harf, artan katsayı, başarısızın altında başarılı harf, en altta başarılı harf ve geçersiz durum reddedilir
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 50, 100, 4, "Başarılı"), H("AA", 0, 49, 0, "Başarısız")]));
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 80, 100, 3, "Başarılı"), H("BA", 50, 79, 3.5m, "Başarılı"), H("FF", 0, 49, 0, "Başarısız")]));
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 80, 100, 4, "Başarılı"), H("FD", 50, 79, 1, "Başarısız"), H("DC", 0, 49, 0.5m, "Şartlı Geçer")]));
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 50, 100, 4, "Başarılı"), H("BA", 0, 49, 3, "Başarılı")]));
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 50, 100, 4, "Geçti"), H("FF", 0, 49, 0, "Başarısız")]));
        Assert.NotNull(AyarlarController.HarfTablosunuDogrula([H("AA", 50, 100, 5, "Başarılı"), H("FF", 0, 49, 0, "Başarısız")]));
    }

    [Fact]
    public void OptikAlanlar_CakismaVeCevaplarSirasiKontrolEdilir()
    {
        OptikAlanBilgisi A(OptikAlan a, int b, int? s) => new(a.ToString(), b, s);
        List<OptikAlanBilgisi> Duzen(int adBitis, int cevapBaslangic) =>
        [
            // Konumlar ekrandaki gibi 1 tabanlı
            A(OptikAlan.OgrenciNo, 1, 9), A(OptikAlan.SinavTuru, 10, 10), A(OptikAlan.AdSoyad, 11, adBitis),
            A(OptikAlan.KitapcikTuru, 32, 32), A(OptikAlan.Cevaplar, cevapBaslangic, null),
        ];

        Assert.Null(OptikSablonlarController.AlanlariDogrula(Duzen(31, 33)));
        Assert.NotNull(OptikSablonlarController.AlanlariDogrula(Duzen(32, 33))); // ad soyad kitapçıkla çakışıyor
        Assert.NotNull(OptikSablonlarController.AlanlariDogrula(Duzen(31, 32))); // cevaplar kitapçıktan önce başlıyor
    }
}

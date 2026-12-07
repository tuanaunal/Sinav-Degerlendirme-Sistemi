using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (kullanıcı rolleri): "Dekanlık Yönetimi: dönemleri, bölümleri, bölüm başkanlarını, optik form ve notlandırma kurallarını,
/// raporları, işlem ve hata kayıtlarını yönetir." Dekanlık hesabı bunları yalnızca kendi fakültesinde yapar; fakülte tanımı, yedekleme,
/// yapay zekâ ve KVKK işlemleri Sistem Yöneticisinde kalır.
/// </summary>
public class DekanlikYonetimiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private Task<HttpClient> Dekanlik() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
    private Task<HttpClient> Admin() => uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
    private Task<HttpClient> Baskan() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

    /// <summary>Başka bir fakülte, bölümü ve o bölümde bir öğretim elemanı (dekanlığın kapsamı dışında).</summary>
    private async Task<(int FakulteId, int DigerFakulteId, int DigerBolumId, int DigerKullaniciId)> HazirlaAsync(string ek)
    {
        using var db = uygulama.Veritabani();
        var kendi = db.Fakulteler.Single(f => f.Ad == BaslangicVerisi.VarsayilanFakulte);
        var bolum = new Bolum { Ad = $"Diğer Bölüm {ek}" };
        var fakulte = new Fakulte { Ad = $"Diğer Fakülte {ek}", Bolumler = [bolum] };
        var kullanici = new Kullanici { Unvan = "Dr.", Ad = "Diğer", Soyad = "Fakülteli", Eposta = $"diger.{ek}@selcuk.edu.tr", PersonelNo = $"4{ek}",
            Rol = KullaniciRolu.OgretimUyesi, Bolum = bolum, SifreHash = BCrypt.Net.BCrypt.HashPassword("Gecici-1234") };
        db.Fakulteler.Add(fakulte);
        db.Kullanicilar.Add(kullanici);
        await db.SaveChangesAsync();
        return (kendi.Id, fakulte.Id, bolum.Id, kullanici.Id);
    }

    private static async Task<int> IdAsync(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        return (await yanit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task Dekanlik_KendiFakultesindeBolumVeDonemYonetir_FakulteVeTeknikIslerYoneticide()
    {
        var (fakulteId, digerFakulteId, digerBolumId, _) = await HazirlaAsync("101");
        var dekanlik = await Dekanlik();

        // Bölüm: kendi fakültesinde ekler, adını değiştirir, siler; başka fakülteye dokunamaz, bölümü fakülte dışına taşıyamaz
        var yeniId = await IdAsync(await dekanlik.PostAsJsonAsync("/api/tanimlar/bolumler", new BolumKaydi(fakulteId, "Dekanlık Test Bölümü")));
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.PutAsJsonAsync($"/api/tanimlar/bolumler/{yeniId}", new BolumKaydi(fakulteId, "Dekanlık Test Bölümü 2"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PutAsJsonAsync($"/api/tanimlar/bolumler/{yeniId}", new BolumKaydi(digerFakulteId, "Taşınan"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/tanimlar/bolumler", new BolumKaydi(digerFakulteId, "Yabancı Bölüm"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PutAsJsonAsync($"/api/tanimlar/bolumler/{digerBolumId}", new BolumKaydi(digerFakulteId, "Yeni Ad"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.DeleteAsync($"/api/tanimlar/bolumler/{digerBolumId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PutAsJsonAsync($"/api/tanimlar/bolumler/{digerBolumId}/program-ciktilari",
            new List<ProgramCiktisiKaydi> { new(null, "Yabancı program çıktısı") })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.DeleteAsync($"/api/tanimlar/bolumler/{yeniId}")).StatusCode);

        // Akademik dönem: ekler ve siler
        var donemId = await IdAsync(await dekanlik.PostAsJsonAsync("/api/tanimlar/donemler", new DonemKaydi("2031-2032", Donem.Guz)));
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.DeleteAsync($"/api/tanimlar/donemler/{donemId}")).StatusCode);

        // Optik form ve notlandırma kuralları: yetki dekanlıkta (geçersiz içerik doğrulamaya takılır, yetkiye değil); bölüm başkanında yok
        var baskan = await Baskan();
        Assert.Equal(HttpStatusCode.BadRequest, (await dekanlik.PostAsJsonAsync("/api/ayarlar/optik-sablonlar", new OptikSablonKaydi("", null, []))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync("/api/ayarlar/optik-sablonlar", new OptikSablonKaydi("", null, []))).StatusCode);
        var gecersizKural = new KuralSurumuKaydi(DateTime.UtcNow.AddYears(-50), 40, 60, 50, [], null);
        Assert.Equal(HttpStatusCode.BadRequest, (await dekanlik.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler", gecersizKural)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler", gecersizKural)).StatusCode);

        // Teknik işler Sistem Yöneticisinde kalır
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/tanimlar/fakulteler", new FakulteKaydi("Dekanlığın Fakültesi"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync("/api/yonetim/yedekler")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync("/api/yonetim/yapay-zeka/ayarlar")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync("/api/yonetim/kvkk/ogrenciler/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync("/api/yonetim/dersler")).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task Dekanlik_FakultesindeHesapAcarBolumBaskaniAtar_DekanlikRolunuVeBaskaFakulteyiYonetemez()
    {
        var (fakulteId, _, digerBolumId, digerKullaniciId) = await HazirlaAsync("202");
        int bolumId, adminId, kendiId;
        using (var db = uygulama.Veritabani())
        {
            var b = new Bolum { FakulteId = fakulteId, Ad = "Başkansız Bölüm" };
            db.Bolumler.Add(b);
            await db.SaveChangesAsync();
            bolumId = b.Id;
            adminId = db.Kullanicilar.Single(k => k.Eposta == "admin@selcuk.edu.tr").Id;
            kendiId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoDekanlik).Id;
        }
        var dekanlik = await Dekanlik();

        // Liste: fakültenin hesapları; sistem yöneticisi ve başka fakülte görünmez
        var liste = (await dekanlik.GetFromJsonAsync<List<KullaniciSatiri>>("/api/yonetim/kullanicilar"))!;
        Assert.Contains(liste, k => k.Eposta == BaslangicVerisi.DemoBolumBaskani);
        Assert.Contains(liste, k => k.Id == kendiId);
        Assert.DoesNotContain(liste, k => k.Id == adminId || k.Id == digerKullaniciId);

        // Fakültedeki bölüme hesap açar; başka fakültenin bölümüne açamaz, dekanlık hesabı açamaz, yönetici yetkisi veremez
        var eklendi = await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr. Öğr. Üyesi", "Yeni", "Başkan", "yeni.baskan@selcuk.edu.tr", "41001", false, bolumId));
        Assert.Equal(HttpStatusCode.OK, eklendi.StatusCode);
        var yeni = (await eklendi.Content.ReadFromJsonAsync<KullaniciEklendi>())!;
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "Yabancı", "Hesap", "yabanci.hesap@selcuk.edu.tr", "41002", false, digerBolumId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("", "İkinci", "Dekanlık", "ikinci.dekanlik@selcuk.edu.tr", "41003", false, null, "Dekanlik", fakulteId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "Yetkili", "Hesap", "yetkili.hesap@selcuk.edu.tr", "41004", true, bolumId))).StatusCode);

        // Bölüm başkanı atar ve geri alır; dekanlık rolü veremez
        var y = yeni.Kullanici;
        var atama = await dekanlik.PutAsJsonAsync($"/api/yonetim/kullanicilar/{y.Id}",
            new KullaniciGuncelleme(y.Unvan, y.Ad, y.Soyad, y.PersonelNo, false, true, null, "BolumBaskani"));
        Assert.Equal(HttpStatusCode.OK, atama.StatusCode);
        Assert.Equal("BolumBaskani", (await atama.Content.ReadFromJsonAsync<KullaniciSatiri>())!.Rol);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PutAsJsonAsync($"/api/yonetim/kullanicilar/{y.Id}",
            new KullaniciGuncelleme(y.Unvan, y.Ad, y.Soyad, y.PersonelNo, false, true, null, "Dekanlik", fakulteId))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.PutAsJsonAsync($"/api/yonetim/kullanicilar/{y.Id}",
            new KullaniciGuncelleme(y.Unvan, y.Ad, y.Soyad, y.PersonelNo, false, true, null, "OgretimUyesi"))).StatusCode);

        // Şifre sıfırlama: kapsamdaki hesapta geçici şifre üretir; başka fakülte ve sistem yöneticisi bulunamaz
        var sifre = await dekanlik.PostAsync($"/api/yonetim/kullanicilar/{y.Id}/sifre-sifirla", null);
        Assert.Equal(HttpStatusCode.OK, sifre.StatusCode);
        Assert.False(string.IsNullOrEmpty((await sifre.Content.ReadFromJsonAsync<SifreSifirlamaSonucu>())!.GeciciSifre));
        Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.PostAsync($"/api/yonetim/kullanicilar/{digerKullaniciId}/sifre-sifirla", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.PostAsync($"/api/yonetim/kullanicilar/{adminId}/sifre-sifirla", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.PutAsJsonAsync($"/api/yonetim/kullanicilar/{digerKullaniciId}",
            new KullaniciGuncelleme("Dr.", "Diğer", "Fakülteli", "4202", false, true))).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task IslemKayitlari_DekanlikYalnizcaFakultesininKayitlariniGorur()
    {
        var (_, _, _, digerKullaniciId) = await HazirlaAsync("303");
        int mehmetId;
        using (var db = uygulama.Veritabani())
        {
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
            db.IslemKayitlari.Add(new IslemKaydi { KullaniciId = mehmetId, KullaniciAdi = "Mehmet", Kategori = IslemKategorisi.Ders, Islem = "Fakülte içi işlem 303" });
            db.IslemKayitlari.Add(new IslemKaydi { KullaniciId = digerKullaniciId, KullaniciAdi = "Diğer", Kategori = IslemKategorisi.Ders, Islem = "Fakülte dışı işlem 303" });
            db.IslemKayitlari.Add(new IslemKaydi { KullaniciAdi = "Sistem", Kategori = IslemKategorisi.Sistem, Islem = "Yedek alındı 303" });
            await db.SaveChangesAsync();
        }

        var dekanlik = (await (await Dekanlik()).GetFromJsonAsync<IslemKaydiSayfasi>("/api/yonetim/islem-kayitlari?arama=303"))!;
        Assert.Equal(["Fakülte içi işlem 303"], dekanlik.Kayitlar.Select(k => k.Islem));
        var admin = (await (await Admin()).GetFromJsonAsync<IslemKaydiSayfasi>("/api/yonetim/islem-kayitlari?arama=303"))!;
        Assert.Equal(3, admin.Toplam);
        Assert.Equal("Sistem", IslemKayitlariController.KategoriAdi(IslemKategorisi.Sistem));
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Mehmet()).GetAsync("/api/yonetim/islem-kayitlari")).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task BeklenmeyenHata_KoduylaKaydedilir_KullaniciyaTeknikAyrintiGosterilmez()
    {
        var (_, _, _, digerKullaniciId) = await HazirlaAsync("404");
        var mehmet = await Mehmet();

        var yanit = await mehmet.GetAsync("/api/test/hata");
        Assert.Equal(HttpStatusCode.InternalServerError, yanit.StatusCode);
        var govde = await yanit.Content.ReadFromJsonAsync<JsonElement>();
        var kod = govde.GetProperty("hataKodu").GetString()!;
        Assert.StartsWith("H", kod);
        var mesaj = govde.GetProperty("mesaj").GetString()!;
        Assert.Contains(kod, mesaj);
        Assert.DoesNotContain("InvalidOperationException", mesaj);
        Assert.DoesNotContain("   at ", await yanit.Content.ReadAsStringAsync());

        // Yönetici kodla bulur, ayrıntıda teknik bilgi vardır
        var admin = await Admin();
        var sayfa = (await admin.GetFromJsonAsync<HataKaydiSayfasi>($"/api/yonetim/hata-kayitlari?arama={kod}"))!;
        var kayit = Assert.Single(sayfa.Kayitlar);
        Assert.Equal(("GET", "/api/test/hata", 500, "InvalidOperationException"), (kayit.Yontem, kayit.Yol, kayit.DurumKodu, kayit.HataTuru));
        Assert.Contains("Mehmet", kayit.KullaniciAdi);
        var ayrinti = (await admin.GetFromJsonAsync<HataKaydiAyrintisi>($"/api/yonetim/hata-kayitlari/{kayit.Id}"))!;
        Assert.Contains("Test amaçlı hata", ayrinti.Ayrinti);

        // Dekanlık fakültesindeki hesabın hatasını görür, başka fakültenin hatasını görmez
        long digerId;
        using (var db = uygulama.Veritabani())
        {
            var h = new HataKaydi { Yontem = "POST", Yol = "/api/x", KullaniciId = digerKullaniciId, KullaniciAdi = "Diğer", HataTuru = "Exception", Mesaj = "dış" };
            db.HataKayitlari.Add(h);
            await db.SaveChangesAsync();
            digerId = h.Id;
        }
        var dekanlik = await Dekanlik();
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.GetAsync($"/api/yonetim/hata-kayitlari/{kayit.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.GetAsync($"/api/yonetim/hata-kayitlari/{digerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/yonetim/hata-kayitlari/{digerId}")).StatusCode);

        // Öğretim elemanı ve bölüm başkanı hata kayıtlarını göremez
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.GetAsync("/api/yonetim/hata-kayitlari")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Baskan()).GetAsync("/api/yonetim/hata-kayitlari")).StatusCode);
    }
}

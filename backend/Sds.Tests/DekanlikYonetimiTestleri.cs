using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (kullanıcı rolleri): "Dekanlık Yönetimi: dönemleri, bölümleri, bölüm başkanlarını, optik form ve notlandırma kurallarını,
/// raporları, işlem ve hata kayıtlarını yönetir." Dekanlık hesabı bunları yalnızca kendi fakültesinde yapar; fakülte tanımı, yedekleme
/// ve yapay zekâ bağlantısı bilgi işlemdedir.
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
    public async Task Dekanlik_KendiFakultesindeBolumVeDonemYonetir_FakulteVeTeknikIslerBilgiIslemde()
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

        // Teknik işler bilgi işlemde kalır
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/tanimlar/fakulteler", new FakulteKaydi("Dekanlığın Fakültesi"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync("/api/yonetim/yedekler")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync("/api/yonetim/yapay-zeka/ayarlar")).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task Dekanlik_YalnizcaBolumBaskanlariniYonetir_OgretimElemaninaVeBaskaFakulteyeDokunamaz()
    {
        var (fakulteId, _, digerBolumId, digerKullaniciId) = await HazirlaAsync("202");
        int bolumId, adminId, kendiId, mehmetId;
        using (var db = uygulama.Veritabani())
        {
            var b = new Bolum { FakulteId = fakulteId, Ad = "Başkansız Bölüm" };
            db.Bolumler.Add(b);
            await db.SaveChangesAsync();
            bolumId = b.Id;
            adminId = db.Kullanicilar.Single(k => k.Eposta == "admin@selcuk.edu.tr").Id;
            kendiId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoDekanlik).Id;
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
        }
        var dekanlik = await Dekanlik();

        // Liste: yalnızca fakültenin bölüm başkanları
        var liste = (await dekanlik.GetFromJsonAsync<List<KullaniciSatiri>>("/api/yonetim/kullanicilar"))!;
        Assert.Contains(liste, k => k.Eposta == BaslangicVerisi.DemoBolumBaskani);
        Assert.All(liste, k => Assert.Equal("BolumBaskani", k.Rol));

        // Başkansız bölüme başkan hesabı açar; ikinci başkan, başka fakülte, öğretim elemanı ve dekanlık hesabı açamaz
        var eklendi = await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr. Öğr. Üyesi", "Yeni", "Başkan", "yeni.baskan@selcuk.edu.tr", "41001", bolumId));
        Assert.Equal(HttpStatusCode.OK, eklendi.StatusCode);
        var y = (await eklendi.Content.ReadFromJsonAsync<KullaniciEklendi>())!.Kullanici;
        Assert.Equal(("BolumBaskani", bolumId), (y.Rol, y.BolumId!.Value));
        var ikinci = await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "İkinci", "Başkan", "ikinci.baskan@selcuk.edu.tr", "41005", bolumId));
        Assert.Equal(HttpStatusCode.BadRequest, ikinci.StatusCode);
        Assert.Contains("başkanı zaten", await ikinci.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "Yabancı", "Hesap", "yabanci.hesap@selcuk.edu.tr", "41002", digerBolumId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("", "İkinci", "Dekanlık", "ikinci.dekanlik@selcuk.edu.tr", "41003", null, "Dekanlik", fakulteId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "Öğretim", "Elemanı", "ogretim.elemani@selcuk.edu.tr", "41004", bolumId, "OgretimUyesi"))).StatusCode);

        // Şifre sıfırlama ve düzenleme: yalnızca kendi fakültesinin bölüm başkanları
        var sifre = await dekanlik.PostAsync($"/api/yonetim/kullanicilar/{y.Id}/sifre-sifirla", null);
        Assert.Equal(HttpStatusCode.OK, sifre.StatusCode);
        Assert.False(string.IsNullOrEmpty((await sifre.Content.ReadFromJsonAsync<SifreSifirlamaSonucu>())!.GeciciSifre));
        foreach (var id in new[] { mehmetId, digerKullaniciId, adminId, kendiId })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.PostAsync($"/api/yonetim/kullanicilar/{id}/sifre-sifirla", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.PutAsJsonAsync($"/api/yonetim/kullanicilar/{id}",
                new KullaniciGuncelleme("Dr.", "Ad", "Soyad", "4202", false))).StatusCode);
        }
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task Dekanlik_BaskanligiBolumunOgretimElemaninaDevreder_EskiBaskaninYetkisiHemenBiter()
    {
        var (_, _, digerBolumId, digerKullaniciId) = await HazirlaAsync("505");
        int bolumId, baskanId, elifId, mehmetId;
        using (var db = uygulama.Veritabani())
        {
            var b = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani);
            (bolumId, baskanId) = (b.BolumId!.Value, b.Id);
            elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
        }
        var dekanlik = await Dekanlik();
        var eskiBaskan = await Baskan();

        var bolum = (await dekanlik.GetFromJsonAsync<List<BolumBaskaniBilgisi>>("/api/yonetim/bolum-baskanlari"))!.Single(x => x.BolumId == bolumId);
        Assert.Equal(baskanId, bolum.Baskan!.Id);
        Assert.Contains(bolum.Adaylar, a => a.Id == elifId);

        // Yalnızca dekanlık atar; başka fakültenin bölümü ve başka bölümün kişisi reddedilir
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Admin()).PutAsJsonAsync($"/api/yonetim/bolumler/{bolumId}/baskan", new BaskanAtama(elifId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await eskiBaskan.PutAsJsonAsync($"/api/yonetim/bolumler/{bolumId}/baskan", new BaskanAtama(elifId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.PutAsJsonAsync($"/api/yonetim/bolumler/{digerBolumId}/baskan", new BaskanAtama(digerKullaniciId))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await dekanlik.PutAsJsonAsync($"/api/yonetim/bolumler/{bolumId}/baskan", new BaskanAtama(digerKullaniciId))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await dekanlik.PutAsJsonAsync($"/api/yonetim/bolumler/{bolumId}/baskan", new BaskanAtama(elifId))).StatusCode);
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal(KullaniciRolu.BolumBaskani, db.Kullanicilar.Single(k => k.Id == elifId).Rol);
            Assert.Equal(KullaniciRolu.OgretimUyesi, db.Kullanicilar.Single(k => k.Id == baskanId).Rol);
            Assert.Contains(db.IslemKayitlari.ToList(), k => k.Islem == "Bölüm başkanı değiştirildi" && k.Yeni!.Contains("Elif"));
        }
        // Eski başkanın açık oturumu artık hiçbir hesaba ulaşamaz
        Assert.Empty((await eskiBaskan.GetFromJsonAsync<List<KullaniciSatiri>>("/api/yonetim/kullanicilar"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await eskiBaskan.PostAsync($"/api/yonetim/kullanicilar/{mehmetId}/sifre-sifirla", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await eskiBaskan.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Dr.", "Geç", "Kalan", "gec.kalan@selcuk.edu.tr", "41009"))).StatusCode);

        // Geri devredilir (diğer testler demo başkanı kullanır)
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.PutAsJsonAsync($"/api/yonetim/bolumler/{bolumId}/baskan", new BaskanAtama(baskanId))).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task IslemKayitlari_DekanlikFakultesini_BilgiIslemYalnizcaSistemKayitlariniGorur()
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
        Assert.Equal(["Yedek alındı 303"], admin.Kayitlar.Select(k => k.Islem)); // bilgi işlem ders, sınav ve not kayıtlarını görmez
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

        // Bilgi işlem kodla bulur, ayrıntıda teknik bilgi vardır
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

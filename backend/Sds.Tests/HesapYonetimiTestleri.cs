using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (bölüm başkanlığı): "Kurumsal kimlik servisi yoksa hesap ve şifre sıfırlamayı yönetir." Kurallar: her kullanıcı yalnızca
/// yetkili olduğu bölüme erişir; kimlik servisi yoksa kullanıcı tanımlama ve şifre sıfırlama sistemin kendi arayüzünden yapılır.
/// </summary>
public class HesapYonetimiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    [Trait("Kabul", "K1")]
    public async Task BolumBaskani_KendiBolumununHesaplariniVeSifreleriniYonetir_BaskaBolumeDokunamaz()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var mehmetIstemci = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        int bolumId, mehmetId, digerId, adminId, baskanId;
        using (var db = uygulama.Veritabani())
        {
            var b = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani);
            (baskanId, bolumId) = (b.Id, b.BolumId!.Value);
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
            adminId = db.Kullanicilar.Single(k => k.Eposta == "admin@selcuk.edu.tr").Id;
            var digerBolum = new Bolum { FakulteId = db.Bolumler.Single(x => x.Id == bolumId).FakulteId, Ad = "Hesap Test Bölümü" };
            var diger = new Kullanici { Unvan = "Dr.", Ad = "Başka", Soyad = "Bölümlü", Eposta = "baska.bolumlu@selcuk.edu.tr", PersonelNo = "39001",
                Rol = KullaniciRolu.OgretimUyesi, Bolum = digerBolum, SifreHash = BCrypt.Net.BCrypt.HashPassword("Gecici-1234") };
            db.Kullanicilar.Add(diger);
            await db.SaveChangesAsync();
            digerId = diger.Id;
        }

        // Liste: yalnızca kendi bölümü (sistem yöneticisi, dekanlık ve başka bölüm görünmez)
        var liste = (await baskan.GetFromJsonAsync<List<KullaniciSatiri>>("/api/yonetim/kullanicilar"))!;
        Assert.All(liste, k => Assert.Equal(bolumId, k.BolumId));
        Assert.Contains(liste, k => k.Id == mehmetId);
        Assert.DoesNotContain(liste, k => k.Id == digerId || k.Id == adminId || k.Rol == "Dekanlik");

        // Hesap açma: kendi bölümüne öğretim elemanı; rol, yönetici yetkisi veya başka bölüm verilemez
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Arş. Gör.", "Yeni", "Kişi", "yeni.kisi@selcuk.edu.tr", "39002", false, digerId))).StatusCode);
        int baskaBolumId;
        using (var db = uygulama.Veritabani()) baskaBolumId = db.Kullanicilar.Single(k => k.Id == digerId).BolumId!.Value;
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Arş. Gör.", "Yeni", "Kişi", "yeni.kisi@selcuk.edu.tr", "39002", false, baskaBolumId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Arş. Gör.", "Yeni", "Kişi", "yeni.kisi@selcuk.edu.tr", "39002", true))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar",
            new KullaniciKaydi("Arş. Gör.", "Yeni", "Kişi", "yeni.kisi@selcuk.edu.tr", "39002", false, null, "BolumBaskani"))).StatusCode);
        var ekle = await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar", new KullaniciKaydi("Arş. Gör.", "Yeni", "Kişi", "yeni.kisi@selcuk.edu.tr", "39002", false));
        Assert.True(ekle.IsSuccessStatusCode, await ekle.Content.ReadAsStringAsync());
        var eklenen = (await ekle.Content.ReadFromJsonAsync<KullaniciEklendi>())!;
        Assert.Equal(("OgretimUyesi", bolumId, false, true), (eklenen.Kullanici.Rol, eklenen.Kullanici.BolumId!.Value, eklenen.Kullanici.YoneticiYetkisi, eklenen.Kullanici.SifreDegistirmeli));
        var ilkGiris = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("yeni.kisi@selcuk.edu.tr", eklenen.GeciciSifre));
        Assert.True((await ilkGiris.Content.ReadFromJsonAsync<OturumYaniti>())!.Kullanici.SifreDegistirmeli);

        // Güncelleme: kendi bölümündeki hesap düzenlenir/pasif yapılır; başka bölüm 404, bölüm değiştirme ve rol verme 403
        var m = liste.Single(k => k.Id == mehmetId);
        Assert.True((await baskan.PutAsJsonAsync($"/api/yonetim/kullanicilar/{mehmetId}", new KullaniciGuncelleme("Doç. Dr.", m.Ad, m.Soyad, m.PersonelNo, false, true))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PutAsJsonAsync($"/api/yonetim/kullanicilar/{digerId}", new KullaniciGuncelleme("Dr.", "Başka", "Bölümlü", "39001", false, false))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PutAsJsonAsync($"/api/yonetim/kullanicilar/{mehmetId}", new KullaniciGuncelleme("Doç. Dr.", m.Ad, m.Soyad, m.PersonelNo, false, true, baskaBolumId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PutAsJsonAsync($"/api/yonetim/kullanicilar/{mehmetId}", new KullaniciGuncelleme("Doç. Dr.", m.Ad, m.Soyad, m.PersonelNo, false, true, null, "BolumBaskani"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PutAsJsonAsync($"/api/yonetim/kullanicilar/{mehmetId}", new KullaniciGuncelleme("Doç. Dr.", m.Ad, m.Soyad, m.PersonelNo, true, true))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PutAsJsonAsync($"/api/yonetim/kullanicilar/{baskanId}", new KullaniciGuncelleme("Prof. Dr.", "Ahmet", "Arslan", "20101", false, false))).StatusCode);
        using (var db = uygulama.Veritabani()) Assert.Equal("Doç. Dr.", db.Kullanicilar.Single(k => k.Id == mehmetId).Unvan);

        // Şifre talepleri: bölüm başkanı yalnızca kendi bölümünün taleplerini görür ve işler
        var anonim = uygulama.CreateClient();
        await anonim.PostAsJsonAsync("/api/auth/sifremi-unuttum", new SifremiUnuttumIstegi("mehmet.kaya@selcuk.edu.tr"));
        await anonim.PostAsJsonAsync("/api/auth/sifremi-unuttum", new SifremiUnuttumIstegi("baska.bolumlu@selcuk.edu.tr"));
        var talepler = (await baskan.GetFromJsonAsync<List<SifreTalebiSatiri>>("/api/yonetim/sifre-talepleri"))!;
        Assert.Equal(["mehmet.kaya@selcuk.edu.tr"], talepler.Select(t => t.Eposta).ToList());
        Assert.Equal(1, await baskan.GetFromJsonAsync<int>("/api/yonetim/sifre-talepleri/bekleyen-sayisi"));
        int digerTalep;
        using (var db = uygulama.Veritabani()) digerTalep = db.SifreSifirlamaTalepleri.Single(t => t.KullaniciId == digerId).Id;
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PostAsync($"/api/yonetim/sifre-talepleri/{digerTalep}/onayla", null)).StatusCode);
        var onay = (await (await baskan.PostAsync($"/api/yonetim/sifre-talepleri/{talepler[0].Id}/onayla", null)).Content.ReadFromJsonAsync<SifreSifirlandi>())!;
        Assert.True((await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("mehmet.kaya@selcuk.edu.tr", onay.GeciciSifre))).IsSuccessStatusCode);

        // Doğrudan şifre sıfırlama (talep beklemeden): kendi bölümü olur; başka bölüm ve sistem yöneticisi 404, kendisi 400
        var sifirla = (await (await baskan.PostAsync($"/api/yonetim/kullanicilar/{eklenen.Kullanici.Id}/sifre-sifirla", null)).Content.ReadFromJsonAsync<SifreSifirlamaSonucu>())!;
        Assert.NotEqual(eklenen.GeciciSifre, sifirla.GeciciSifre);
        Assert.Equal(HttpStatusCode.Unauthorized, (await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("yeni.kisi@selcuk.edu.tr", eklenen.GeciciSifre))).StatusCode);
        Assert.True((await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("yeni.kisi@selcuk.edu.tr", sifirla.GeciciSifre))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PostAsync($"/api/yonetim/kullanicilar/{digerId}/sifre-sifirla", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PostAsync($"/api/yonetim/kullanicilar/{adminId}/sifre-sifirla", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsync($"/api/yonetim/kullanicilar/{baskanId}/sifre-sifirla", null)).StatusCode);
        using (var db = uygulama.Veritabani())
        {
            var islemler = db.IslemKayitlari.AsNoTracking().Where(k => k.KullaniciId == baskanId).Select(k => k.Islem).ToList();
            Assert.Contains("Kullanıcı eklendi", islemler);
            Assert.Contains("Şifre sıfırlandı", islemler);
            Assert.Contains("Şifre sıfırlama talebi onaylandı", islemler);
            Assert.DoesNotContain(db.IslemKayitlari.AsNoTracking().Select(k => k.Ayrinti ?? "").ToList(), a => a.Contains(sifirla.GeciciSifre));
        }

        // Yönetimin geri kalanı bölüm başkanına kapalı; öğretim elemanı hesap yönetemez
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync("/api/yonetim/dersler")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync("/api/yonetim/islem-kayitlari")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmetIstemci.GetAsync("/api/yonetim/kullanicilar")).StatusCode);

        // Yönetici tüm hesapları görmeye devam eder
        var admin = await uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
        Assert.Contains((await admin.GetFromJsonAsync<List<KullaniciSatiri>>("/api/yonetim/kullanicilar"))!, k => k.Id == digerId);
    }
}

using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge: "Sistem ilk olarak Teknoloji Fakültesi için kurulsa da çok fakülteli kullanıma uygun tasarlanır." Notlandırma kuralları ve
/// optik şablonlar ortak olabilir veya bir fakülteye özel tanımlanabilir; dekanlık yalnızca kendi fakültesininkini yönetir, ders
/// fakültesinin kuralını (yoksa ortağı) kullanır.
/// </summary>
public class FakulteKapsamiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    [Trait("Kabul", "K1")]
    public async Task FakulteyeOzelKuralVeSablon_DekanlikKendiFakultesindeYonetir_DigerFakulteOrtakKullanir()
    {
        int teknoloji, muhendislik, teknolojiDersi, muhendislikDersi;
        using (var db = uygulama.Veritabani())
        {
            teknoloji = db.Fakulteler.Single(f => f.Ad == BaslangicVerisi.VarsayilanFakulte).Id;
            var bolum = new Bolum { Ad = "Makine Mühendisliği" };
            var fak = new Fakulte { Ad = "Mühendislik Fakültesi", Bolumler = [bolum] };
            var ders = new Ders { Kod = "5550001", Ad = "Statik", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 1, Bolum = bolum };
            db.Fakulteler.Add(fak);
            db.Dersler.Add(ders);
            await db.SaveChangesAsync();
            muhendislik = fak.Id;
            muhendislikDersi = ders.Id;
            teknolojiDersi = db.Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        }
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var admin = await uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");

        // Dekanlık kendi fakültesine kural sürümü oluşturur (fakülte belirtmese de kendi fakültesi); başka fakülteye oluşturamaz
        var harfler = (await dekanlik.GetFromJsonAsync<NotlandirmaBilgisi>("/api/ayarlar/notlandirma"))!.Harfler;
        var kayit = new KuralSurumuKaydi(DateTime.UtcNow.Date, 40, 60, 45, harfler, "Fakülte kurulu kararı ile final alt sınırı 45");
        var yanit = await dekanlik.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler", kayit);
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var surum = (await yanit.Content.ReadFromJsonAsync<KuralSurumuBilgisi>())!;
        Assert.Equal((teknoloji, 45), (surum.FakulteId!.Value, surum.FinalAltSiniri));
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler", kayit with { FakulteId = muhendislik })).StatusCode);

        // Kapsama göre listelenir: fakülte sürümleri ortak listede görünmez
        Assert.Contains((await dekanlik.GetFromJsonAsync<List<KuralSurumuBilgisi>>($"/api/ayarlar/notlandirma/surumler?fakulteId={teknoloji}"))!, s => s.Id == surum.Id);
        var ortak = (await dekanlik.GetFromJsonAsync<List<KuralSurumuBilgisi>>("/api/ayarlar/notlandirma/surumler"))!;
        Assert.DoesNotContain(ortak, s => s.Id == surum.Id);
        Assert.All(ortak, s => Assert.Null(s.FakulteId));

        // Teknoloji dersi kendi fakültesinin sürümüyle, Mühendislik dersi ortak sürümle değerlendirilir
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal(45, (await KuralServisi.DersIcinAsync(db, await db.Dersler.SingleAsync(d => d.Id == teknolojiDersi))).FinalAltSiniri);
            Assert.Equal(30, (await KuralServisi.DersIcinAsync(db, await db.Dersler.SingleAsync(d => d.Id == muhendislikDersi))).FinalAltSiniri);
        }

        // Dekanlık ortak sürümü silemez; kendi (gelecekteki olmayan, yürürlükteki) sürümü de yürürlükte olduğu için silinemez
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.DeleteAsync($"/api/ayarlar/notlandirma/surumler/{ortak[^1].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await dekanlik.DeleteAsync($"/api/ayarlar/notlandirma/surumler/{surum.Id}")).StatusCode);

        // Optik şablon: ortak şablonu dekanlık düzenleyemez, kendi fakültesine şablon ekler ve fakülte varsayılanı yapar
        var sablonlar = (await dekanlik.GetFromJsonAsync<List<OptikSablonBilgisi>>("/api/ayarlar/optik-sablonlar"))!;
        var ortakSablon = sablonlar.First(s => s.Varsayilan && s.FakulteId == null);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PutAsJsonAsync($"/api/ayarlar/optik-sablonlar/{ortakSablon.Id}",
            new OptikSablonKaydi(ortakSablon.Ad, null, ortakSablon.Alanlar))).StatusCode);
        var ekle = await dekanlik.PostAsJsonAsync("/api/ayarlar/optik-sablonlar", new OptikSablonKaydi("Teknoloji Formu", null, ortakSablon.Alanlar));
        Assert.True(ekle.IsSuccessStatusCode, await ekle.Content.ReadAsStringAsync());
        var fakulteSablonu = (await ekle.Content.ReadFromJsonAsync<OptikSablonBilgisi>())!;
        Assert.Equal((teknoloji, false), (fakulteSablonu.FakulteId!.Value, fakulteSablonu.Varsayilan));
        (await dekanlik.PostAsync($"/api/ayarlar/optik-sablonlar/{fakulteSablonu.Id}/varsayilan", null)).EnsureSuccessStatusCode();

        using (var db = uygulama.Veritabani())
        {
            // Ortak varsayılan bozulmaz; Teknoloji dersine fakülte varsayılanı, Mühendislik dersine ortak varsayılan gelir
            Assert.True(db.OptikSablonlari.Single(s => s.Id == ortakSablon.Id).Varsayilan);
            Assert.Equal(fakulteSablonu.Id, (await OptikSablonlarController.SablonGetir(db, null, teknoloji))!.Id);
            Assert.Equal(ortakSablon.Id, (await OptikSablonlarController.SablonGetir(db, null, muhendislik))!.Id);
            Assert.Null(await OptikSablonlarController.SablonGetir(db, fakulteSablonu.Id, muhendislik)); // başka fakültenin şablonu seçilemez
        }

        // Bilgi işlem fakültenin kural ve şablonlarına karışamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/ayarlar/optik-sablonlar", new OptikSablonKaydi("X", null, ortakSablon.Alanlar, muhendislik))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler", kayit with { FakulteId = muhendislik })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"/api/ayarlar/optik-sablonlar/{fakulteSablonu.Id}")).StatusCode);
        using (var db = uygulama.Veritabani())
        {
            db.OptikSablonlari.Add(new OptikSablon { Ad = "Mühendislik Formu", FakulteId = muhendislik });
            await db.SaveChangesAsync();
        }
        // Teknoloji kullanıcısı Mühendislik şablonunu görmez
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        var mehmetinListesi = (await mehmet.GetFromJsonAsync<List<OptikSablonBilgisi>>("/api/ayarlar/optik-sablonlar"))!;
        Assert.Contains(mehmetinListesi, s => s.Id == fakulteSablonu.Id);
        Assert.DoesNotContain(mehmetinListesi, s => s.Ad == "Mühendislik Formu");
    }
}

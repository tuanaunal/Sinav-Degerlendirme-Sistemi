using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (bölüm başkanlığı): "Derslere bir veya birden fazla öğretim elemanı atar." Kurallar: her kullanıcı yalnızca yetkili olduğu
/// ders ve bölümlere erişir; arşivdeki dönemler değiştirilemez; yardımcı atamaları denetim kaydına yazılır.
/// </summary>
public class EkipAtamaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    [Trait("Kabul", "K1")]
    [Trait("Kabul", "K2")]
    public async Task BolumBaskani_KendiBolumununDersineEgitmenAtar_DigerleriAtayamaz()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        int dersId, elifId, mehmetId, dekanlikId, digerDers, arsivDers;
        using (var db = uygulama.Veritabani())
        {
            dersId = db.Dersler.Single(d => d.Kod == "3301104").Id; // Elif'in dersi, bölüm başkanının bölümünde
            elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
            dekanlikId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoDekanlik).Id;
            var bolum = db.Dersler.Single(d => d.Id == dersId).BolumId;
            var fakulte = db.Bolumler.Single(b => b.Id == bolum).FakulteId;
            var digerBolum = new Bolum { FakulteId = fakulte, Ad = "Ekip Test Bölümü" };
            var d1 = new Ders { Kod = "EKP101", Ad = "Başka Bölüm Dersi", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 1, Bolum = digerBolum };
            d1.Egitmenler.Add(new DersEgitmen { KullaniciId = mehmetId });
            db.AkademikDonemler.Add(new AkademikDonem { AkademikYil = "2019-2020", Donem = Donem.Guz, Durum = DonemDurumu.Arsiv });
            var d2 = new Ders { Kod = "EKP102", Ad = "Arşiv Dersi", AkademikYil = "2019-2020", Donem = Donem.Guz, Sinif = 1, BolumId = bolum };
            d2.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
            db.Dersler.AddRange(d1, d2);
            await db.SaveChangesAsync();
            (digerDers, arsivDers) = (d1.Id, d2.Id);
        }

        // Bölüm başkanı ekibi ve adayları görür; kendi bölümünün öğretim elemanları önce gelir
        var ekip = (await baskan.GetFromJsonAsync<DersEkibi>($"/api/birim/dersler/{dersId}/ekip"))!;
        Assert.True(ekip.Duzenleyebilir);
        Assert.Equal([(elifId, "Sorumlu")], ekip.Ekip.Select(e => (e.Id, e.Gorev)).ToList());
        Assert.Contains(ekip.Adaylar, a => a.Id == mehmetId && a.KendiBolumu);
        Assert.Contains(ekip.Adaylar, a => a.Id == dekanlikId && !a.KendiBolumu); // dekan da ders verebilir

        // Mehmet'i ekler ve sorumlu yapar; Elif yardımcı olur; Mehmet dersi panosunda görür
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/dersler/{dersId}")).StatusCode);
        var ata = await baskan.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([elifId, mehmetId], mehmetId));
        Assert.True(ata.IsSuccessStatusCode, await ata.Content.ReadAsStringAsync());
        using (var db = uygulama.Veritabani())
        {
            var gorevler = db.DersEgitmenleri.Where(e => e.DersId == dersId).ToDictionary(e => e.KullaniciId, e => e.Gorev);
            Assert.Equal((EgitmenGorevi.Sorumlu, EgitmenGorevi.Yardimci), (gorevler[mehmetId], gorevler[elifId]));
            var kayit = db.IslemKayitlari.AsNoTracking().Where(k => k.DersId == dersId).OrderBy(k => k.Id).Last();
            Assert.Equal("Eğitmen ataması değiştirildi (bölüm başkanı)", kayit.Islem);
            Assert.Contains("Sorumlu: Dr. Öğr. Üyesi Mehmet Kaya", kayit.Ayrinti);
        }
        Assert.True((await mehmet.GetAsync($"/api/dersler/{dersId}")).IsSuccessStatusCode);

        // Geçersiz istekler: boş liste, öğretim elemanı olmayan kişi, ekipte olmayan sorumlu
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([]))).StatusCode);
        var adminId = uygulama.Veritabani().Kullanicilar.Single(k => k.Eposta == "admin@selcuk.edu.tr").Id; // sistem yöneticisi ders vermez
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([adminId]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([elifId], mehmetId))).StatusCode);

        // Yetki: dekanlık görür ama atayamaz; öğretim elemanı birim uç noktasına erişemez; başka bölümün dersi görünmez
        var dk = (await dekanlik.GetFromJsonAsync<DersEkibi>($"/api/birim/dersler/{dersId}/ekip"))!;
        Assert.False(dk.Duzenleyebilir);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([elifId]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await elif.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([elifId]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync($"/api/birim/dersler/{digerDers}/ekip")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PutAsJsonAsync($"/api/birim/dersler/{digerDers}/ekip", new EgitmenAtama([elifId]))).StatusCode);

        // Arşivdeki dersin ekibi değiştirilemez
        Assert.NotNull((await baskan.GetFromJsonAsync<DersEkibi>($"/api/birim/dersler/{arsivDers}/ekip"))!.Engel);
        Assert.Equal(HttpStatusCode.Conflict, (await baskan.PutAsJsonAsync($"/api/birim/dersler/{arsivDers}/ekip", new EgitmenAtama([mehmetId]))).StatusCode);

        // Eski hâline döndürülür: yalnızca Elif (sorumlu)
        Assert.True((await baskan.PutAsJsonAsync($"/api/birim/dersler/{dersId}/ekip", new EgitmenAtama([elifId]))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/dersler/{dersId}")).StatusCode);
    }
}

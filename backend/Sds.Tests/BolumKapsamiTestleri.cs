using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Notlandırma kuralları ve optik form şablonları derslerle ilgilidir; bölüm başkanı kendi bölümü için belirler. Ders, bölümünün
/// kuralını, yoksa fakültesinin (kuralları dekanlığın belirlediği dönemden kalan), o da yoksa ortak kuralı kullanır. Bir bölümün
/// değişikliği başka bölümü etkilemez; dekanlık ve bilgi işlem değişiklik yapamaz.
/// </summary>
public class BolumKapsamiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string KuralYolu = "/api/ayarlar/notlandirma/surumler";
    private const string SablonYolu = "/api/ayarlar/optik-sablonlar";

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task KuralVeSablon_BolumBaskaniKendiBolumundeYonetir_DigerBolumVeDekanlikEtkilenmez()
    {
        int fakulte, bolum, digerBolum, ders, digerDers;
        using (var db = uygulama.Veritabani())
        {
            var b = db.Kullanicilar.Include(k => k.Bolum).Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).Bolum!;
            (bolum, fakulte) = (b.Id, b.FakulteId);
            var diger = new Bolum { Ad = "Makine Mühendisliği", FakulteId = fakulte }; // aynı fakültenin başka bölümü
            var d = new Ders { Kod = "5550001", Ad = "Statik", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 1, Bolum = diger };
            // Mehmet bu bölümün dersini de verir
            d.Egitmenler.Add(new DersEgitmen { KullaniciId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id });
            db.Dersler.Add(d);
            await db.SaveChangesAsync();
            (digerBolum, digerDers) = (diger.Id, d.Id);
            ders = db.Dersler.First(x => x.Kod == "3301751" && x.AkademikYil == "2026-2027" && x.BolumId == bolum).Id;
        }
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var admin = await uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

        // Kural: bölüm başkanı kendi bölümüne oluşturur (bölüm belirtmese de), başka bölüme oluşturamaz
        var harfler = (await baskan.GetFromJsonAsync<NotlandirmaBilgisi>("/api/ayarlar/notlandirma"))!.Harfler;
        var kayit = new KuralSurumuKaydi(DateTime.UtcNow.Date, 40, 60, 45, harfler, "Bölüm kurulu kararı ile final alt sınırı 45");
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync(KuralYolu, kayit with { BolumId = digerBolum })).StatusCode);
        var yanit = await baskan.PostAsJsonAsync(KuralYolu, kayit);
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var surum = (await yanit.Content.ReadFromJsonAsync<KuralSurumuBilgisi>())!;
        Assert.Equal((bolum, fakulte, 45), (surum.BolumId!.Value, surum.FakulteId!.Value, surum.FinalAltSiniri));

        // Kapsama göre listelenir: bölüm sürümü ortak, fakülte ve diğer bölüm listesinde görünmez
        async Task<List<KuralSurumuBilgisi>> Liste(string s) => (await baskan.GetFromJsonAsync<List<KuralSurumuBilgisi>>(KuralYolu + s))!;
        Assert.Equal(surum.Id, Assert.Single(await Liste($"?bolumId={bolum}")).Id);
        Assert.Empty(await Liste($"?bolumId={digerBolum}"));
        Assert.Empty(await Liste($"?fakulteId={fakulte}"));
        var ortak = await Liste("");
        Assert.All(ortak, s => Assert.Null(s.BolumId));

        // Aynı fakültenin diğer bölümü etkilenmez; önceki uygulamadan kalan fakülte sürümü yalnızca kendi sürümü olmayan bölümde geçerlidir
        async Task<int> AltSinir(int dersId)
        {
            using var db = uygulama.Veritabani();
            return (await KuralServisi.DersIcinAsync(db, await db.Dersler.SingleAsync(d => d.Id == dersId))).FinalAltSiniri;
        }
        Assert.Equal((45, 30), (await AltSinir(ders), await AltSinir(digerDers)));
        using (var db = uygulama.Veritabani())
        {
            db.KuralSurumleri.Add(new KuralSurumu
            {
                SurumNo = 90, FakulteId = fakulte, YururlukTarihi = DateTime.UtcNow.Date, FinalAltSiniri = 38,
                YururlukAkademikYil = AkademikTakvim.AkademikYil(DateTime.UtcNow), YururlukDonem = AkademikTakvim.Donem(DateTime.UtcNow),
            });
            await db.SaveChangesAsync();
        }
        Assert.Equal((45, 38), (await AltSinir(ders), await AltSinir(digerDers)));

        // Ortak ve fakülte sürümü silinemez; yürürlükteki bölüm sürümü de silinemez
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.DeleteAsync($"{KuralYolu}/{ortak[^1].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.DeleteAsync($"{KuralYolu}/{(await Liste($"?fakulteId={fakulte}")).Single().Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.DeleteAsync($"{KuralYolu}/{surum.Id}")).StatusCode);

        // Şablon: ortak şablon düzenlenemez; bölüme eklenir ve bölüm varsayılanı yapılır
        async Task<List<OptikSablonBilgisi>> Sablonlar(HttpClient c, int? dersId = null) =>
            (await c.GetFromJsonAsync<List<OptikSablonBilgisi>>(SablonYolu + (dersId is null ? "" : $"?dersId={dersId}")))!;
        var ortakSablon = (await Sablonlar(baskan)).Single(s => s.Varsayilan);
        Assert.Null(ortakSablon.BolumId);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PutAsJsonAsync($"{SablonYolu}/{ortakSablon.Id}", new OptikSablonKaydi("Y", null, ortakSablon.Alanlar))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync(SablonYolu, new OptikSablonKaydi("X", null, ortakSablon.Alanlar, digerBolum))).StatusCode);
        var ekle = await baskan.PostAsJsonAsync(SablonYolu, new OptikSablonKaydi("Bölüm Formu", null, ortakSablon.Alanlar));
        Assert.True(ekle.IsSuccessStatusCode, await ekle.Content.ReadAsStringAsync());
        var bolumSablonu = (await ekle.Content.ReadFromJsonAsync<OptikSablonBilgisi>())!;
        Assert.Equal((bolum, false), (bolumSablonu.BolumId!.Value, bolumSablonu.Varsayilan));
        (await baskan.PostAsync($"{SablonYolu}/{bolumSablonu.Id}/varsayilan", null)).EnsureSuccessStatusCode();
        int digerSablon;
        using (var db = uygulama.Veritabani())
        {
            // Farklı bölüm aynı adı kullanabilir
            var s = db.OptikSablonlari.Add(new OptikSablon { Ad = "Bölüm Formu", BolumId = digerBolum, FakulteId = fakulte }).Entity;
            await db.SaveChangesAsync();
            digerSablon = s.Id;
            Assert.True(db.OptikSablonlari.Single(x => x.Id == ortakSablon.Id).Varsayilan);
            Assert.Equal(bolumSablonu.Id, (await OptikSablonlarController.SablonGetir(db, null, bolum, fakulte))!.Id);
            Assert.Equal(ortakSablon.Id, (await OptikSablonlarController.SablonGetir(db, null, digerBolum, fakulte))!.Id);
            Assert.Null(await OptikSablonlarController.SablonGetir(db, bolumSablonu.Id, digerBolum, fakulte)); // başka bölümün şablonu seçilemez
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.DeleteAsync($"{SablonYolu}/{digerSablon}")).StatusCode);

        // Öğretim elemanı sınav girişinde dersin bölümünün şablonlarını görür; erişemediği dersin numarası kendi bölümüne döner
        Assert.Contains(await Sablonlar(mehmet), s => s.Id == bolumSablonu.Id);
        Assert.DoesNotContain(await Sablonlar(mehmet), s => s.Id == digerSablon);
        var digerDerste = await Sablonlar(mehmet, digerDers);
        Assert.Contains(digerDerste, s => s.Id == digerSablon);
        Assert.DoesNotContain(digerDerste, s => s.Id == bolumSablonu.Id);
        Assert.DoesNotContain(await Sablonlar(baskan, digerDers), s => s.Id == digerSablon);

        // Dekanlık ve bilgi işlem kural ve şablonları değiştiremez
        foreach (var c in new[] { dekanlik, admin, mehmet })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync(KuralYolu, kayit)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.DeleteAsync($"{KuralYolu}/{surum.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync(SablonYolu, new OptikSablonKaydi("X", null, ortakSablon.Alanlar))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync($"{SablonYolu}/{bolumSablonu.Id}", new OptikSablonKaydi("X", null, ortakSablon.Alanlar))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync($"{SablonYolu}/{bolumSablonu.Id}/varsayilan", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.DeleteAsync($"{SablonYolu}/{bolumSablonu.Id}")).StatusCode);
        }
    }
}

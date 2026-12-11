using System.Net;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge: "Merkezi kural değişiklikleri yürürlük tarihi ve dönem belirtilerek sürümlenir; kesinleşmiş geçmiş sonuçlar
/// kendiliğinden değişmez." Her ders kendi döneminde yürürlükte olan sürümle değerlendirilir.
/// </summary>
public class KuralSurumTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Yol = "/api/ayarlar/notlandirma/surumler";

    [Fact]
    [Trait("Kabul", "K7")]
    public async Task YeniSurum_YalnizcaYururlukDonemindenItibarenUygulanir_GecmisDonemlerEskiKurallaKalir()
    {
        var admin = await uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var ilk = Assert.Single((await admin.GetFromJsonAsync<List<KuralSurumuBilgisi>>(Yol))!);
        Assert.Equal((1, "Yururlukte", false), (ilk.SurumNo, ilk.Durum, ilk.Silinebilir));
        Assert.True(ilk.DersSayisi > 0);

        // Gelecek dönem için: 30/70, final alt sınırı 40, AA 90'dan başlar
        var harfler = ilk.Harfler.Select(h => h.Harf switch
        {
            "AA" => h with { AltSinir = 90 },
            "BA" => h with { UstSinir = 89 },
            _ => h,
        }).ToList();
        var gelecek = DateTime.UtcNow.AddYears(1);

        // Geriye dönük, gerekçesiz, toplamı %100 olmayan veya boşluklu aralıklı sürüm reddedilir
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Yol, new KuralSurumuKaydi(DateTime.UtcNow.AddYears(-2), 30, 70, 40, harfler, "Senato kararı"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Yol, new KuralSurumuKaydi(gelecek, 30, 70, 40, harfler, ""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Yol, new KuralSurumuKaydi(gelecek, 30, 60, 40, harfler, "Senato kararı"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Yol, new KuralSurumuKaydi(gelecek, 30, 70, 40, ilk.Harfler.Select(h => h.Harf == "AA" ? h with { AltSinir = 90 } : h).ToList(), "Senato kararı"))).StatusCode);
        // Yönetici olmayan sürüm oluşturamaz
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.PostAsJsonAsync(Yol, new KuralSurumuKaydi(gelecek, 30, 70, 40, harfler, "Senato kararı"))).StatusCode);

        var yanit = await admin.PostAsJsonAsync(Yol, new KuralSurumuKaydi(gelecek, 30, 70, 40, harfler, "Senato kararı 2026/45"));
        yanit.EnsureSuccessStatusCode();
        var ikinci = (await yanit.Content.ReadFromJsonAsync<KuralSurumuBilgisi>())!;
        Assert.Equal((2, "Gelecek", true, 0), (ikinci.SurumNo, ikinci.Durum, ikinci.Silinebilir, ikinci.DersSayisi));
        Assert.Equal(AkademikTakvim.AkademikYil(gelecek), ikinci.YururlukDonemi[..9]);

        // Bu dönemin dersleri hâlâ 1. sürümle değerlendirilir
        Assert.Equal(1, (await admin.GetFromJsonAsync<NotlandirmaBilgisi>("/api/ayarlar/notlandirma"))!.SurumNo);
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var plan = (await elif.GetFromJsonAsync<DegerlendirmePlani>($"/api/dersler/{dersId}/degerlendirme-plani"))!;
        Assert.Equal([40m, 60m], plan.Bilesenler.Select(b => b.Etkin));
        Assert.Equal((40, 60), (plan.AraGrupAgirligi, plan.DonemSonuGrupAgirligi));

        // Yürürlük döneminden itibaren yeni sürüm, öncesinde eski sürüm geçerlidir
        using (var db = uygulama.Veritabani())
        {
            var yil = AkademikTakvim.AkademikYil(gelecek);
            var donem = AkademikTakvim.Donem(gelecek);
            var sonraki = await KuralServisi.DonemIcinAsync(db, yil, donem == Donem.Guz ? Donem.Bahar : donem);
            Assert.Equal((2, 30, 70, 40), (sonraki.SurumNo, sonraki.VizeAgirligi, sonraki.FinalAgirligi, sonraki.FinalAltSiniri));
            Assert.Equal(90, sonraki.Harfler.Single(h => h.Harf == "AA").AltSinir);
            Assert.Equal(1, (await KuralServisi.DonemIcinAsync(db, "2026-2027", Donem.Guz)).SurumNo);
            Assert.Equal(1, (await KuralServisi.DonemIcinAsync(db, "2019-2020", Donem.Guz)).SurumNo); // ilk sürümden öncesi
        }

        // Yürürlüğe girmemiş sürüm silinebilir; yürürlükteki sürüm silinemez
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"{Yol}/{ilk.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Yol}/{ikinci.Id}")).StatusCode);

        // Bu dönemden geçerli yeni sürüm: bu dönemin derslerine hemen uygulanır, eski sürüm "geçmiş" olur
        // Çıktı eşikleri de sürümlenir; geçersiz eşik reddedilir
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Yol, new KuralSurumuKaydi(DateTime.UtcNow, 50, 50, 35, ilk.Harfler, "Dönem başı düzeltmesi", 0))).StatusCode);
        Assert.Equal((50, 50, 5), (ilk.CiktiBasariEsigi, ilk.ProgramCiktisiEsigi, ilk.CiktiMinimumOgrenci));
        var buDonem = (await (await admin.PostAsJsonAsync(Yol, new KuralSurumuKaydi(DateTime.UtcNow, 50, 50, 35, ilk.Harfler, "Dönem başı düzeltmesi", 60, 55, 10)))
            .Content.ReadFromJsonAsync<KuralSurumuBilgisi>())!;
        Assert.Equal((60, 55, 10), (buDonem.CiktiBasariEsigi, buDonem.ProgramCiktisiEsigi, buDonem.CiktiMinimumOgrenci));
        Assert.Equal(("Yururlukte", false), (buDonem.Durum, buDonem.Silinebilir));
        var liste = (await admin.GetFromJsonAsync<List<KuralSurumuBilgisi>>(Yol))!;
        Assert.Equal("Gecmis", liste.Single(s => s.SurumNo == 1).Durum);
        // Geçmiş dönemin (2025-2026) dersleri 1. sürümde kalır; bu dönemin dersleri yeni sürüme geçer
        var gecmisDersSayisi = uygulama.Veritabani().Dersler.Count(d => d.AkademikYil == "2025-2026");
        Assert.True(gecmisDersSayisi > 0);
        Assert.Equal(gecmisDersSayisi, liste.Single(s => s.SurumNo == 1).DersSayisi);
        Assert.Equal(ilk.DersSayisi - gecmisDersSayisi, liste.Single(s => s.Id == buDonem.Id).DersSayisi);
        plan = (await elif.GetFromJsonAsync<DegerlendirmePlani>($"/api/dersler/{dersId}/degerlendirme-plani"))!;
        Assert.Equal([50m, 50m], plan.Bilesenler.Select(b => b.Etkin));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"{Yol}/{buDonem.Id}")).StatusCode);
    }
}

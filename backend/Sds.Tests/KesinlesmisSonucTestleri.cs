using System.Net;
using System.Net.Http.Json;
using System.Security.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge: "Arşivlenmiş dönemler yeni ayarlardan etkilenmez", "kesinleşmiş geçmiş sonuçlar kendiliğinden değişmez". Dekanlığın yeni
/// notlandırma kuralı, kapsadığı dönemde arşiv veya onaylanmış rapor varsa kabul edilmez.
/// </summary>
public class KesinlesmisSonucTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Yol = "/api/ayarlar/notlandirma/surumler";

    [Fact]
    [Trait("Kabul", "K7")]
    public async Task OnayliRaporVeyaArsivVarken_AyniDonemeYeniKuralVerilemez_SonrakiDonemeVerilir()
    {
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var simdi = DateTime.UtcNow;
        var (yil, donem) = (AkademikTakvim.AkademikYil(simdi), AkademikTakvim.Donem(simdi));
        using var db = uygulama.Veritabani();
        var ders = db.Dersler.Include(d => d.Bolum).First(d => d.AkademikYil == yil && d.Donem == donem && d.Bolum.Fakulte.Ad == BaslangicVerisi.VarsayilanFakulte);
        var harfler = (await dekanlik.GetFromJsonAsync<NotlandirmaBilgisi>("/api/ayarlar/notlandirma"))!.Harfler;
        KuralSurumuKaydi Kayit(DateTime t) => new(t, 20, 80, 60, harfler, "Senato kararı 2026/99");

        // Onaylanmış dönem raporu: aynı dönemden geçerli sürüm reddedilir
        ders.DonemRaporDurumu = RaporDurumu.Onaylandi;
        db.SaveChanges();
        var y = await dekanlik.PostAsJsonAsync(Yol, Kayit(simdi));
        Assert.Equal(HttpStatusCode.Conflict, y.StatusCode);
        Assert.Contains("onayladığı 1 rapor", await y.Content.ReadAsStringAsync());

        // Arşivlenmiş dönem: rapor durumundan bağımsız reddedilir
        ders.DonemRaporDurumu = RaporDurumu.Taslak;
        var akademik = db.AkademikDonemler.Single(a => a.AkademikYil == yil && a.Donem == donem);
        akademik.Durum = DonemDurumu.Arsiv;
        db.SaveChanges();
        y = await dekanlik.PostAsJsonAsync(Yol, Kayit(simdi));
        Assert.Equal(HttpStatusCode.Conflict, y.StatusCode);
        Assert.Contains("arşivlendi", await y.Content.ReadAsStringAsync());

        // Arşivdeki dersin katkı ilişkisinde kullanılan program çıktısı silinemez; metni düzenlenebilir
        var pcler = db.ProgramCiktilari.Where(p => p.BolumId == ders.BolumId).OrderBy(p => p.SiraNo).ToList();
        var oc = db.OgrenmeCiktilari.FirstOrDefault(o => o.DersId == ders.Id) ?? db.OgrenmeCiktilari.Add(new OgrenmeCiktisi { DersId = ders.Id, SiraNo = 1, Aciklama = "Arşiv çıktısı" }).Entity;
        db.SaveChanges();
        if (!db.CiktiKatkilari.Any(k => k.OgrenmeCiktisiId == oc.Id && k.ProgramCiktisiId == pcler[0].Id))
            db.CiktiKatkilari.Add(new CiktiKatkisi { OgrenmeCiktisiId = oc.Id, ProgramCiktisiId = pcler[0].Id, Duzey = 4 });
        db.SaveChanges();
        var pcYolu = $"/api/tanimlar/bolumler/{ders.BolumId}/program-ciktilari";
        y = await baskan.PutAsJsonAsync(pcYolu, pcler.Skip(1).Select(p => new ProgramCiktisiKaydi(p.Id, p.Aciklama)).ToList());
        Assert.Equal(HttpStatusCode.Conflict, y.StatusCode);
        Assert.Contains("PÇ1 arşivlenmiş", await y.Content.ReadAsStringAsync());
        y = await baskan.PutAsJsonAsync(pcYolu, pcler.Select(p => new ProgramCiktisiKaydi(p.Id, p.SiraNo == 1 ? p.Aciklama + " (güncel)" : p.Aciklama)).ToList());
        Assert.True(y.IsSuccessStatusCode, await y.Content.ReadAsStringAsync());

        // Arşivden sonraki dönem için yeni kural verilebilir
        y = await dekanlik.PostAsJsonAsync(Yol, Kayit(simdi.AddYears(1)));
        Assert.True(y.IsSuccessStatusCode, await y.Content.ReadAsStringAsync());
    }
}

/// <summary>Bologna sitesinin güvenlik sertifikası geçersizken sistem siteye bağlanmaz ve nedeni açıkça yazar.</summary>
public class BolognaSertifikaTestleri
{
    private sealed class HataliSunucu(Exception hata) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal) => throw hata;
    }

    private static async Task<string> HataMesaji(Exception hata)
    {
        var kaynak = new SelcukBolognaKaynagi(new HttpClient(new HataliSunucu(hata)), new MemoryCache(new MemoryCacheOptions()), new BolognaAyarlari(),
            NullLogger<SelcukBolognaKaynagi>.Instance);
        return (await Assert.ThrowsAsync<BolognaErisimHatasi>(() => kaynak.DersleriGetirAsync(BaslangicVerisi.VarsayilanBolognaKodu, Donem.Guz, [1]))).Message;
    }

    [Fact]
    public async Task SertifikaHatasi_NedeniVeExcelYolunuYazar_BaskaHataGenelMesajVerir()
    {
        var m = await HataMesaji(new HttpRequestException("SSL", new AuthenticationException("RemoteCertificateNotTimeValid")));
        Assert.Contains("güvenlik sertifikası", m);
        Assert.Contains("Excel", m);
        Assert.DoesNotContain("sertifika", await HataMesaji(new HttpRequestException("Bağlantı reddedildi")));
    }
}

/// <summary>"Hazır Listeyle Karşılaştır": yalnızca ait olduğu programın bölüm başkanına, tarihiyle sunulur.</summary>
public class BolognaHazirListeTestleri(BolognaUygulamasi uygulama) : IClassFixture<BolognaUygulamasi>
{
    [Fact]
    [Trait("Kabul", "K3")]
    public async Task HazirListe_YalnizKendiProgramindaBaskanaAcik_OrnekDosyaylaAyni()
    {
        const string yol = "/api/birim/bologna/hazir-liste";
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        async Task<string?> Kaydet(string kod) => (await (await baskan.PutAsJsonAsync("/api/birim/bologna/kaynak", new BolognaKaynakKaydi(kod)))
            .Content.ReadFromJsonAsync<BolognaKaynakBilgisi>())!.HazirListeTarihi;

        Assert.Null(await Kaydet("teknoloji_fakultesi-makine_muhendisligi"));
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync(yol)).StatusCode);

        Assert.Equal("2026-12-09", await Kaydet(BaslangicVerisi.VarsayilanBolognaKodu));
        Assert.Equal(HttpStatusCode.Forbidden, (await elif.GetAsync(yol)).StatusCode);
        Assert.Equal(await OrnekDosya.Icerik("Bologna_Yedek_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx").ReadAsByteArrayAsync(), await baskan.GetByteArrayAsync(yol));
    }
}

/// <summary>ornek-veriler/Bologna_Yedek_…xlsx: Bologna Bilgi Paketi'nin Excel kopyası; ilk kurulumdaki program çıktılarıyla eksiksiz okunur.</summary>
public class BolognaYedekDosyaTestleri
{
    [Fact]
    public async Task YedekDersListesi_HatasizOkunur_IkiDonemVeOgretimElemanlariyla()
    {
        await using var akis = new MemoryStream(await OrnekDosya.Icerik("Bologna_Yedek_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx").ReadAsByteArrayAsync());
        var (dersler, hatalar, uyarilar) = BolognaAktarimServisi.Oku(akis, Enumerable.Range(1, BaslangicVerisi.VarsayilanProgramCiktilari.Length).ToList());
        Assert.Empty(hatalar);
        Assert.Empty(uyarilar);
        Assert.Equal(61, dersler.Count);
        Assert.Equal(37, dersler.Count(d => BolognaAktarimServisi.YariyilDonemi(d.Yariyil!.Value) == Donem.Guz));
        Assert.All(dersler, d => Assert.True(d.Ciktilar.Count >= 5 && (d.Kod == "3301155" || d.Ciktilar.All(c => c.Katkilar.Count > 0)), d.Kod)); // 3301155'in ÖÇ–PÇ matrisi Bologna'da boş
        var bmu = dersler.Single(d => d.Kod == "3301751");
        Assert.Equal((7, 10, "Züleyha Yılmaz Acar"), (bmu.Yariyil, bmu.Ciktilar.Count, bmu.OgretimElemani));
    }
}

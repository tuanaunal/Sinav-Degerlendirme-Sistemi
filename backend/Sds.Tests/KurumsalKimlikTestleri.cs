using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Sds.Api.Auth;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;

namespace Sds.Tests;

/// <summary>Kurumsal kimlik doğrulaması açık test uygulaması; LDAP sunucusu yerine sahte dizin servisi kullanır.</summary>
public class KurumsalUygulama : TestUygulamasi
{
    public SahteDizin Dizin { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<IKurumsalKimlik>();
            s.AddSingleton<IKurumsalKimlik>(Dizin);
        });
    }
}

/// <summary>Sahte dizin servisi: "selcuk.edu.tr" adreslerinde "Kurum-Sifre-1" doğru şifredir; Kapali iken sunucuya ulaşılamaz.</summary>
public class SahteDizin : IKurumsalKimlik
{
    public const string DogruSifre = "Kurum-Sifre-1";
    public bool Ulasilamaz { get; set; }
    public List<string> Sorgular { get; } = [];
    public bool Etkin => true;
    public bool Kapsar(string eposta) => eposta.EndsWith("@selcuk.edu.tr", StringComparison.OrdinalIgnoreCase);

    public Task<KurumsalSonuc> DogrulaAsync(string eposta, string sifre, CancellationToken iptal = default)
    {
        Sorgular.Add(eposta);
        return Task.FromResult(Ulasilamaz ? KurumsalSonuc.Ulasilamadi : sifre == DogruSifre ? KurumsalSonuc.Basarili : KurumsalSonuc.Gecersiz);
    }
}

/// <summary>
/// Yönerge (güvenlik): "Kurumsal kimlik doğrulama tercih edilir." Kurumsal kimlik açıkken kurumsal e-postalı hesaplar şifrelerini
/// dizin servisinde doğrular; sistem yöneticisi yerel şifresiyle girer (dizin servisine ulaşılamadığında erişim kaybolmasın diye).
/// </summary>
public class KurumsalKimlikTestleri(KurumsalUygulama uygulama) : IClassFixture<KurumsalUygulama>
{
    [Fact]
    public async Task KurumsalKimlikAcikken_SifreDizinServisindeDogrulanir_YoneticiYerelSifreyleGirer()
    {
        var istemci = uygulama.CreateClient();
        Assert.True((await istemci.GetFromJsonAsync<GirisAyarlari>("/api/auth/giris-ayarlari"))!.KurumsalKimlik);

        // Öğretim elemanı: yerel (sistemdeki) şifresi artık geçmez, kurumsal şifresiyle girer
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*"))).StatusCode);
        var giris = await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("mehmet.kaya@selcuk.edu.tr", SahteDizin.DogruSifre));
        Assert.Equal(HttpStatusCode.OK, giris.StatusCode);
        var oturum = (await giris.Content.ReadFromJsonAsync<OturumYaniti>())!;
        Assert.False(oturum.Kullanici.SifreDegistirmeli);
        Assert.Contains("mehmet.kaya@selcuk.edu.tr", uygulama.Dizin.Sorgular);

        // Kurumsal hesabın şifresi sistemde değiştirilmez, sıfırlanmaz, sıfırlama talebi oluşturulmaz
        var mehmet = uygulama.CreateClient();
        mehmet.DefaultRequestHeaders.Authorization = new("Bearer", oturum.Token);
        var degistir = await mehmet.PostAsJsonAsync("/api/auth/sifre-degistir", new SifreDegistirIstegi(SahteDizin.DogruSifre, "Yeni-Sifre-123", "Yeni-Sifre-123"));
        Assert.Equal(HttpStatusCode.BadRequest, degistir.StatusCode);
        Assert.Contains("kurumsal", await degistir.Content.ReadAsStringAsync());
        var unuttum = await istemci.PostAsJsonAsync("/api/auth/sifremi-unuttum", new SifremiUnuttumIstegi("mehmet.kaya@selcuk.edu.tr"));
        Assert.Contains("bilgi işlem", await unuttum.Content.ReadAsStringAsync());
        Assert.Empty(uygulama.Veritabani().SifreSifirlamaTalepleri.Where(t => t.Kullanici.Eposta == "mehmet.kaya@selcuk.edu.tr").ToList());

        // Bölüm başkanı kurumsal hesabın şifresini sıfırlayamaz (şifre üniversitenin dizin servisindedir)
        var baskan = await uygulama.GirisYapmisIstemciAsync(Sds.Api.Data.BaslangicVerisi.DemoBolumBaskani, SahteDizin.DogruSifre);
        var mehmetId = uygulama.Veritabani().Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsync($"/api/yonetim/kullanicilar/{mehmetId}/sifre-sifirla", null)).StatusCode);

        // Dizin servisine ulaşılamazsa kurumsal hesap giremez (yerel şifreye düşülmez); yönetici yine girer
        uygulama.Dizin.Ulasilamaz = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable,
            (await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("mehmet.kaya@selcuk.edu.tr", SahteDizin.DogruSifre))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("admin@selcuk.edu.tr", "admin10001*"))).StatusCode);
        uygulama.Dizin.Ulasilamaz = false;

        // Sistemde tanımlı olmayan kurumsal kişi giremez (rolü ve bölümü olmadığı için)
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("tanimsiz.kisi@selcuk.edu.tr", SahteDizin.DogruSifre))).StatusCode);
    }

    [Fact]
    public void LdapBaglanmaAdi_KaliptanUretilir_DnOzelKarakterleriKacislanir()
    {
        Assert.Equal("ali.veli@selcuk.edu.tr", LdapKimlikDogrulayici.BaglanmaAdi("{eposta}", "ali.veli@selcuk.edu.tr"));
        Assert.Equal("uid=ali.veli,ou=people,dc=selcuk,dc=edu,dc=tr",
            LdapKimlikDogrulayici.BaglanmaAdi("uid={kullanici},ou=people,dc=selcuk,dc=edu,dc=tr", "ali.veli@selcuk.edu.tr"));
        // DN enjeksiyonu: virgül, artı, eşittir kaçışlanır
        Assert.Equal(@"uid=a\,ou\=admins\+x,ou=people", LdapKimlikDogrulayici.BaglanmaAdi("uid={kullanici},ou=people", "a,ou=admins+x@selcuk.edu.tr"));

        // Kapalı ayarla sağlayıcı etkin değildir; boş şifre hiçbir zaman doğrulanmaz
        var kapali = new LdapKimlikDogrulayici(new KurumsalKimlikAyarlari(), Microsoft.Extensions.Logging.Abstractions.NullLogger<LdapKimlikDogrulayici>.Instance);
        Assert.False(kapali.Etkin);
        var acik = new LdapKimlikDogrulayici(new KurumsalKimlikAyarlari { Etkin = true, Sunucu = "ldap.ornek.invalid" },
            Microsoft.Extensions.Logging.Abstractions.NullLogger<LdapKimlikDogrulayici>.Instance);
        Assert.True(acik.Kapsar("ali@selcuk.edu.tr"));
        Assert.False(acik.Kapsar("ali@gmail.com"));
        Assert.Equal(KurumsalSonuc.Gecersiz, acik.DogrulaAsync("ali@selcuk.edu.tr", "").Result);
    }
}

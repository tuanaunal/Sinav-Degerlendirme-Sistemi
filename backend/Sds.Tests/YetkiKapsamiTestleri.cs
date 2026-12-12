using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Ekranda gizlemek yetmez: hiçbir API uç noktası giriş denetimi olmadan açık kalmamalıdır.</summary>
public class YetkiKapsamiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    public void ButunUcNoktalar_GirisDenetimindenGecer_AcikOlanlarBilincliIsaretlidir()
    {
        using var istemci = uygulama.CreateClient();
        var uclar = uygulama.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null).ToList();
        Assert.True(uclar.Count > 100);
        Assert.Empty(uclar.Where(e => e.Metadata.GetMetadata<IAuthorizeData>() is null && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(e => e.DisplayName));

        // Girişsiz açık olanlar yalnızca giriş, şifre talebi ve sağlık denetimidir
        var acik = uclar.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.Metadata.GetMetadata<ControllerActionDescriptor>()!.ControllerName).Distinct().Order();
        Assert.Equal(["Auth", "Saglik"], acik);
    }

    [Fact]
    public async Task CopKutusu_GirissizVeGeciciSifreyleAcilmaz()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await uygulama.CreateClient().GetAsync("/api/cop-kutusu")).StatusCode);

        // Geçici şifreyle giren kullanıcı şifresini değiştirmeden çöp kutusunda da işlem yapamaz
        using (var db = uygulama.Veritabani())
        {
            db.Kullanicilar.Add(new Kullanici { Ad = "Geçici", Soyad = "Şifreli", Eposta = "gecici.sifreli@selcuk.edu.tr", PersonelNo = "99881",
                Rol = KullaniciRolu.OgretimUyesi, SifreHash = BCrypt.Net.BCrypt.HashPassword("Gecici-Sifre-1"), SifreDegistirmeli = true, Aktif = true });
            db.SaveChanges();
        }
        var gecici = await uygulama.GirisYapmisIstemciAsync("gecici.sifreli@selcuk.edu.tr", "Gecici-Sifre-1");
        Assert.Equal(HttpStatusCode.Forbidden, (await gecici.GetAsync("/api/cop-kutusu")).StatusCode);
    }
}

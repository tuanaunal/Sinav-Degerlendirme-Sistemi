using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sds.Api.Controllers;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Demo verisi kapalı (gerçek kurulum gibi) test uygulaması; sunucu günlüğündeki iletileri toplar.</summary>
public class DemosuzUygulama : TestUygulamasi
{
    protected override bool DemoEtkin => false;
    public ConcurrentQueue<string> Gunluk { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(new ToplayanGunlukSaglayici(Gunluk)));
    }

    private sealed class ToplayanGunlukSaglayici(ConcurrentQueue<string> kuyruk) : ILoggerProvider
    {
        public ILogger CreateLogger(string kategori) => new Gunlukcu(kuyruk);
        public void Dispose() { }
    }

    private sealed class Gunlukcu(ConcurrentQueue<string> kuyruk) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel seviye) => seviye >= LogLevel.Warning;
        public void Log<TState>(LogLevel seviye, EventId id, TState durum, Exception? hata, Func<TState, Exception?, string> bicim)
        {
            if (IsEnabled(seviye)) kuyruk.Enqueue(bicim(durum, hata));
        }
    }
}

/// <summary>
/// Yönerge (güvenlik): "Şifreler açık metin tutulmaz; tahmin edilebilir varsayılan şifre kullanılmaz." Gerçek kurulumda demo
/// hesaplar oluşmaz; yalnızca ilk sistem yöneticisi rastgele geçici şifreyle oluşturulur ve ilk girişte şifresini değiştirmek zorundadır.
/// </summary>
public class IlkKurulumTestleri(DemosuzUygulama uygulama) : IClassFixture<DemosuzUygulama>
{
    [Fact]
    public async Task DemoKapaliyken_YalnizcaRastgeleSifreliIlkYoneticiOlusur_DemoSifresiGecmez()
    {
        _ = uygulama.CreateClient(); // uygulama başlar, başlangıç verisi uygulanır
        using (var db = uygulama.Veritabani())
        {
            var k = Assert.Single(db.Kullanicilar.ToList());
            Assert.Equal(("admin@selcuk.edu.tr", KullaniciRolu.Admin, true), (k.Eposta, k.Rol, k.SifreDegistirmeli));
            Assert.Empty(db.Dersler.ToList());
            Assert.NotEmpty(db.KuralSurumleri.ToList());   // kurallar, şablonlar ve kurum iskeleti yine kurulur
            Assert.NotEmpty(db.OptikSablonlari.ToList());
            Assert.NotEqual("admin10001*", k.SifreHash);
        }

        // Tahmin edilebilir demo şifresi çalışmaz
        var istemci = uygulama.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("admin@selcuk.edu.tr", "admin10001*"))).StatusCode);

        // Geçici şifre günlüğe bir kez yazılır; onunla girilir ve önce şifre değiştirilmesi istenir
        var ileti = Assert.Single(uygulama.Gunluk, m => m.Contains("İlk sistem yöneticisi hesabı oluşturuldu"));
        var sifre = Regex.Match(ileti, @"Geçici şifre: (\S+)").Groups[1].Value;
        Assert.True(sifre.Length >= 10, ileti);
        var giris = await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("admin@selcuk.edu.tr", sifre));
        Assert.Equal(HttpStatusCode.OK, giris.StatusCode);
        Assert.True((await giris.Content.ReadFromJsonAsync<OturumYaniti>())!.Kullanici.SifreDegistirmeli);
    }
}

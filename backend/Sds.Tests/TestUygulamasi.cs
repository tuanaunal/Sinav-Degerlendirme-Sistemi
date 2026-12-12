using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Api.Altyapi;
using Sds.Api.Controllers;
using Sds.Api.Data;

namespace Sds.Tests;

/// <summary>API'yi bellekte çalıştırır; PostgreSQL yerine her test sınıfına ayrı bir in-memory veritabanı verir.</summary>
public class TestUygulamasi : WebApplicationFactory<Program>
{
    private readonly string _veritabaniAdi = $"sds-test-{Guid.NewGuid()}";

    /// <summary>Her test sınıfına ayrı geçici yedek klasörü</summary>
    public string YedekKlasoru { get; } = Path.Combine(Path.GetTempPath(), $"sds-test-yedek-{Guid.NewGuid():N}");

    /// <summary>Demo hesaplar ve dersler kurulsun mu (testlerin çoğu demo veriyle çalışır)</summary>
    protected virtual bool DemoEtkin => true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Anahtar", "test-anahtari-en-az-otuz-iki-bayt-uzunlugunda-olmali");
        builder.UseSetting("Yedekleme:Klasor", YedekKlasoru);
        builder.UseSetting("Demo:Etkin", DemoEtkin ? "true" : "false");
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<DbContextOptions<SdsDbContext>>();
            s.AddDbContext<SdsDbContext>(o => o.UseInMemoryDatabase(_veritabaniAdi));
            // Testlerde pg_dump/pg_restore yerine sahte yedekleme sağlayıcısı
            s.RemoveAll<IYedekSaglayici>();
            s.AddSingleton<IYedekSaglayici, SahteYedekSaglayici>();
        });
    }

    public SdsDbContext Veritabani() => Services.CreateScope().ServiceProvider.GetRequiredService<SdsDbContext>();

    public async Task<HttpClient> GirisYapmisIstemciAsync(string eposta, string sifre)
    {
        var istemci = CreateClient();
        var yanit = await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi(eposta, sifre));
        yanit.EnsureSuccessStatusCode();
        var oturum = await yanit.Content.ReadFromJsonAsync<OturumYaniti>();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", oturum!.Token);
        return istemci;
    }
}

internal static class ServisUzantilari
{
    public static void RemoveAll<T>(this IServiceCollection s)
    {
        foreach (var d in s.Where(d => d.ServiceType == typeof(T)).ToList())
            s.Remove(d);
    }
}

/// <summary>Sahte yedekleme: dosyaya "SAHTE YEDEK" yazar; doğrulama ve geri yükleme çağrılarını kaydeder.</summary>
public class SahteYedekSaglayici : IYedekSaglayici
{
    public List<string> GeriYuklenenler { get; } = [];
    public string? KullanilamamaNedeni => null;

    public async Task AlAsync(string hedefDosya, CancellationToken iptal = default) =>
        await File.WriteAllTextAsync(hedefDosya, "SAHTE YEDEK " + DateTime.Now.Ticks, iptal);

    public async Task<bool> GecerliMiAsync(string dosya, CancellationToken iptal = default) =>
        (await File.ReadAllTextAsync(dosya, iptal)).StartsWith("SAHTE YEDEK");

    public async Task<DogrulamaSonucu> DogrulaAsync(string dosya, CancellationToken iptal = default) =>
        await GecerliMiAsync(dosya, iptal)
            ? new DogrulamaSonucu(true, "SAHTE_SURUM", new() { ["Dersler"] = 3, ["Sinavlar"] = 5 }, null)
            : new DogrulamaSonucu(false, null, [], "Geçersiz yedek");

    public Task GeriYukleAsync(string dosya, CancellationToken iptal = default)
    {
        GeriYuklenenler.Add(Path.GetFileName(dosya));
        return Task.CompletedTask;
    }
}

/// <summary>
/// Raporların bölüm başkanlığına gönderilmesi: bölüm başkanlığı ve dekanlık sınav ve dönem raporlarını öğretim elemanı
/// gönderdikten sonra görür. Birim rollerinin sonuçları okuduğu testler önce raporları bununla gönderir.
/// </summary>
internal static class RaporGonderimUzantilari
{
    public static async Task SinavRaporunuGonderAsync(this HttpClient egitmen, int sinavId)
    {
        var y = await egitmen.PostAsJsonAsync($"/api/sinavlar/{sinavId}/rapor-gonderimi/gonder", new Sds.Api.Controllers.RaporIslemIstegi(null, Incelendi: true));
        if (!y.IsSuccessStatusCode) throw new InvalidOperationException($"Sınav raporu gönderilemedi: {(int)y.StatusCode} {await y.Content.ReadAsStringAsync()}");
    }

    /// <summary>Dersin tamamlanmış sınavlarının raporlarını ve (açıksa) dönem raporunu gönderir.</summary>
    public static async Task DersRaporlariniGonderAsync(this HttpClient egitmen, int dersId, bool donem = true)
    {
        var ders = (await egitmen.GetFromJsonAsync<Sds.Api.Controllers.DersDetayi>($"/api/dersler/{dersId}"))!;
        foreach (var s in ders.Sinavlar.Where(s => s.Durum == "Tamamlandi" && s.RaporDurumu is "Taslak" or "RevizyonIstendi"))
            await egitmen.SinavRaporunuGonderAsync(s.Id);
        if (donem && ders.DonemDegerlendirmeAcik && ders.DonemRaporDurumu is "Taslak" or "RevizyonIstendi")
        {
            var y = await egitmen.PostAsJsonAsync($"/api/dersler/{dersId}/donem-raporu-gonderimi/gonder", new Sds.Api.Controllers.RaporIslemIstegi(null, Incelendi: true));
            if (!y.IsSuccessStatusCode) throw new InvalidOperationException($"Dönem raporu gönderilemedi: {(int)y.StatusCode} {await y.Content.ReadAsStringAsync()}");
        }
    }
}

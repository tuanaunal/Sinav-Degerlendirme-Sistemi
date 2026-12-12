using System.Net.Sockets;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;

namespace Sds.Api.Altyapi;

/// <summary>
/// Barındırma hizmetlerinde (Render, Koyeb vb.) tek konteynerle yayın için yardımcılar:
/// postgres:// biçimindeki DATABASE_URL'nin Npgsql bağlantı dizesine çevrilmesi, ters vekil başlıkları ve
/// derlenmiş React arayüzünün (wwwroot) API ile aynı kökten sunulması.
/// </summary>
public static class CanliYayin
{
    /// <summary>
    /// "postgres://kullanici:sifre@sunucu:5432/veritabani?sslmode=require" adresini Npgsql bağlantı dizesine çevirir.
    /// Adres boşsa veya postgres şeması değilse null döner.
    /// </summary>
    public static string? BaglantiDizesi(string? adres)
    {
        if (string.IsNullOrWhiteSpace(adres)) return null;
        if (!Uri.TryCreate(adres.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("postgres" or "postgresql")) return null;
        var kimlik = uri.UserInfo.Split(':', 2);
        var b = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(kimlik[0]),
            Password = kimlik.Length > 1 ? Uri.UnescapeDataString(kimlik[1]) : null,
        };
        foreach (var parca in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = parca.Split('=', 2);
            if (kv.Length == 2 && kv[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase)
                && Enum.TryParse<SslMode>(kv[1], ignoreCase: true, out var ssl))
                b.SslMode = ssl;
        }
        return b.ConnectionString;
    }

    /// <summary>ConnectionStrings:Default yoksa DATABASE_URL ortam değişkeninden üretilir.</summary>
    public static string? VeritabaniBaglantisi(IConfiguration ayar)
        => ayar.GetConnectionString("Default") is { Length: > 0 } d ? d : BaglantiDizesi(ayar["DATABASE_URL"]);

    /// <summary>
    /// Sunucu ile veritabanı aynı anda başlatıldığında (barındırma hizmeti, Docker) veritabanı henüz bağlantı kabul etmeyebilir.
    /// Uygulama kapanmak yerine geçici bağlantı hatalarında bekleyip yeniden dener; yanlış şifre gibi kalıcı hatalar hemen iletilir.
    /// </summary>
    public static async Task VeritabaniHazirOluncaAsync(Func<Task> islem, ILogger gunluk, int deneme = 30, TimeSpan? ara = null)
    {
        for (var i = 1; ; i++)
        {
            try { await islem(); return; }
            catch (Exception e) when (i < deneme && GeciciBaglantiHatasi(e))
            {
                gunluk.LogWarning("Veritabanı henüz hazır değil, bekleniyor ({Deneme}/{Toplam}): {Hata}", i, deneme, e.Message);
                await Task.Delay(ara ?? TimeSpan.FromSeconds(2));
            }
        }
    }

    /// <summary>Sunucuya ulaşılamaması veya PostgreSQL'in açılıyor olması gibi, beklemekle geçecek hatalar</summary>
    public static bool GeciciBaglantiHatasi(Exception? e) => e switch
    {
        null => false,
        PostgresException p => p.IsTransient,
        NpgsqlException { IsTransient: true } or SocketException or TimeoutException => true,
        _ => GeciciBaglantiHatasi(e.InnerException),
    };

    /// <summary>
    /// Yayin:VekilArkasinda açıksa ters vekilin X-Forwarded-For/Proto başlıkları kabul edilir; böylece işlem
    /// kayıtlarına vekilin değil kullanıcının IP adresi yazılır.
    /// </summary>
    public static void VekilBasliklari(WebApplication app)
    {
        if (!app.Configuration.GetValue("Yayin:VekilArkasinda", false)) return;
        var secenek = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
        secenek.KnownNetworks.Clear();
        secenek.KnownProxies.Clear();
        app.UseForwardedHeaders(secenek);
    }

    /// <summary>
    /// wwwroot'ta derlenmiş arayüz varsa (tek konteynerli yayın) statik dosyalar sunulur ve /api dışındaki her
    /// adres index.html'e düşer (React yönlendirmesi). Geliştirme ortamında wwwroot yoktur, hiçbir şey değişmez.
    /// </summary>
    public static void Arayuz(WebApplication app)
    {
        var kok = app.Environment.WebRootPath;
        if (string.IsNullOrEmpty(kok) || !File.Exists(Path.Combine(kok, "index.html"))) return;
        app.Use(async (ctx, sonraki) =>
        {
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            await sonraki();
        });
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            // Vite çıktısındaki dosya adları içerik özetini taşır; uzun süre önbelleklenebilir
            OnPrepareResponse = c =>
            {
                if (c.Context.Request.Path.StartsWithSegments("/assets"))
                    c.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            },
        });
    }

    /// <summary>React yönlendirmesi: /api dışında bulunamayan her adres index.html döndürür.</summary>
    public static void ArayuzYedegi(WebApplication app)
    {
        var kok = app.Environment.WebRootPath;
        if (string.IsNullOrEmpty(kok) || !File.Exists(Path.Combine(kok, "index.html"))) return;
        var sayfa = Path.Combine(kok, "index.html");
        app.MapFallback(async ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = StatusCodes.Status404NotFound; return; }
            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.Headers.CacheControl = "no-cache";
            await ctx.Response.SendFileAsync(sayfa);
        });
    }
}

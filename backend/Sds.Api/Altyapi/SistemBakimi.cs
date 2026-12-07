using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Altyapi;

/// <summary>
/// Günlük sistem bakımı: belirlenen saatte otomatik yedek alır (saklama sayısını aşan eski otomatik yedekler silinir) ve saklama
/// süresi dolan çöp kutusu kayıtlarını kalıcı olarak siler. Testlerde çalışmaz.
/// </summary>
public class SistemBakimi(IServiceScopeFactory kapsam, IYedekSaglayici saglayici, YedekDeposu depo, IConfiguration ayar,
    IHostEnvironment ortam, ILogger<SistemBakimi> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken iptal)
    {
        if (ortam.IsEnvironment("Testing")) return;
        using var zamanlayici = new PeriodicTimer(TimeSpan.FromMinutes(30));
        do
        {
            try { await CalistirAsync(iptal); }
            catch (Exception e) when (e is not OperationCanceledException) { log.LogError(e, "Sistem bakımı başarısız"); }
        } while (await zamanlayici.WaitForNextTickAsync(iptal));
    }

    private async Task CalistirAsync(CancellationToken iptal)
    {
        var simdi = DateTime.Now;
        if (depo.OtomatikAcik && saglayici.KullanilamamaNedeni is null && simdi.Hour >= depo.OtomatikSaat
            && !depo.Listele().Any(y => y.Tur == "Otomatik" && y.Tarih.Date == simdi.Date))
        {
            var ad = depo.YeniAd("otomatik");
            await saglayici.AlAsync(Path.Combine(depo.Klasor, ad), iptal);
            depo.OtomatikleriBudama();
            await KaydetAsync("Otomatik yedek alındı", ad);
        }

        using var s = kapsam.CreateScope();
        var db = s.ServiceProvider.GetRequiredService<SdsDbContext>();
        var silinen = await CopKutusu.TemizleAsync(db, CopKutusu.SaklamaGun(ayar));
        if (silinen > 0) await KaydetAsync("Çöp kutusu temizlendi", null, $"{silinen} kayıt saklama süresi dolduğu için kalıcı olarak silindi");
    }

    private async Task KaydetAsync(string islem, string? hedef, string? ayrinti = null)
    {
        using var s = kapsam.CreateScope();
        var db = s.ServiceProvider.GetRequiredService<SdsDbContext>();
        db.IslemKayitlari.Add(new IslemKaydi { KullaniciAdi = "(sistem)", Kategori = IslemKategorisi.Sistem, Islem = islem, Hedef = hedef, Ayrinti = ayrinti });
        await db.SaveChangesAsync();
    }
}

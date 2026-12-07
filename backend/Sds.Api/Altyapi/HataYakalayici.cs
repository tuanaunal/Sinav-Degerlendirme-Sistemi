using System.Security.Claims;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Altyapi;

/// <summary>
/// Yakalanmamış hataları hata kaydına yazar ve kullanıcıya teknik ayrıntı göstermeden, hata koduyla birlikte anlaşılır bir mesaj
/// döndürür. Kayıt ayrı bir veritabanı bağlamında yazılır: hatalı isteğin yarım kalmış değişiklikleri kayda karışmaz.
/// </summary>
public class HataYakalayici(RequestDelegate sonraki, ILogger<HataYakalayici> gunluk)
{
    public async Task InvokeAsync(HttpContext http, IServiceScopeFactory kapsamlar)
    {
        try
        {
            await sonraki(http);
        }
        catch (Exception hata) when (!http.RequestAborted.IsCancellationRequested)
        {
            gunluk.LogError(hata, "İstek işlenirken hata: {Yontem} {Yol}", http.Request.Method, http.Request.Path);
            var kod = await KaydetAsync(http, hata, kapsamlar);
            if (http.Response.HasStarted) throw;
            http.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await http.Response.WriteAsJsonAsync(new
            {
                mesaj = "Beklenmeyen bir hata oluştu ve kaydedildi." + (kod is null ? "" : $" Hata kodu: {kod}. Sorun sürerse bu kodu yöneticinize iletin."),
                hataKodu = kod,
            });
        }
    }

    private async Task<string?> KaydetAsync(HttpContext http, Exception hata, IServiceScopeFactory kapsamlar)
    {
        try
        {
            using var kapsam = kapsamlar.CreateScope();
            var db = kapsam.ServiceProvider.GetRequiredService<SdsDbContext>();
            int? kullaniciId = http.User.Identity?.IsAuthenticated == true ? http.User.KullaniciId() : null;
            var kayit = new HataKaydi
            {
                Yontem = http.Request.Method,
                Yol = Kes(http.Request.Path.Value ?? "", 500),
                DurumKodu = StatusCodes.Status500InternalServerError,
                KullaniciId = kullaniciId,
                KullaniciAdi = Kes(http.User.FindFirstValue(ClaimTypes.Name) ?? "(oturum yok)", 200),
                HataTuru = Kes(hata.GetType().Name, 200),
                Mesaj = Kes(hata.Message, 1000),
                Ayrinti = Kes(hata.ToString(), 8000),
                IzKimligi = Kes(http.TraceIdentifier, 100),
            };
            db.HataKayitlari.Add(kayit);
            await db.SaveChangesAsync();
            return $"H{kayit.Id}";
        }
        catch (Exception yazmaHatasi)
        {
            gunluk.LogError(yazmaHatasi, "Hata kaydı yazılamadı");
            return null;
        }
    }

    private static string Kes(string s, int uzunluk) => s.Length <= uzunluk ? s : s[..uzunluk];
}

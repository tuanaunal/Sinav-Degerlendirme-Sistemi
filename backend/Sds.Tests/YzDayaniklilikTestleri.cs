using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Tests;

/// <summary>Gemini yerine sahte sağlayıcı: sıradaki yanıtları (hata veya metin) sırayla verir, kaç kez çağrıldığını sayar.</summary>
public class SiraliSaglayici : IYzSaglayici
{
    public Queue<Func<CancellationToken, Task<YzYaniti>>> Sira { get; } = new();
    public int CagriSayisi { get; private set; }
    public YzSaglayiciTuru Tur => YzSaglayiciTuru.Gemini;
    public bool Hazir => true;

    public Task<YzYaniti> TamamlaAsync(YzIstegi istek, string model, CancellationToken iptal = default)
    {
        CagriSayisi++;
        return Sira.Dequeue()(iptal);
    }

    public void Sifirla() { Sira.Clear(); CagriSayisi = 0; }
}

public class SahteGeminiUygulamasi : TestUygulamasi
{
    public SiraliSaglayici Saglayici { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s =>
        {
            var gemini = s.Single(d => d.ImplementationType == typeof(GeminiSaglayici));
            s.Remove(gemini);
            s.AddSingleton<IYzSaglayici>(Saglayici);
        });
    }
}

/// <summary>
/// Gerçek Gemini denemesinde görülen iki durum: sağlayıcının geçici "yoğunluk" hataları kendiliğinden tekrar denenir (kalıcı
/// hatalar denenmez); iyileştirme önerisi tutarlılık denetimi doğru yuvarlanmış değeri tutarsız saymaz.
/// </summary>
public class YzDayaniklilikTestleri : IClassFixture<SahteGeminiUygulamasi>
{
    private readonly SahteGeminiUygulamasi uygulama;

    public YzDayaniklilikTestleri(SahteGeminiUygulamasi uygulama)
    {
        this.uygulama = uygulama;
        YzServisi.TekrarBeklemeleri = [TimeSpan.Zero, TimeSpan.Zero];
    }

    private static Func<CancellationToken, Task<YzYaniti>> Hata(string m, bool gecici) => _ => throw new YzHatasi(m, gecici: gecici);
    private static Func<CancellationToken, Task<YzYaniti>> Yanit(string m) => _ => Task.FromResult(new YzYaniti(m, "gemini-test", 1, 1));
    /// <summary>Hiç yanıt vermeyen (takılan) sağlayıcı: yalnızca iptal edilince biter.</summary>
    private static Func<CancellationToken, Task<YzYaniti>> Takilir() => async t => { await Task.Delay(Timeout.Infinite, t); return null!; };

    [Fact]
    public async Task GeciciHata_TekrarDenenir_KaliciHataDenenmez()
    {
        using (var db = uygulama.Veritabani())
        {
            var ayar = await db.YzAyarlari.FirstOrDefaultAsync();
            if (ayar is null) db.YzAyarlari.Add(ayar = new YzAyari());
            ayar.Etkin = true;
            ayar.Saglayici = YzSaglayiciTuru.Gemini;
            await db.SaveChangesAsync();
        }
        var admin = await uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
        async Task<YzDenemeSonucu> Dene() =>
            (await (await admin.PostAsJsonAsync("/api/yonetim/yapay-zeka/dene", new YzDenemeIstegi("Kısa bir deneme metni."))).Content.ReadFromJsonAsync<YzDenemeSonucu>())!;
        var s = uygulama.Saglayici;

        // İki kez "yoğunluk" hatası, üçüncüde yanıt: kullanıcı hatayı görmez, tek çağrı kaydı başarılıdır
        s.Sifirla();
        s.Sira.Enqueue(Hata("This model is currently experiencing high demand.", true));
        s.Sira.Enqueue(Hata("503 UNAVAILABLE", true));
        s.Sira.Enqueue(Yanit("Tamam."));
        var sonuc = await Dene();
        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(("Tamam.", 3), (sonuc.Yanit, s.CagriSayisi));
        using (var db = uygulama.Veritabani())
            Assert.True(db.YzCagrilari.Single(c => c.Id == sonuc.CagriId!.Value).Basarili);

        // Kalıcı hata (geçersiz anahtar) tekrar denenmez
        s.Sifirla();
        s.Sira.Enqueue(Hata("Gemini API anahtarı geçersiz.", false));
        sonuc = await Dene();
        Assert.False(sonuc.Basarili);
        Assert.Equal(1, s.CagriSayisi);

        // Yoğunluk sürerse 3 denemeden sonra anlaşılır bir mesajla durur
        s.Sifirla();
        for (var i = 0; i < 3; i++) s.Sira.Enqueue(Hata("high demand", true));
        sonuc = await Dene();
        Assert.False(sonuc.Basarili);
        Assert.Equal(3, s.CagriSayisi);
        Assert.Contains("3 kez denendi", sonuc.Hata);

        // Sağlayıcı takılırsa süre sınırında kesilir ve tekrar denenir
        var eskiSinir = YzServisi.IstekZamanAsimi;
        YzServisi.IstekZamanAsimi = TimeSpan.FromMilliseconds(200);
        try
        {
            s.Sifirla();
            s.Sira.Enqueue(Takilir());
            s.Sira.Enqueue(Yanit("İkinci denemede geldi."));
            sonuc = await Dene();
            Assert.True(sonuc.Basarili, sonuc.Hata);
            Assert.Equal(("İkinci denemede geldi.", 2), (sonuc.Yanit, s.CagriSayisi));
        }
        finally { YzServisi.IstekZamanAsimi = eskiSinir; }
    }

    [Fact]
    public void GeciciDurumMesajlari_Taninir()
    {
        Assert.True(ClaudeSaglayici.GeciciMi("This model is currently experiencing high demand. Please try again later."));
        Assert.True(ClaudeSaglayici.GeciciMi("RESOURCE_EXHAUSTED: quota"));
        Assert.True(ClaudeSaglayici.GeciciMi("Overloaded"));
        Assert.False(ClaudeSaglayici.GeciciMi("API key not valid. Please pass a valid API key."));
        // Gemini: HTTP durum koduna göre (model bulunamadı ve geçersiz anahtar tekrar denenmez)
        Assert.All(new[] { 429, 500, 503, 504, 408 }, k => Assert.True(GeminiSaglayici.GeciciKod(k)));
        Assert.All(new[] { 400, 401, 403, 404 }, k => Assert.False(GeminiSaglayici.GeciciKod(k)));

        // Günlük kota (gerçek Gemini yanıtı): tekrar denenmez, ne yapılacağı Türkçe yazılır; dakikalık sınır tekrar denenir
        var satir = Environment.NewLine;
        var gunluk = GeminiSaglayici.HataSiniflandir(429, "You exceeded your current quota, please check your plan and billing details." + satir +
            "* Quota exceeded for metric: generativelanguage.googleapis.com/generate_content_free_tier_requests, limit: 20, model: gemini-3.6-flash" + satir +
            "{\"quotaId\":\"GenerateRequestsPerDayPerProjectPerModel-FreeTier\"}", "gemini-3.5-flash");
        Assert.DoesNotContain("quotaId", gunluk.Message);
        Assert.False(gunluk.Gecici);
        Assert.Contains("günlük kullanım sınırı doldu", gunluk.Message);
        var dakikalik = GeminiSaglayici.HataSiniflandir(429, "Quota exceeded: GenerateRequestsPerMinutePerProjectPerModel", "gemini-3.5-flash");
        Assert.True(dakikalik.Gecici);
        Assert.False(GeminiSaglayici.HataSiniflandir(400, "API key not valid. Please pass a valid API key.", "m").Gecici);
        Assert.Contains("bulunamadı", GeminiSaglayici.HataSiniflandir(404, "models/x is not found", "x").Message);

        // Kayda yazılan hata metni sütun sınırını (500) aşmaz
        Assert.Equal(500, YzServisi.Kisalt(new string('x', 900), 500).Length);
    }

    [Theory]
    [InlineData(0.13, 0.1, 1, true)]    // gerçek değer 0,13 → "0,1" doğru yuvarlama
    [InlineData(0.06, 0.1, 1, true)]
    [InlineData(0.97, 1, 1, true)]      // en az bir ondalık: round(0,97; 1) = 1,0
    [InlineData(0.6, 1, 1, false)]      // indeks tam sayıya yuvarlanıp tutarlı sayılmaz
    [InlineData(0.13, 0.3, 1, false)]   // gerçekten yanlış değer
    [InlineData(78.34, 78.3, 0, true)]
    [InlineData(78.34, 75, 0, false)]
    public void YuvarlanmisDeger_TutarliSayilir_YanlisDegerYakalanir(double gercek, double yazilan, int enAz, bool beklenen) =>
        Assert.Equal(beklenen, OneriUretici.YuvarlanmisHali((decimal)gercek, (decimal)yazilan, enAz));
}

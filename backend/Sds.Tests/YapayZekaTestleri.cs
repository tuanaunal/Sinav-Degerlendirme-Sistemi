using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Tests;

/// <summary>
/// Yönerge: yapay zekâ yalnızca öneride bulunur; kullanılan model ve sürümü kaydedilir; gönderilen veriler kimliksizleştirilir,
/// onaysız kişisel veri aktarılmaz. Testler ağa çıkmaz: Deneme sağlayıcısı kullanılır.
/// </summary>
public class YapayZekaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Yol = "/api/yonetim/yapay-zeka";
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private Task<HttpClient> Admin() => uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");

    [Fact]
    public void Kimliksizlestirici_AdNumaraVeEpostayiMaskeler_YanittaGeriAcar()
    {
        var k = new Kimliksizlestirici();
        var takma = k.OgrenciEkle("233301001", "AYŞE DEMİR");
        var metin = "Ayşe Demir değil AYŞE DEMİR (233301001) ile 233301999 numaralı öğrenci ve ali@ogr.selcuk.edu.tr; ders kodu 3301751, puan 85.";
        var maskeli = k.Maskele(metin);

        Assert.DoesNotContain("233301001", maskeli);
        Assert.DoesNotContain("233301999", maskeli);
        Assert.DoesNotContain("AYŞE DEMİR", maskeli);
        Assert.DoesNotContain("ali@ogr.selcuk.edu.tr", maskeli);
        Assert.Contains(takma, maskeli);
        Assert.Contains("3301751", maskeli); // 7 haneli ders kodu kişisel veri değildir
        Assert.Contains("85", maskeli);
        Assert.True(k.MaskelenenSayisi >= 4);

        // Yanıttaki takma adlar gerçek değerlere döner; aynı değer her seferinde aynı takma adı alır
        Assert.Equal("233301001 ve AYŞE DEMİR", k.GeriAc($"{takma} ve {takma}_AD"));
        Assert.Equal(maskeli, k.Maskele(metin));
    }

    [Fact]
    public async Task Ayarlar_YalnizcaYonetici_AnahtarsizSaglayiciEtkinlestirilemez()
    {
        var admin = await Admin();
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.GetAsync($"{Yol}/ayarlar")).StatusCode);

        var a = (await admin.GetFromJsonAsync<YzAyarBilgisi>($"{Yol}/ayarlar", J))!;
        Assert.Equal((true, YzSaglayiciTuru.Deneme, DenemeSaglayici.ModelAdi), (a.Etkin, a.Saglayici, a.EtkinModel));
        Assert.Equal((YzAyari.VarsayilanGeminiModeli, YzAyari.VarsayilanClaudeModeli), (a.GeminiModeli, a.ClaudeModeli));
        Assert.False(a.Saglayicilar.Single(s => s.Tur == YzSaglayiciTuru.Claude).Hazir); // testte anahtar yok
        Assert.Equal("Yz:Claude:ApiKey", a.Saglayicilar.Single(s => s.Tur == YzSaglayiciTuru.Claude).AnahtarAyari);

        // Anahtarı olmayan sağlayıcı etkin olarak seçilemez; kapalıyken seçilebilir
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Yol}/ayarlar", new YzAyarKaydi(true, YzSaglayiciTuru.Claude, "gemini-3.5-flash", "claude-opus-5-5"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Yol}/ayarlar", new YzAyarKaydi(true, YzSaglayiciTuru.Deneme, "", "claude-opus-5-5"))).StatusCode);
        var kapali = (await (await admin.PutAsJsonAsync($"{Yol}/ayarlar", new YzAyarKaydi(false, YzSaglayiciTuru.Gemini, "gemini-3.8-pro", "claude-opus-5-5")))
            .Content.ReadFromJsonAsync<YzAyarBilgisi>(J))!;
        Assert.Equal((false, YzSaglayiciTuru.Gemini, "gemini-3.8-pro"), (kapali.Etkin, kapali.Saglayici, kapali.EtkinModel));

        // Kapalıyken çağrı yapılmaz; başarısız deneme de kaydedilir
        var d = (await (await admin.PostAsJsonAsync($"{Yol}/dene", new YzDenemeIstegi(null))).Content.ReadFromJsonAsync<YzDenemeSonucu>(J))!;
        Assert.False(d.Basarili);
        Assert.Contains("kapatılmış", d.Hata);

        (await admin.PutAsJsonAsync($"{Yol}/ayarlar", new YzAyarKaydi(true, YzSaglayiciTuru.Deneme, "gemini-3.5-flash", "claude-opus-5-5"))).EnsureSuccessStatusCode();
    }

    /// <summary>Hocanın isteği: API anahtarı yönetim ekranından girilir. Anahtar şifreli saklanır; yanıtta, kayıtta ve veritabanında açık görünmez.</summary>
    [Fact]
    public async Task Anahtar_EkrandanGirilir_SifreliSaklanir_HicbirYerdeGorunmez()
    {
        const string anahtar = "ornek-test-anahtari-1234567890-WXYZ";
        var admin = await Admin();
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        Assert.Equal(HttpStatusCode.Forbidden, (await mehmet.PutAsJsonAsync($"{Yol}/anahtar/Claude", new YzAnahtarKaydi(anahtar))).StatusCode);
        foreach (var hatali in new[] { "", "kisa", "icinde bosluk olan bir anahtar metni", "türkçe-karakterli-anahtar-metni" })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Yol}/anahtar/Claude", new YzAnahtarKaydi(hatali))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Yol}/anahtar/Deneme", new YzAnahtarKaydi(anahtar))).StatusCode);

        var yanit = await admin.PutAsJsonAsync($"{Yol}/anahtar/Claude", new YzAnahtarKaydi($"  {anahtar}\n"));
        var metin = await yanit.Content.ReadAsStringAsync();
        Assert.True(yanit.IsSuccessStatusCode, metin);
        Assert.DoesNotContain(anahtar, metin);
        Assert.DoesNotContain("v1:", metin);
        var durum = JsonSerializer.Deserialize<YzAyarBilgisi>(metin, J)!.Saglayicilar.Single(s => s.Tur == YzSaglayiciTuru.Claude);
        Assert.Equal((true, YzAnahtarKaynagi.Ekran, "WXYZ", false), (durum.Hazir, durum.Kaynak, durum.SonDort, durum.Okunamiyor));

        // Sağlayıcı açık anahtarı kullanır; veritabanında yalnızca şifreli hâli vardır ve her kayıtta değişir
        var anahtarlar = uygulama.Services.GetRequiredService<YzAnahtarlari>();
        Assert.Equal(anahtar, anahtarlar.Oku(YzSaglayiciTuru.Claude));
        Assert.Null(anahtarlar.Oku(YzSaglayiciTuru.Gemini));
        var kayitli = uygulama.Veritabani().YzAyarlari.Single().ClaudeAnahtari!;
        Assert.StartsWith("v1:", kayitli);
        Assert.DoesNotContain(anahtar, kayitli);
        Assert.NotEqual(kayitli, anahtarlar.Sifrele(YzSaglayiciTuru.Claude, anahtar));
        Assert.DoesNotContain(uygulama.Veritabani().IslemKayitlari.ToList(), k => $"{k.Ayrinti} {k.Hedef}".Contains("WXYZ"));
        Assert.Contains(uygulama.Veritabani().IslemKayitlari.ToList(), k => k.Islem == "Yapay zekâ API anahtarı kaydedildi");

        // Anahtar girilince sağlayıcı açılabilir; başka sağlayıcının alanına kopyalanan kayıt çözülmez
        (await admin.PutAsJsonAsync($"{Yol}/ayarlar", new YzAyarKaydi(true, YzSaglayiciTuru.Claude, "gemini-3.5-flash", "claude-opus-5-5"))).EnsureSuccessStatusCode();
        using (var db = uygulama.Veritabani())
        {
            db.YzAyarlari.Single().GeminiAnahtari = kayitli;
            db.SaveChanges();
        }
        Assert.Equal(new YzAnahtarDurumu(YzAnahtarKaynagi.Yok, null, true), anahtarlar.Durum(YzSaglayiciTuru.Gemini));

        // Silinince sunucuda da anahtar yoksa yapay zekâ kapanır
        (await admin.DeleteAsync($"{Yol}/anahtar/Gemini")).EnsureSuccessStatusCode();
        var son = (await (await admin.DeleteAsync($"{Yol}/anahtar/Claude")).Content.ReadFromJsonAsync<YzAyarBilgisi>(J))!;
        Assert.False(son.Etkin);
        Assert.All(son.Saglayicilar.Where(s => s.Tur != YzSaglayiciTuru.Deneme), s => Assert.False(s.Hazir));
        (await admin.PutAsJsonAsync($"{Yol}/ayarlar", new YzAyarKaydi(true, YzSaglayiciTuru.Deneme, "gemini-3.5-flash", "claude-opus-5-5"))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Deneme_KimliksizlestirilmisMetinGonderilir_ModelVeSurumKaydedilir_KayitDegistirilemez()
    {
        var admin = await Admin();
        (await admin.PutAsJsonAsync($"{Yol}/ayarlar", new YzAyarKaydi(true, YzSaglayiciTuru.Deneme, "gemini-3.5-flash", "claude-opus-5-5"))).EnsureSuccessStatusCode();
        var d = (await (await admin.PostAsJsonAsync($"{Yol}/dene", new YzDenemeIstegi(null))).Content.ReadFromJsonAsync<YzDenemeSonucu>(J))!;
        Assert.True(d.Basarili, d.Hata);
        Assert.Equal(DenemeSaglayici.ModelAdi, d.Model);
        Assert.DoesNotContain("233301001", d.GonderilenMetin);
        Assert.DoesNotContain("AYŞE DEMİR", d.GonderilenMetin);
        Assert.DoesNotContain("ayse.demir@", d.GonderilenMetin);
        Assert.Contains("[OGRENCI_1]", d.GonderilenMetin);
        Assert.True(d.MaskelenenSayisi >= 3);
        Assert.Contains("233301001", d.Yanit); // kullanıcıya dönen yanıtta kimlik geri açılır

        var sayfa = (await admin.GetFromJsonAsync<YzCagriSayfasi>($"{Yol}/cagrilar", J))!;
        var kayit = sayfa.Kayitlar.First(k => k.Id == d.CagriId);
        Assert.Equal(("Bağlantı testi", YzSaglayiciTuru.Deneme, DenemeSaglayici.ModelAdi, DenemeSaglayici.ModelAdi, true),
            (kayit.Amac, kayit.Saglayici, kayit.IstenenModel, kayit.YanitModeli, kayit.Basarili));
        Assert.Equal("Sistem Yöneticisi", kayit.KullaniciAdi);
        Assert.DoesNotContain("233301001", kayit.YanitMetni); // kayıtta da kimliksiz hâli saklanır

        using var db = uygulama.Veritabani();
        var c = db.YzCagrilari.First(x => x.Id == d.CagriId);
        c.YanitMetni = "değiştirildi";
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task JsonSemasi_DenemeSaglayicisiSemayaUyanNesneDondurur()
    {
        using var kapsam = uygulama.Services.CreateScope();
        var yz = kapsam.ServiceProvider.GetRequiredService<YzServisi>();
        var sema = JsonNode.Parse("""
            {"type":"object","properties":{"oneriler":{"type":"array","items":{"type":"string"}},"guven":{"type":"number"},
             "duzey":{"type":"string","enum":["birincil","ikincil"]}},"required":["oneriler","guven","duzey"]}
            """)!.AsObject();
        var s = await yz.CalistirAsync("Şema testi", "Yalnızca JSON döndür.", "S3 hangi çıktıyı ölçer?", new Kimliksizlestirici(), sema);
        using var json = JsonDocument.Parse(s.Metin);
        Assert.Equal(JsonValueKind.Array, json.RootElement.GetProperty("oneriler").ValueKind);
        Assert.Equal("birincil", json.RootElement.GetProperty("duzey").GetString());
    }
    /// <summary>
    /// Sınav verisi gönderilirken dersin öğretim elemanlarının adları ve sınavdaki öğrencilerin numara ve adları maskelenir
    /// (çıktı önerisi, iyileştirme önerisi, cevap anahtarı ayrıştırma); yanıtta geri açılır.
    /// </summary>
    [Fact]
    public async Task SinavKimliksizlestirici_OgretimElemaniVeOgrenciAdlariniMaskeler()
    {
        using var db = uygulama.Veritabani();
        var ders = db.Dersler.First(d => d.Egitmenler.Any());
        var egitmen = db.DersEgitmenleri.Where(e => e.DersId == ders.Id).Select(e => e.Kullanici).First();
        var ogrenci = new Ogrenci { OgrenciNo = "219999001", AdSoyad = "ZEYNEP KORUMALI" };
        var sinav = new Sinav { DersId = ders.Id, Tur = SinavTuru.Butunleme, Format = SinavFormati.AcikUclu };
        sinav.Sonuclar.Add(new SinavSonucu { Ogrenci = ogrenci, Eslesme = EslesmeDurumu.NotDosyasindan });
        db.Sinavlar.Add(sinav);
        await db.SaveChangesAsync();

        var kimlik = await Sds.Api.Degerlendirme.KimlikHazirlayici.SinavIcinAsync(db, sinav);
        var metin = $"Soruyu {egitmen.TamAd} hazırladı; {ogrenci.AdSoyad} ({ogrenci.OgrenciNo}) itiraz etti. {egitmen.Ad} {egitmen.Soyad} inceledi.";
        var maskeli = kimlik.Maskele(metin);
        Assert.DoesNotContain(egitmen.Soyad, maskeli);
        Assert.DoesNotContain("KORUMALI", maskeli);
        Assert.DoesNotContain("219999001", maskeli);
        Assert.Contains("[OGRENCI_", maskeli);
        Assert.Contains("OGRETIM_ELEMANI", maskeli);
        Assert.Equal(metin, kimlik.GeriAc(maskeli));
    }
}

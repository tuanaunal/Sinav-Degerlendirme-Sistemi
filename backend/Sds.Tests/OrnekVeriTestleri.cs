using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;

namespace Sds.Tests;

internal static class OrnekDosya
{
    public static readonly string Klasor = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    public static ByteArrayContent Icerik(string ad)
    {
        var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Klasor, ad)));
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return c;
    }
}

/// <summary>
/// ornek-veriler/Karma_Klasik_Notlar_3301751.xlsx: vize optiği karma sınavın test kısmı (25 × 3 = 75 puan), bu dosya klasik kısmı
/// (S26 en fazla 10, S27 en fazla 15). Sistemin hesapladığı toplamlar _dogrulama/karma_beklenen_sonuclar.csv ile birebir aynıdır.
/// </summary>
public class KarmaOrnekDosyaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    public async Task KarmaOrnekDosyasi_BeklenenToplamlarlaBirebirAyni_HataliSatirlarBildirilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;

        var form = new MultipartFormDataContent { { new StringContent("Karma"), "format" } };
        form.Add(OrnekDosya.Icerik("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(OrnekDosya.Icerik("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var id = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;

        var anahtar = (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        var kitapciklar = anahtar.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList();
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(25, 75, 2, true, false, [], kitapciklar))).EnsureSuccessStatusCode();
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/klasik/ayarlar", new KlasikAyarKaydi([10, 15]))).EnsureSuccessStatusCode();

        // Eşleştirme: öneriler onaylanır, numarasız kağıt isimden eşleştirilir, başka şube öğrencisi göz ardı edilir,
        // kitapçığı boş kağıda gerçek kitapçığı (B) seçilir
        var d = (await elif.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        var tr = new CultureInfo("tr-TR");
        foreach (var k in d.BekleyenKagitlar)
        {
            var isimden = d.BekleyenOgrenciler.FirstOrDefault(o => string.Compare(o.AdSoyad, k.AdSoyad, tr, CompareOptions.IgnoreCase) == 0);
            if (k.OneriSonucId is { } oneri) await elif.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/eslestir", new ElleEslestir(k.Id, oneri));
            else if (isimden is not null) await elif.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/eslestir", new ElleEslestir(k.Id, isimden.SonucId));
            else await elif.PostAsync($"/api/sinavlar/{id}/eslestirme/gozardi/{k.Id}", null);
        }
        d = (await elif.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await elif.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await elif.PostAsync($"/api/sinavlar/{id}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();

        // 4. adım: örnek klasik not dosyası olduğu gibi yüklenir
        var yukle = await elif.PostAsync($"/api/sinavlar/{id}/klasik/notlar",
            new MultipartFormDataContent { { OrnekDosya.Icerik("Karma_Klasik_Notlar_3301751.xlsx"), "dosya", "Karma_Klasik_Notlar_3301751.xlsx" } });
        Assert.True(yukle.IsSuccessStatusCode, await yukle.Content.ReadAsStringAsync());
        var sonuc = (await yukle.Content.ReadFromJsonAsync<KlasikNotSonucu>())!;
        Assert.Equal((114, 1), (sonuc.Puanlanan, sonuc.NotuOlmayan));
        Assert.Equal(["233301016"], sonuc.SinavaGirmeyenler);   // girmediği hâlde not yazılmış
        Assert.Equal(["233302014"], sonuc.ListedeOlmayanlar);   // başka şube

        // Her öğrencinin toplamı (test + klasik) doğrulama dosyasındakiyle aynı
        var beklenen = File.ReadAllLines(Path.Combine(OrnekDosya.Klasor, "_dogrulama", "karma_beklenen_sonuclar.csv")).Skip(1)
            .Select(l => l.Split(';')).Where(p => p[6].Length > 0)
            .ToDictionary(p => p[0], p => decimal.Parse(p[6], CultureInfo.InvariantCulture));
        Assert.Equal(115, beklenen.Count);
        var notlar = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!;
        var hesaplanan = notlar.Satirlar.Where(s => s.SinavaGirdi).ToDictionary(s => s.OgrenciNo, s => s.HamPuan);
        Assert.Equal(beklenen.Keys.Order(), hesaplanan.Keys.Order());
        var farklar = beklenen.Where(b => hesaplanan[b.Key] != b.Value).Select(b => $"{b.Key}: {hesaplanan[b.Key]} ≠ {b.Value}").ToList();
        Assert.Empty(farklar);
        (await elif.PostAsync($"/api/sinavlar/{id}/notlar/tamamla", null)).EnsureSuccessStatusCode();
    }
}

/// <summary>
/// ornek-veriler/Bologna_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx: "Bologna'dan Dersleri Getir" önizlemesindeki bütün durumlar
/// (yeni, değişen, başka dönem, hatalı, uyarı) görülür; uygulandıktan sonra aynı dosya yeniden yüklenince dersler "Aynı" olur.
/// </summary>
public class BolognaOrnekDosyaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Dosya = "Bologna_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx";

    private static MultipartFormDataContent Form(string? secilenler = null)
    {
        var f = new MultipartFormDataContent { { OrnekDosya.Icerik(Dosya), "dosya", Dosya }, { new StringContent("2026-2027"), "akademikYil" }, { new StringContent("Guz"), "donem" } };
        if (secilenler is not null) f.Add(new StringContent(secilenler), "secilenler");
        return f;
    }

    [Fact]
    public async Task BolognaOrnekDosyasi_TumOnizlemeDurumlariGorulur_UygulamadanSonraAyni()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var yanit = await baskan.PostAsync("/api/birim/bologna/onizle", Form());
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var o = (await yanit.Content.ReadFromJsonAsync<AktarimOnizleme>())!;
        AktarimSatiri D(string kod) => o.Dersler.Single(x => x.Kod == kod);

        string[] yeniler = ["3301101", "3302201", "3303201", "3304703"];
        string[] degisenler = ["3301104", "3302205", "3301751"];
        Assert.All(yeniler, k => Assert.Equal("Yeni", D(k).Durum));
        Assert.All(degisenler, k => Assert.Equal("Degisen", D(k).Durum));
        Assert.Contains("AKTS: 5 → 6", D("3301751").Degisiklikler);
        Assert.Contains("Yarıyıl: — → 1", D("3301104").Degisiklikler);
        Assert.Equal("BaskaDonem", D("3302206").Durum);
        var hatali = D("3304705");
        Assert.Equal("Hatali", hatali.Durum);
        Assert.Contains(hatali.Hatalar, h => h.Contains("Yarıyıl"));
        Assert.Contains(hatali.Hatalar, h => h.Contains("ÖÇ2–PÇ2"));
        Assert.Contains(o.Uyarilar, u => u.Contains("3305999"));
        Assert.Equal(3, D("3301101").CiktiSayisi);

        var uygula = await baskan.PostAsync("/api/birim/bologna/uygula", Form(string.Join(",", yeniler.Concat(degisenler))));
        Assert.True(uygula.IsSuccessStatusCode, await uygula.Content.ReadAsStringAsync());
        var s = (await uygula.Content.ReadFromJsonAsync<AktarimSonucu>())!;
        Assert.Equal((4, 3, 0), (s.Acilan, s.Guncellenen, s.Atlanan));

        var tekrar = (await (await baskan.PostAsync("/api/birim/bologna/onizle", Form())).Content.ReadFromJsonAsync<AktarimOnizleme>())!;
        Assert.All(yeniler.Concat(degisenler), k => Assert.Equal("Ayni", tekrar.Dersler.Single(x => x.Kod == k).Durum));
    }
}

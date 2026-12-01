using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Sds.Api.Controllers;

namespace Sds.Tests;

/// <summary>Karma sınav: test soruları optikten (S1–S25), klasik sorular not dosyasından (S26–S27); puan ikisinin toplamı.</summary>
public class KarmaSinavTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private static ByteArrayContent Icerik(byte[] b)
    {
        var c = new ByteArrayContent(b);
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return c;
    }

    [Fact]
    public async Task KarmaSinav_TestVeKlasikPuanlarToplanir_KlasikPuanlarYenidenHesaplamadaKorunur()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3304701" && d.AkademikYil == "2026-2027").Id;

        // 1. adım: optik + sınıf listesi, biçim Karma
        var form = new MultipartFormDataContent { { new StringContent("Karma"), "format" } };
        form.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "Optik_3304701_Vize.txt"))), "optik", "optik.txt");
        form.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "OBIS_Sinif_Listesi_3304701_2026-2027_Guz.xlsx"))), "sinifListeleri", "liste.xlsx");
        var sinav = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!;
        Assert.Equal(("Karma", 25), (sinav.Format, sinav.SoruSayisi));
        var id = sinav.Id;

        // Klasik ayarlar cevap anahtarından önce kaydedilemez
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/klasik/ayarlar", new KlasikAyarKaydi([10, 15]))).StatusCode);

        // 2. adım: 25 test sorusu toplam 75 puan; klasik S26 = 10, S27 = 15 puan
        var anahtar = (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        var kitapciklar = anahtar.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList();
        var anahtarKaydi = new CevapAnahtariKaydi(25, 75, 2, true, false, [], kitapciklar);
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", anahtarKaydi)).EnsureSuccessStatusCode();
        var ayar = (await (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/klasik/ayarlar", new KlasikAyarKaydi([10, 15]))).Content.ReadFromJsonAsync<KlasikAyarlari>())!;
        Assert.Equal((25, 75m, 2), (ayar.TestSoruSayisi, ayar.TestPuani, ayar.KlasikSoruSayisi));
        Assert.Equal([26, 27], ayar.Sorular.Select(s => s.SoruNo));
        var bilgi = (await elif.GetFromJsonAsync<SinavBilgisi>($"/api/dersler/{dersId}/sinavlar/vize"))!;
        Assert.Equal((27, 100m, 2), (bilgi.SoruSayisi, bilgi.MaksimumPuan, bilgi.KlasikSoruSayisi));
        // Cevap anahtarı ekranı yalnızca test sorularını gösterir; kitapçık eşleştirmesi de 25 soruluk
        var anahtar2 = (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        Assert.Equal((25, 75m), (anahtar2.SoruSayisi, anahtar2.MaksimumPuan));
        Assert.Equal(25, (await elif.GetFromJsonAsync<KitapcikEslestirmeBilgisi>($"/api/sinavlar/{id}/kitapcik-eslestirme"))!.SoruSayisi);

        // 3. adım: eşleştirme
        var d = (await elif.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var k in d.BekleyenKagitlar)
            if (k.OneriSonucId is { } oneri) await elif.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/eslestir", new ElleEslestir(k.Id, oneri));
            else await elif.PostAsync($"/api/sinavlar/{id}/eslestirme/gozardi/{k.Id}", null);
        d = (await elif.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await elif.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await elif.PostAsync($"/api/sinavlar/{id}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();

        // Test kısmı: 100 üzerinden beklenen ham puanın 0,75 katı (her test sorusu 3 puan)
        var beklenen = File.ReadAllLines(Path.Combine(Ornek, "_dogrulama", "vize_beklenen_sonuclar.csv")).Skip(1).Select(l => l.Split(';'))
            .Where(p => p[3].Length > 0).ToDictionary(p => p[0], p => decimal.Parse(p[6], CultureInfo.InvariantCulture));
        var notlar = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!;
        var girenler = notlar.Satirlar.Where(s => s.SinavaGirdi && beklenen.ContainsKey(s.OgrenciNo)).ToList();
        var (a, b) = (girenler[0], girenler[1]);
        Assert.Equal(beklenen[a.OgrenciNo] * 0.75m, a.HamPuan);

        // Klasik notlar yüklenmeden not düzenleme tamamlanamaz
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsync($"/api/sinavlar/{id}/notlar/tamamla", null)).StatusCode);

        // 4. adım: klasik şablon (giren öğrenciler, S26 ve S27 sütunları)
        var sablon = await elif.GetByteArrayAsync($"/api/sinavlar/{id}/klasik/sablon");
        using var kitap = new XLWorkbook(new MemoryStream(sablon));
        var ws = kitap.Worksheet(1);
        Assert.Equal(("S26", "S27"), (ws.Cell(1, 3).GetString(), ws.Cell(1, 4).GetString()));
        int Satir(string no) => ws.RowsUsed().First(r => r.Cell(1).GetString() == no).RowNumber();
        ws.Cell(Satir(a.OgrenciNo), 3).Value = 10;
        ws.Cell(Satir(a.OgrenciNo), 4).Value = 7.5;
        ws.Cell(Satir(b.OgrenciNo), 3).Value = 12; // S26 en fazla 10
        byte[] Kaydet() { using var m = new MemoryStream(); kitap.SaveAs(m); return m.ToArray(); }
        MultipartFormDataContent Form(byte[] x) => new() { { Icerik(x), "dosya", "klasik.xlsx" } };

        var hataliDosya = Kaydet();
        var hatali = await elif.PostAsync($"/api/sinavlar/{id}/klasik/notlar", Form(hataliDosya));
        Assert.Equal(HttpStatusCode.BadRequest, hatali.StatusCode);
        // Dosyayı düzeltip yeniden yükle
        byte[] duzeltilmis;
        using (var kitap2 = new XLWorkbook(new MemoryStream(hataliDosya)))
        {
            var ws2 = kitap2.Worksheet(1);
            ws2.RowsUsed().First(r => r.Cell(1).GetString() == b.OgrenciNo).Cell(3).Value = 5;
            using var m = new MemoryStream();
            kitap2.SaveAs(m);
            duzeltilmis = m.ToArray();
        }
        var sonuc = (await (await elif.PostAsync($"/api/sinavlar/{id}/klasik/notlar", Form(duzeltilmis))).Content.ReadFromJsonAsync<KlasikNotSonucu>())!;
        Assert.Equal(2, sonuc.Puanlanan);
        Assert.Equal(girenler.Count - 2 + notlar.Satirlar.Count(s => s.SinavaGirdi && !beklenen.ContainsKey(s.OgrenciNo)), sonuc.NotuOlmayan);

        notlar = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!;
        Assert.Equal(beklenen[a.OgrenciNo] * 0.75m + 17.5m, notlar.Satirlar.Single(s => s.OgrenciNo == a.OgrenciNo).HamPuan);
        Assert.Equal(beklenen[b.OgrenciNo] * 0.75m + 5m, notlar.Satirlar.Single(s => s.OgrenciNo == b.OgrenciNo).HamPuan);

        // Cevap anahtarı yeniden kaydedilince test kısmı yeniden hesaplanır, klasik puanlar korunur
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", anahtarKaydi)).EnsureSuccessStatusCode();
        notlar = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!;
        Assert.Equal(beklenen[a.OgrenciNo] * 0.75m + 17.5m, notlar.Satirlar.Single(s => s.OgrenciNo == a.OgrenciNo).HamPuan);

        (await elif.PostAsync($"/api/sinavlar/{id}/notlar/tamamla", null)).EnsureSuccessStatusCode();

        // Analiz: 27 soru; klasik sorularda şık analizi yok, başarı = ortalama puan / soru puanı
        var analiz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{id}/analiz"))!;
        Assert.Equal(27, analiz.Sorular.Count);
        var s26 = analiz.Sorular.Single(q => q.SoruNo == 26);
        Assert.True(s26.Klasik);
        Assert.Empty(s26.SikOranlari);
        Assert.Equal((1, 1), (s26.Dogru, s26.Yanlis)); // A tam puan, B kısmi
        Assert.False(analiz.Sorular.Single(q => q.SoruNo == 1).Klasik);
        Assert.NotEmpty(analiz.Sorular.Single(q => q.SoruNo == 1).SikOranlari);

        // Klasik soru sayısı değişince yüklenen klasik notlar geçersiz olur ve 4. adım yeniden yapılır
        var yeniAyar = (await (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/klasik/ayarlar", new KlasikAyarKaydi([10, 10, 5]))).Content.ReadFromJsonAsync<KlasikAyarlari>())!;
        Assert.False(yeniAyar.NotlarYuklendi);
        bilgi = (await elif.GetFromJsonAsync<SinavBilgisi>($"/api/dersler/{dersId}/sinavlar/vize"))!;
        Assert.Equal((28, 100m, 3), (bilgi.SoruSayisi, bilgi.MaksimumPuan, bilgi.KlasikSoruSayisi));
        Assert.True(bilgi.TamamlananAdim <= 3);
        notlar = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!;
        Assert.Equal(beklenen[a.OgrenciNo] * 0.75m, notlar.Satirlar.Single(s => s.OgrenciNo == a.OgrenciNo).HamPuan);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsync($"/api/sinavlar/{id}/notlar/tamamla", null)).StatusCode);
    }
}

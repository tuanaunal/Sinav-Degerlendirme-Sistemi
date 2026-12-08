using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (sınav süreci): "Sınav türü (çoktan seçmeli, açık uçlu, karma) ve bileşeni (ara sınav, final, bütünleme, proje, ödev,
/// uygulama, kısa sınav) seçilir." Değerlendirme planındaki sınav dışı bileşenler için de sınav girişi yapılır; sınavın notu
/// bileşenin notu olarak dönem notuna geçer.
/// </summary>
public class BilesenSinaviTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private static ByteArrayContent Icerik(string ad)
    {
        var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Ornek, ad)));
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return c;
    }

    private static MultipartFormDataContent Dosyalar()
    {
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik("Optik_3304701_Vize.txt"), "optik", "optik.txt");
        form.Add(Icerik("OBIS_Sinif_Listesi_3304701_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        return form;
    }

    /// <summary>Cevap anahtarı, eşleştirme ve tamamlama: sınav not düzenleme adımına gelir.</summary>
    private static async Task NotDuzenlemeyeGetir(HttpClient istemci, int sinavId)
    {
        var anahtar = (await istemci.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{sinavId}/cevap-anahtari"))!;
        var kitapciklar = anahtar.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList();
        (await istemci.PutAsJsonAsync($"/api/sinavlar/{sinavId}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [], kitapciklar)))
            .EnsureSuccessStatusCode();
        var d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{sinavId}/eslestirme"))!;
        foreach (var k in d.BekleyenKagitlar)
            if (k.OneriSonucId is { } oneri) await istemci.PostAsJsonAsync($"/api/sinavlar/{sinavId}/eslestirme/eslestir", new ElleEslestir(k.Id, oneri));
            else await istemci.PostAsync($"/api/sinavlar/{sinavId}/eslestirme/gozardi/{k.Id}", null);
        d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{sinavId}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await istemci.PostAsJsonAsync($"/api/sinavlar/{sinavId}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await istemci.PostAsync($"/api/sinavlar/{sinavId}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();
        (await istemci.PostAsync($"/api/sinavlar/{sinavId}/notlar/tamamla", null)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task KisaSinav_SinavAdimlarindanGecer_NotuBilesenNotuOlarakDonemNotunaGirer()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3304701" && d.AkademikYil == "2026-2027").Id;
        var planYolu = $"/api/dersler/{dersId}/degerlendirme-plani";
        var plan = (await (await elif.PutAsJsonAsync(planYolu, new List<BilesenKaydi>
        {
            new(null, BilesenTuru.Vize, "Vize", 30), new(null, BilesenTuru.KisaSinav, "Kısa Sınav 1", 10),
            new(null, BilesenTuru.Odev, "Ödev", 10), new(null, BilesenTuru.Final, "Final", 50),
        })).Content.ReadFromJsonAsync<DegerlendirmePlani>())!;
        var kisa = plan.Bilesenler.Single(b => b.Ad == "Kısa Sınav 1");
        var odev = plan.Bilesenler.Single(b => b.Ad == "Ödev");
        var final = plan.Bilesenler.Single(b => b.Ad == "Final");
        var yol = $"bilesen-{kisa.Id}";

        // Geçersiz anahtarlar: vize/final bileşeni, olmayan bileşen
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/bilesen-{final.Id}/dosyalar", Dosyalar())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/bilesen-999999/dosyalar", Dosyalar())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/api/dersler/{dersId}/sinavlar/bilesen-abc")).StatusCode);

        // 1. adım: kısa sınavın optik dosyası ve sınıf listesi yüklenir
        var yukle = await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/{yol}/dosyalar", Dosyalar());
        Assert.True(yukle.IsSuccessStatusCode, await yukle.Content.ReadAsStringAsync());
        var sinav = (await yukle.Content.ReadFromJsonAsync<SinavBilgisi>())!;
        Assert.Equal(("Bilesen", yol, "Kısa Sınav 1", kisa.Id), (sinav.Tur, sinav.Yol, sinav.Ad, sinav.BilesenId));
        Assert.Equal(sinav.Id, (await elif.GetFromJsonAsync<SinavBilgisi>($"/api/dersler/{dersId}/sinavlar/{yol}"))!.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/api/dersler/{dersId}/sinavlar/vize")).StatusCode); // vize ayrı
        var ozet = (await elif.GetFromJsonAsync<DersDetayi>($"/api/dersler/{dersId}"))!.Sinavlar.Single(s => s.Id == sinav.Id);
        Assert.Equal((yol, "Kısa Sınav 1"), (ozet.Yol, ozet.Ad));
        Assert.Contains(uygulama.Veritabani().IslemKayitlari.AsNoTracking().Where(k => k.SinavId == sinav.Id).ToList(),
            k => k.Hedef != null && k.Hedef.EndsWith("/ Kısa Sınav 1"));

        // Plan: bileşenin sınavı görünür; Excel'den not girilemez, plandan çıkarılamaz, vize/finale dönüştürülemez
        plan = (await elif.GetFromJsonAsync<DegerlendirmePlani>(planYolu))!;
        Assert.Equal((yol, "Taslak", 1), (plan.Bilesenler.Single(b => b.Id == kisa.Id).SinavYolu, plan.Bilesenler.Single(b => b.Id == kisa.Id).SinavDurumu, plan.Bilesenler.Single(b => b.Id == kisa.Id).SinavAdimi));
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PutAsJsonAsync($"{planYolu}/{kisa.Id}/notlar",
            new BilesenNotKaydi([new("2133010261", "", 80)]))).StatusCode);
        Assert.Equal(yol, (await elif.GetFromJsonAsync<BilesenNotlari>($"{planYolu}/{kisa.Id}/notlar"))!.SinavYolu);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(planYolu, new List<BilesenKaydi>
            { new(plan.Bilesenler[0].Id, BilesenTuru.Vize, "Vize", 40), new(odev.Id, BilesenTuru.Odev, "Ödev", 10), new(final.Id, BilesenTuru.Final, "Final", 50) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(planYolu, new List<BilesenKaydi>
            { new(plan.Bilesenler[0].Id, BilesenTuru.Vize, "Vize", 30), new(kisa.Id, BilesenTuru.Final, "Kısa Sınav 1", 10), new(odev.Id, BilesenTuru.Odev, "Ödev", 10), new(final.Id, BilesenTuru.Final, "Final", 50) })).StatusCode);

        // Yeniden adlandırılınca sınavın adı da değişir
        (await elif.PutAsJsonAsync(planYolu, new List<BilesenKaydi>
        {
            new(plan.Bilesenler[0].Id, BilesenTuru.Vize, "Vize", 30), new(kisa.Id, BilesenTuru.KisaSinav, "Quiz 1", 10),
            new(odev.Id, BilesenTuru.Odev, "Ödev", 10), new(final.Id, BilesenTuru.Final, "Final", 50),
        })).EnsureSuccessStatusCode();
        Assert.Equal("Quiz 1", (await elif.GetFromJsonAsync<SinavBilgisi>($"/api/dersler/{dersId}/sinavlar/{yol}"))!.Ad);

        // Excel'den notu girilmiş bileşen için sınav girişi başlatılamaz (ikisi birlikte kullanılmaz)
        (await elif.PutAsJsonAsync($"{planYolu}/{odev.Id}/notlar", new BilesenNotKaydi([new("2133010261", "", 70)]))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/bilesen-{odev.Id}/dosyalar", Dosyalar())).StatusCode);

        // Sınav tamamlanınca (not düzenleme adımı) bileşenin notu sınavdan gelir
        await NotDuzenlemeyeGetir(elif, sinav.Id);
        var notlar = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{sinav.Id}/notlar"))!;
        // Dönem raporu vize ve final girilince açılır; dönem notu hesabı doğrudan servisten okunur
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.GetAsync($"/api/dersler/{dersId}/donem")).StatusCode);
        DonemAnaliziYaniti donem;
        using (var db = uygulama.Veritabani())
            donem = await DonemAnalizServisi.HesaplaAsync(db, await db.Dersler.SingleAsync(d => d.Id == dersId));
        Assert.Contains(donem.Sinavlar, s => s.Sinav == "Quiz 1" && s.Yol == yol);
        var giren = notlar.Satirlar.First(s => s.SinavaGirdi);
        var o = donem.Ogrenciler.Single(x => x.OgrenciNo == giren.OgrenciNo);
        Assert.Equal(Math.Round(giren.DuzeltilmisPuan!.Value, 2), o.Bilesenler!.Single(b => b.Ad == "Quiz 1").Puan);
        var girmeyen = notlar.Satirlar.FirstOrDefault(s => !s.SinavaGirdi);
        if (girmeyen is not null)
            Assert.Contains("Girmedi: Quiz 1", donem.Ogrenciler.Single(x => x.OgrenciNo == girmeyen.OgrenciNo).Aciklama);

        // Analiz ve sınav raporu bileşenin adını taşır
        var analiz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{sinav.Id}/analiz"))!;
        Assert.Equal(("Quiz 1", yol), (analiz.Genel.SinavAdi, analiz.Genel.Yol));
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (not düzenleme): "Her değişiklikte eski/yeni değer, kullanıcı, tarih ve gerekçe saklanır." Notlar hesaplandıktan sonra
/// eşleştirme veya kitapçık değişirse ya da cevap anahtarı yeniden kaydedilirse notu değişen öğrenciler listelenir, gerekçe istenir ve
/// her öğrencinin eski/yeni puanı not geçmişine yazılır.
/// </summary>
public class SonradanDegisiklikTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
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

    private async Task<(HttpClient Elif, int SinavId, CevapAnahtariKaydi Anahtar)> PuanlanmisSinavAsync()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Icerik("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var sinav = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!;
        var a = (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{sinav.Id}/cevap-anahtari"))!;
        var anahtar = new CevapAnahtariKaydi(25, 100, 2, true, false, [], a.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList());
        (await elif.PutAsJsonAsync($"/api/sinavlar/{sinav.Id}/cevap-anahtari", anahtar)).EnsureSuccessStatusCode();
        var d = (await elif.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{sinav.Id}/eslestirme"))!;
        foreach (var k in d.BekleyenKagitlar)
            if (k.OneriSonucId is { } oneri) await elif.PostAsJsonAsync($"/api/sinavlar/{sinav.Id}/eslestirme/eslestir", new ElleEslestir(k.Id, oneri));
            else await elif.PostAsync($"/api/sinavlar/{sinav.Id}/eslestirme/gozardi/{k.Id}", null);
        d = (await elif.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{sinav.Id}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await elif.PostAsJsonAsync($"/api/sinavlar/{sinav.Id}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await elif.PostAsync($"/api/sinavlar/{sinav.Id}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();
        return (elif, sinav.Id, anahtar);
    }

    private List<NotDegisikligi> Gecmis(int sinavId, NotDegisiklikTuru tur) =>
        uygulama.Veritabani().NotDegisiklikleri.AsNoTracking().Where(d => d.SinavId == sinavId && d.Tur == tur).ToList();

    [Fact]
    [Trait("Kabul", "K7")]
    public async Task EslestirmeSonradanDegisirse_DegisenOgrencilerGerekceyleGecmiseYazilir()
    {
        var (elif, sinavId, anahtar) = await PuanlanmisSinavAsync();
        var yol = $"/api/sinavlar/{sinavId}";

        // Aynı anahtarı yeniden kaydetmek not değiştirmez: gerekçe istenmez, geçmişe yazılmaz
        (await elif.PutAsJsonAsync($"{yol}/cevap-anahtari", anahtar)).EnsureSuccessStatusCode();
        Assert.Empty(Gecmis(sinavId, NotDegisiklikTuru.CevapAnahtari));

        // Bir öğrencinin eşleşmesi kaldırılır: sınav eşleştirme adımına döner, puanların o anki görüntüsü saklanır
        var notlar = (await elif.GetFromJsonAsync<NotListesi>($"{yol}/notlar"))!;
        var hedef = notlar.Satirlar.First(s => s.SinavaGirdi && s.HamPuan > 0);
        (await elif.PostAsync($"{yol}/eslestirme/kaldir/{hedef.SonucId}", null)).EnsureSuccessStatusCode();
        var db = uygulama.Veritabani();
        var s = db.Sinavlar.AsNoTracking().Single(x => x.Id == sinavId);
        Assert.Equal(2, s.TamamlananAdim);
        Assert.NotNull(s.PuanlamaGoruntusu);

        // Kağıt göz ardı edilip yeniden tamamlanınca öğrenci "girmedi" olur: gerekçesiz 409 ile listelenir, hiçbir şey kaydedilmez
        var kagit = (await elif.GetFromJsonAsync<EslestirmeDurumu>($"{yol}/eslestirme"))!.BekleyenKagitlar.Single();
        (await elif.PostAsync($"{yol}/eslestirme/gozardi/{kagit.Id}", null)).EnsureSuccessStatusCode();
        var onay = await elif.PostAsync($"{yol}/eslestirme/tamamla", null);
        Assert.Equal(HttpStatusCode.Conflict, onay.StatusCode);
        var liste = (await onay.Content.ReadFromJsonAsync<NotDosyasiOnayi>())!;
        var satir = Assert.Single(liste.Degisiklikler);
        Assert.Equal((hedef.OgrenciNo, hedef.HamPuan, (decimal?)null), (satir.OgrenciNo, (decimal)satir.EskiToplam!, satir.YeniToplam));
        Assert.Contains("Sınava girdi → girmedi", satir.Sorular);
        Assert.Equal(2, uygulama.Veritabani().Sinavlar.AsNoTracking().Single(x => x.Id == sinavId).TamamlananAdim);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsJsonAsync($"{yol}/eslestirme/tamamla", new GerekceIstegi("kısa"))).StatusCode); // çok kısa gerekçe kabul edilmez

        // Gerekçeyle tamamlanır: geçmişe eski puan → girmedi yazılır, görüntü silinir
        (await elif.PostAsJsonAsync($"{yol}/eslestirme/tamamla", new GerekceIstegi("Kağıt başka öğrenciye aitti, eşleşme düzeltildi"))).EnsureSuccessStatusCode();
        var g = Assert.Single(Gecmis(sinavId, NotDegisiklikTuru.Eslestirme));
        Assert.Equal((hedef.OgrenciNo, hedef.HamPuan, (decimal?)null, "Kağıt başka öğrenciye aitti, eşleşme düzeltildi"), (g.OgrenciNo, g.EskiPuan!.Value, g.YeniPuan, g.Gerekce));
        s = uygulama.Veritabani().Sinavlar.AsNoTracking().Single(x => x.Id == sinavId);
        Assert.Equal((3, (string?)null), (s.TamamlananAdim, s.PuanlamaGoruntusu));
        Assert.False((await elif.GetFromJsonAsync<NotListesi>($"{yol}/notlar"))!.Satirlar.Single(x => x.SonucId == hedef.SonucId).SinavaGirdi);

        // Kağıt yeniden eşleştirilirse öğrenci tekrar girer; değişiklik yine gerekçeyle geçmişe yazılır
        (await elif.PostAsync($"{yol}/eslestirme/gozardi/{kagit.Id}?geriAl=true", null)).EnsureSuccessStatusCode();
        (await elif.PostAsJsonAsync($"{yol}/eslestirme/eslestir", new ElleEslestir(kagit.Id, hedef.SonucId))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsync($"{yol}/eslestirme/tamamla", null)).StatusCode);
        (await elif.PostAsJsonAsync($"{yol}/eslestirme/tamamla", new GerekceIstegi("Eşleşme yeniden kontrol edilip geri alındı"))).EnsureSuccessStatusCode();
        Assert.Equal(2, Gecmis(sinavId, NotDegisiklikTuru.Eslestirme).Count);
        Assert.Equal(hedef.HamPuan, (await elif.GetFromJsonAsync<NotListesi>($"{yol}/notlar"))!.Satirlar.Single(x => x.SonucId == hedef.SonucId).HamPuan);

        // Not geçmişinde (öğrencinin satırında) iki eşleştirme değişikliği görünür
        Assert.Equal(2, (await elif.GetFromJsonAsync<NotListesi>($"{yol}/notlar"))!.Satirlar.Single(x => x.SonucId == hedef.SonucId).DegisiklikSayisi);
    }
}

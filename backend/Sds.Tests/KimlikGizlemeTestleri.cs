using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;

namespace Sds.Tests;

/// <summary>
/// Yönerge: toplu raporlarda öğrenci kimlikleri gizlenir; öğrenci bazlı analizde cevaplar, puanlar, çıktı başarısı ve yüksek /
/// orta / düşük başarıyı temsil eden örnek kâğıtlar. Bölüm başkanı ve dekanlık kimlik görmez; eğitmen kimlikli raporu indirebilir.
/// </summary>
public class KimlikGizlemeTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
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

    [Fact]
    public void MaskeliNumara_IlkUcVeSonIkiHaneKalir_TakmaAdTutarli()
    {
        Assert.Equal("213****26", KimlikGizleyici.MaskeliNo("213301026"));
        Assert.Equal("***", KimlikGizleyici.MaskeliNo("123"));
        var g = new KimlikGizleyici();
        Assert.Equal(("Öğrenci 001", "Öğrenci 002", "Öğrenci 001"), (g.Ad("1", "A"), g.Ad("2", "B"), g.Ad("1", "A")));
        var acik = new KimlikGizleyici(false);
        Assert.Equal(("213301026", "AYŞE"), (acik.No("213301026"), acik.Ad("213301026", "AYŞE")));
        Assert.Null(acik.Aciklama);
    }

    [Fact]
    [Trait("Kabul", "K9")]
    public async Task BirimRolleriKimlikGormez_EgitmenKimlikliRaporVeOgrenciRaporuIndirir_IndirmeKaydedilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var id = await NotDuzenlemesiTamamSinav(elif);

        // Eğitmen analizi kimlikli görür; örnek kâğıtlar yüksek / orta / düşük
        var a = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{id}/analiz"))!;
        Assert.False(a.KimlikGizli);
        Assert.Contains(a.Ogrenciler, o => o.OgrenciNo.All(char.IsDigit) && o.AdSoyad.Length > 0 && !o.AdSoyad.StartsWith("Öğrenci "));
        Assert.Equal(["Yuksek", "Orta", "Dusuk"], a.OrnekKagitlar!.Select(o => o.Duzey));
        Assert.Equal(Math.Round(a.Ozet.EnYuksek!.Value, 2, MidpointRounding.AwayFromZero), a.OrnekKagitlar[0].Puan);
        Assert.Equal(Math.Round(a.Ozet.EnDusuk!.Value, 2, MidpointRounding.AwayFromZero), a.OrnekKagitlar[2].Puan);

        // Bölüm başkanı aynı analizi (rapor gönderildikten sonra) kimliksiz görür
        // Rapor yalnızca tamamlanmış sınav için gönderilir (bu test not düzenleme adımında kalan sınavı tamamlanmış sayar)
        using (var vt = uygulama.Veritabani())
        {
            vt.Sinavlar.Single(s => s.Id == id).Durum = Sds.Api.Domain.SinavDurumu.Tamamlandi;
            vt.SaveChanges();
        }
        await elif.SinavRaporunuGonderAsync(id);
        var b = (await baskan.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{id}/analiz"))!;
        Assert.True(b.KimlikGizli);
        Assert.All(b.Ogrenciler, o => { Assert.Contains("*", o.OgrenciNo); Assert.StartsWith("Öğrenci ", o.AdSoyad); });
        Assert.All(b.OrnekKagitlar!, o => Assert.StartsWith("Öğrenci ", o.AdSoyad));
        Assert.Equal(a.Ozet, b.Ozet); // sayılar aynı, yalnızca kimlik gizli
        var sonuc = a.Ogrenciler.First(o => o.SinavaGirdi);
        var detay = (await baskan.GetFromJsonAsync<OgrenciAnalizi>($"/api/sinavlar/{id}/analiz/ogrenci/{sonuc.SonucId}"))!;
        Assert.Equal(("(kimlik gizli)", true), (detay.AdSoyad, detay.KimlikGizli));
        Assert.Contains("*", detay.OgrenciNo);

        // Kimlikli form ve öğrenci raporu yalnızca eğitmene
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/sinavlar/{id}/resmi-form?kimlik=acik")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/sinavlar/{id}/analiz/ogrenci/{sonuc.SonucId}/rapor")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await baskan.GetAsync($"/api/sinavlar/{id}/resmi-form")).StatusCode); // gizli form herkese

        using (var kimlikli = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/sinavlar/{id}/resmi-form?kimlik=acik"))))
        {
            Assert.Equal(sonuc.OgrenciNo, kimlikli.Worksheet("Liste").Column(2).CellsUsed().Select(c => c.GetString()).First(x => x == sonuc.OgrenciNo));
            Assert.True(kimlikli.Worksheet("Liste").Cell(9, 1).IsEmpty());
        }

        // Öğrenci performans raporu: kimlikli, puanlar ve çıktılar
        var rapor = await elif.GetAsync($"/api/sinavlar/{id}/analiz/ogrenci/{sonuc.SonucId}/rapor?bicim=xlsx");
        Assert.True(rapor.IsSuccessStatusCode, await rapor.Content.ReadAsStringAsync());
        Assert.Contains(sonuc.OgrenciNo, rapor.Content.Headers.ContentDisposition!.FileNameStar);
        using (var wb = new XLWorkbook(await rapor.Content.ReadAsStreamAsync()))
        {
            var ws = wb.Worksheet("Rapor");
            var metinler = ws.CellsUsed().Select(c => c.GetString()).ToList();
            Assert.Contains("ÖĞRENCİ PERFORMANS RAPORU", metinler);
            Assert.Contains(sonuc.OgrenciNo, metinler);
            Assert.Equal(25, metinler.Count(m => System.Text.RegularExpressions.Regex.IsMatch(m, @"^S\d+$")));
        }

        // Ekrandaki önizleme PDF döner ve indirmeden ayrı kaydedilir
        var onizleme = await elif.GetAsync($"/api/sinavlar/{id}/resmi-form?kimlik=acik&bicim=pdf&onizleme=true");
        Assert.Equal("application/pdf", onizleme.Content.Headers.ContentType!.MediaType);

        // İndirmeler ve önizlemeler işlem kaydında
        var islemler = uygulama.Veritabani().IslemKayitlari.AsNoTracking().Where(k => k.SinavId == id).Select(k => k.Islem).ToList();
        Assert.Contains("Kimlikli resmî form indirildi", islemler);
        Assert.Contains("Kimlikli resmî form önizlendi", islemler);
        Assert.Contains("Öğrenci performans raporu indirildi", islemler);
    }

    [Fact]
    public async Task IslemKayitlarinda_DersiYurutmeyenOkuyucuOgrenciKimligiGormez()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var id = await NotDuzenlemesiTamamSinav(elif);
        var ogrenci = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{id}/analiz"))!.Ogrenciler.First(o => o.SinavaGirdi);
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/notlar/{ogrenci.SonucId}/manuel", new ManuelPuanIstegi(50, "İtiraz üzerine düzeltildi"))).EnsureSuccessStatusCode();

        async Task<Sds.Api.Controllers.Yonetim.IslemKaydiSatiri> Kayit(HttpClient c) =>
            (await c.GetFromJsonAsync<Sds.Api.Controllers.Yonetim.IslemKaydiSayfasi>("/api/islem-gecmisi?kategori=Not"))!.Kayitlar
                .First(k => k.SinavId == id && k.Islem == "Puan elle düzeltildi");
        var egitmende = await Kayit(elif);
        Assert.StartsWith($"{ogrenci.OgrenciNo} {ogrenci.AdSoyad}: ", egitmende.Ayrinti);

        var baskanda = await Kayit(baskan);
        var maskeli = KimlikGizleyici.MaskeliNo(ogrenci.OgrenciNo);
        Assert.StartsWith($"{maskeli}: ", baskanda.Ayrinti);
        Assert.StartsWith($"{maskeli}: ", baskanda.Yeni);
        Assert.Contains("İtiraz üzerine düzeltildi", baskanda.Ayrinti);

        // Adla veya numarayla arama da kaydı bulmaz; indirilen belgede de kimlik yoktur
        var arama = await baskan.GetFromJsonAsync<Sds.Api.Controllers.Yonetim.IslemKaydiSayfasi>($"/api/islem-gecmisi?arama={ogrenci.OgrenciNo}");
        Assert.Empty(arama!.Kayitlar);
        Assert.NotEmpty((await elif.GetFromJsonAsync<Sds.Api.Controllers.Yonetim.IslemKaydiSayfasi>($"/api/islem-gecmisi?arama={ogrenci.OgrenciNo}"))!.Kayitlar);
        using var wb = new XLWorkbook(new MemoryStream(await baskan.GetByteArrayAsync("/api/islem-gecmisi/excel?kategori=Not")));
        var metin = string.Join("\n", wb.Worksheets.First().CellsUsed().Select(h => h.GetString()));
        Assert.Contains(maskeli, metin);
        Assert.DoesNotContain(ogrenci.OgrenciNo, metin);
        Assert.DoesNotContain(ogrenci.AdSoyad, metin);
    }

    private async Task<int> NotDuzenlemesiTamamSinav(HttpClient istemci)
    {
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Icerik("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var id = (await (await istemci.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;
        var anahtar = (await istemci.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        var kitapciklar = anahtar.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList();
        (await istemci.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [], kitapciklar))).EnsureSuccessStatusCode();
        var d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var k in d.BekleyenKagitlar)
            if (k.OneriSonucId is { } o) await istemci.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/eslestir", new ElleEslestir(k.Id, o));
            else await istemci.PostAsync($"/api/sinavlar/{id}/eslestirme/gozardi/{k.Id}", null);
        d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{id}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await istemci.PostAsJsonAsync($"/api/sinavlar/{id}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await istemci.PostAsync($"/api/sinavlar/{id}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();
        (await istemci.PostAsync($"/api/sinavlar/{id}/notlar/tamamla", null)).EnsureSuccessStatusCode();
        return id;
    }
}

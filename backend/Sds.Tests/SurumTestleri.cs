using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;

namespace Sds.Tests;

/// <summary>
/// Yönerge (güvenlik ve veri bütünlüğü): "Bologna çıktıları, cevap anahtarları, optik şablonlar ve not kuralları sürümlenir."
/// Cevap anahtarı ve optik şablon her değiştiğinde yeni sürüm saklanır; sınav okunduğu şablon sürümünü bilir.
/// </summary>
public class SurumTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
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
    [Trait("Kabul", "K5")]
    public async Task CevapAnahtari_HerDegisiklikteSurumlenir_OptikSablonSurumuSinavaYazilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        using (var hazirlik = uygulama.Veritabani())
        {
            // Dekanlık yalnızca kendi fakültesinin şablonunu düzenler: varsayılan şablon fakülteye ait olsun
            hazirlik.OptikSablonlari.Single(s => s.Varsayilan).FakulteId = hazirlik.Fakulteler.Single(f => f.Ad == BaslangicVerisi.VarsayilanFakulte).Id;
            hazirlik.SaveChanges();
        }
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Icerik("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var sinav = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!;

        // Sınav, optik dosyanın okunduğu şablon sürümünü saklar
        Assert.Equal(1, sinav.OptikSablonSurumNo);

        // İlk kayıt sürüm 1; aynı anahtarı yeniden kaydetmek yeni sürüm oluşturmaz
        var a = (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{sinav.Id}/cevap-anahtari"))!;
        var kitapciklar = a.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList();
        var kayit = new CevapAnahtariKaydi(25, 100, 2, true, false, [], kitapciklar);
        (await elif.PutAsJsonAsync($"/api/sinavlar/{sinav.Id}/cevap-anahtari", kayit)).EnsureSuccessStatusCode();
        (await elif.PutAsJsonAsync($"/api/sinavlar/{sinav.Id}/cevap-anahtari", kayit)).EnsureSuccessStatusCode();
        var surumler = (await elif.GetFromJsonAsync<List<CevapAnahtariSurumBilgisi>>($"/api/sinavlar/{sinav.Id}/cevap-anahtari/surumler"))!;
        var ilk = Assert.Single(surumler);
        Assert.Equal((1, "İlk sürüm: 25 soru, 2 kitapçık"), (ilk.SurumNo, ilk.Ozet));
        Assert.Contains("Elif", ilk.KaydedenAdi);

        // A kitapçığında 1. sorunun cevabı değiştirilir ve 3. soru iptal edilir: sürüm 2, değişenler özetlenir, eski sürüm aynen durur
        var eskiCevap = kitapciklar[0].Cevaplar[0];
        var yeniCevap = eskiCevap == "A" ? "B" : "A";
        var degisen = kitapciklar.Select(k => k.Kitapcik == 'A' ? k with { Cevaplar = [yeniCevap, .. k.Cevaplar.Skip(1)] } : k).ToList();
        (await elif.PutAsJsonAsync($"/api/sinavlar/{sinav.Id}/cevap-anahtari", kayit with
        {
            Kitapciklar = degisen, Sorular = [.. Enumerable.Range(1, 25).Select(i => new SoruPuani(i, 4, i == 3))],
        })).EnsureSuccessStatusCode();
        surumler = (await elif.GetFromJsonAsync<List<CevapAnahtariSurumBilgisi>>($"/api/sinavlar/{sinav.Id}/cevap-anahtari/surumler"))!;
        Assert.Equal([2, 1], surumler.Select(s => s.SurumNo));
        Assert.Contains("S3 iptal edildi", surumler[0].Ozet);
        Assert.Contains($"S1 (A): {eskiCevap} → {yeniCevap}", surumler[0].Ozet);
        Assert.Equal(eskiCevap, surumler[1].Anahtar!.Kitapciklar[0].Cevaplar[0]);
        Assert.True(surumler[0].Anahtar!.Sorular.Single(q => q.SoruNo == 3).Iptal);

        // Optik şablon düzenlenince yeni sürüm olur; daha önce okunan sınav eski sürüm numarasını korur
        var sablon = (await dekanlik.GetFromJsonAsync<List<OptikSablonBilgisi>>("/api/ayarlar/optik-sablonlar"))!.Single(s => s.Varsayilan);
        var alanlar = sablon.Alanlar.Select(x => x.Alan == "Cevaplar" ? x with { Bitis = (x.Bitis ?? x.Baslangic + 30) + 5 } : x).ToList();
        (await dekanlik.PutAsJsonAsync($"/api/ayarlar/optik-sablonlar/{sablon.Id}", new OptikSablonKaydi(sablon.Ad, sablon.Aciklama, alanlar))).EnsureSuccessStatusCode();
        var sablonSurumleri = (await dekanlik.GetFromJsonAsync<List<OptikSablonSurumBilgisi>>($"/api/ayarlar/optik-sablonlar/{sablon.Id}/surumler"))!;
        Assert.Equal([2, 1], sablonSurumleri.Select(s => s.SurumNo));
        Assert.NotEqual(sablonSurumleri[0].Ozet, sablonSurumleri[1].Ozet);
        Assert.Equal(2, (await dekanlik.GetFromJsonAsync<List<OptikSablonBilgisi>>("/api/ayarlar/optik-sablonlar"))!.Single(s => s.Id == sablon.Id).SurumNo);
        Assert.Equal(1, uygulama.Veritabani().Sinavlar.AsNoTracking().Single(s => s.Id == sinav.Id).OptikSablonSurumNo);
    }
}

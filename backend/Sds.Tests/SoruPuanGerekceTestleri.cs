using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (öğretim elemanı): "Açık uçlu sorularda her öğrenciye soru soru puan girer; sonradan değiştirdiği bir not için değişikliğin
/// nedenini yazar." Not dosyası yeniden yüklenince değişiklikler gerekçe ister ve not geçmişine yazılır; soru puanı ekranda tek tek
/// düzeltilebilir.
/// </summary>
public class SoruPuanGerekceTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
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

    private static MultipartFormDataContent Form(byte[] dosya, string? gerekce = null)
    {
        var f = new MultipartFormDataContent { { Icerik(dosya), "dosya", "notlar.xlsx" } };
        if (gerekce is not null) f.Add(new StringContent(gerekce), "gerekce");
        return f;
    }

    /// <summary>Örnek final not dosyasında bir öğrencinin bir soru puanını değiştirir ve başka bir öğrencinin satırını boşaltır.</summary>
    private static (byte[] Dosya, string Degisen, string Bosaltilan) Degistir(byte[] orijinal)
    {
        using var wb = new XLWorkbook(new MemoryStream(orijinal));
        var ws = wb.Worksheet(1);
        var basliklar = ws.Row(1).CellsUsed().ToDictionary(c => c.GetString().Trim().ToUpperInvariant(), c => c.Address.ColumnNumber);
        var no = basliklar["OGRENCINO"];
        var s3 = basliklar["S3"];
        var satirlar = ws.RowsUsed().Skip(1).Where(r => !r.Cell(s3).IsEmpty()).Take(2).ToList();
        var eski = satirlar[0].Cell(s3).GetValue<double>();
        satirlar[0].Cell(s3).Value = eski >= 5 ? eski - 3 : eski + 3;
        foreach (var (_, sutun) in basliklar.Where(b => b.Key.StartsWith('S') && b.Key.Length <= 3)) satirlar[1].Cell(sutun).Clear();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return (ms.ToArray(), satirlar[0].Cell(no).GetString(), satirlar[1].Cell(no).GetString());
    }

    [Fact]
    public async Task AcikUclu_YenidenYuklemeGerekceIster_SoruPuaniEkrandaDuzeltilir_GecmiseYazilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        int dersId;
        using (var db = uygulama.Veritabani()) dersId = db.Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var baslat = new MultipartFormDataContent { { new StringContent("AcikUclu"), "format" } };
        baslat.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"))), "sinifListeleri", "liste.xlsx");
        var s = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/final/dosyalar", baslat)).Content.ReadFromJsonAsync<SinavBilgisi>())!;
        var id = s.Id;
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/acik-uclu/soru-ayarlari", new SoruAyarlari(10, 100, true, []))).EnsureSuccessStatusCode();
        var orijinal = File.ReadAllBytes(Path.Combine(Ornek, "Final_Acik_Uclu_Notlar_3301751.xlsx"));

        // İlk yükleme ve değişiklik içermeyen yeniden yükleme gerekçe istemez
        Assert.True((await elif.PostAsync($"/api/sinavlar/{id}/acik-uclu/notlar", Form(orijinal))).IsSuccessStatusCode);
        Assert.True((await elif.PostAsync($"/api/sinavlar/{id}/acik-uclu/notlar", Form(orijinal))).IsSuccessStatusCode);
        using (var db = uygulama.Veritabani()) Assert.False(db.NotDegisiklikleri.Any(n => n.SinavId == id));
        var once = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!;

        // Puan değiştiren dosya: gerekçesiz ve kısa gerekçeyle 409 + değişiklik listesi; hiçbir şey kaydedilmez
        var (dosya, degisen, bosaltilan) = Degistir(orijinal);
        var red = await elif.PostAsync($"/api/sinavlar/{id}/acik-uclu/notlar", Form(dosya));
        Assert.Equal(HttpStatusCode.Conflict, red.StatusCode);
        var onay = (await red.Content.ReadFromJsonAsync<NotDosyasiOnayi>())!;
        Assert.True(onay.GerekceGerekli);
        Assert.Equal(new[] { bosaltilan, degisen }.Order().ToList(), onay.Degisiklikler.Select(d => d.OgrenciNo).Order().ToList());
        Assert.Contains(onay.Degisiklikler.Single(d => d.OgrenciNo == degisen).Sorular, x => x.StartsWith("S3: "));
        Assert.Contains("Sınava girdi → girmedi", onay.Degisiklikler.Single(d => d.OgrenciNo == bosaltilan).Sorular);
        Assert.Null(onay.Degisiklikler.Single(d => d.OgrenciNo == bosaltilan).YeniToplam);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsync($"/api/sinavlar/{id}/acik-uclu/notlar", Form(dosya, "abc"))).StatusCode);
        var hala = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!;
        Assert.Equal(once.Satirlar.Select(x => x.HamPuan), hala.Satirlar.Select(x => x.HamPuan));

        // Gerekçeyle kaydedilir; her değişen soru ayrı geçmiş kaydı olur
        var kabul = await elif.PostAsync($"/api/sinavlar/{id}/acik-uclu/notlar", Form(dosya, "İtiraz komisyonu kararıyla puanlar güncellendi"));
        Assert.True(kabul.IsSuccessStatusCode, await kabul.Content.ReadAsStringAsync());
        using (var db = uygulama.Veritabani())
        {
            var gecmis = db.NotDegisiklikleri.AsNoTracking().Where(n => n.SinavId == id).ToList();
            Assert.All(gecmis, g => Assert.Equal((NotDegisiklikTuru.NotDosyasi, "İtiraz komisyonu kararıyla puanlar güncellendi"), (g.Tur, g.Gerekce)));
            Assert.Single(gecmis, g => g.OgrenciNo == degisen && g.Kapsam == "Final S3");
            Assert.Contains(gecmis, g => g.OgrenciNo == bosaltilan && g.Kapsam == "Final (toplam)" && g.YeniPuan == null);
            Assert.False(db.SinavSonuclari.Include(x => x.Ogrenci).Single(x => x.SinavId == id && x.Ogrenci.OgrenciNo == bosaltilan).SinavaGirdi);
        }

        // Ekranda soru soru düzeltme: S3 tam puan, S5 boş
        var satir = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!.Satirlar.Single(x => x.OgrenciNo == degisen);
        string Yol(int sonucId) => $"/api/sinavlar/{id}/notlar/{sonucId}/sorular";
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(Yol(satir.SonucId), new SoruPuanlariIstegi(new() { [3] = 10 }, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(Yol(satir.SonucId), new SoruPuanlariIstegi(new() { [3] = 11 }, "Yeniden okuma sonucu"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(Yol(satir.SonucId), new SoruPuanlariIstegi(new() { [11] = 5 }, "Yeniden okuma sonucu"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(Yol(satir.SonucId), new SoruPuanlariIstegi([], "Yeniden okuma sonucu"))).StatusCode);
        var detayOnce = (await elif.GetFromJsonAsync<OgrenciAnalizi>($"/api/sinavlar/{id}/analiz/ogrenci/{satir.SonucId}"))!;
        var s5 = detayOnce.Sorular.Single(q => q.SoruNo == 5).Puan;
        var s3 = detayOnce.Sorular.Single(q => q.SoruNo == 3).Puan;
        var duzelt = await elif.PutAsJsonAsync(Yol(satir.SonucId), new SoruPuanlariIstegi(new() { [3] = 10, [5] = null }, "Kâğıt yeniden okundu: S3 tam, S5 cevapsız"));
        Assert.True(duzelt.IsSuccessStatusCode, await duzelt.Content.ReadAsStringAsync());
        var yeni = (await duzelt.Content.ReadFromJsonAsync<NotListesi>())!.Satirlar.Single(x => x.SonucId == satir.SonucId);
        Assert.Equal(satir.HamPuan - s3 + 10 - s5, yeni.HamPuan);
        var detay = (await elif.GetFromJsonAsync<OgrenciAnalizi>($"/api/sinavlar/{id}/analiz/ogrenci/{satir.SonucId}"))!;
        Assert.Equal((10m, 0m), (detay.Sorular.Single(q => q.SoruNo == 3).Puan, detay.Sorular.Single(q => q.SoruNo == 5).Puan));
        using (var db = uygulama.Veritabani())
        {
            var g = db.NotDegisiklikleri.AsNoTracking().Where(n => n.SinavId == id && n.Tur == NotDegisiklikTuru.SoruPuani).OrderBy(n => n.Kapsam).ToList();
            Assert.Equal([("Final S3", s3, (decimal?)10m), ("Final S5", s5, null)], g.Select(x => (x.Kapsam, x.EskiPuan!.Value, x.YeniPuan)).ToList());
            Assert.Contains(db.IslemKayitlari.AsNoTracking().Where(k => k.SinavId == id).Select(k => k.Islem).ToList(), i => i == "Soru puanları düzeltildi");
        }
        // Aynı değerler: değişiklik yok; sınava girmeyen öğrenci düzeltilemez
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(Yol(satir.SonucId), new SoruPuanlariIstegi(new() { [3] = 10 }, "Tekrar aynı puan"))).StatusCode);
        var girmeyen = (await elif.GetFromJsonAsync<NotListesi>($"/api/sinavlar/{id}/notlar"))!.Satirlar.Single(x => x.OgrenciNo == bosaltilan);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(Yol(girmeyen.SonucId), new SoruPuanlariIstegi(new() { [1] = 5 }, "Sonradan bulunan kâğıt"))).StatusCode);
    }

    [Fact]
    public async Task Karma_KlasikNotYenidenYukleme_GerekceIster_TestSorusuEkrandaDuzeltilemez()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        int id, sonucId;
        using (var db = uygulama.Veritabani())
        {
            var dersId = db.Dersler.Single(d => d.Kod == "3301104").Id;
            var ogr = new Ogrenci { OgrenciNo = "990330001", AdSoyad = "KARMA ÖĞRENCİ" };
            var s = new Sinav { DersId = dersId, Tur = SinavTuru.Butunleme, Format = SinavFormati.Karma, SoruSayisi = 2, KlasikSoruSayisi = 1,
                MaksimumPuan = 100, TamamlananAdim = 4, KlasikNotlarYuklendi = true };
            s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 50 });
            s.Sorular.Add(new SinavSorusu { SoruNo = 2, Puan = 50, Klasik = true });
            var sonuc = new SinavSonucu { Ogrenci = ogr, Eslesme = EslesmeDurumu.Otomatik, HamPuan = 80,
                SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = 50, DogruMu = true }, new SoruCevabi { SoruNo = 2, Puan = 30, DogruMu = false }] };
            s.Sonuclar.Add(sonuc);
            db.Sinavlar.Add(s);
            await db.SaveChangesAsync();
            (id, sonucId) = (s.Id, sonuc.Id);
        }
        byte[] Dosya(int puan)
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet("Notlar");
            ws.Cell(1, 1).Value = "OGRENCINO"; ws.Cell(1, 2).Value = "ADSOYAD"; ws.Cell(1, 3).Value = "S2";
            ws.Cell(2, 1).Value = "990330001"; ws.Cell(2, 2).Value = "KARMA ÖĞRENCİ"; ws.Cell(2, 3).Value = puan;
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        Assert.True((await elif.PostAsync($"/api/sinavlar/{id}/klasik/notlar", Form(Dosya(30)))).IsSuccessStatusCode); // değişiklik yok
        var red = await elif.PostAsync($"/api/sinavlar/{id}/klasik/notlar", Form(Dosya(40)));
        Assert.Equal(HttpStatusCode.Conflict, red.StatusCode);
        Assert.Equal(["S2: 30 → 40"], (await red.Content.ReadFromJsonAsync<NotDosyasiOnayi>())!.Degisiklikler.Single().Sorular);
        Assert.True((await elif.PostAsync($"/api/sinavlar/{id}/klasik/notlar", Form(Dosya(40), "Klasik soru yeniden değerlendirildi"))).IsSuccessStatusCode);
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal(90m, db.SinavSonuclari.Single(x => x.Id == sonucId).HamPuan);
            var g = db.NotDegisiklikleri.AsNoTracking().Single(n => n.SinavId == id);
            Assert.Equal(("Bütünleme S2", 30m, (decimal?)40m, NotDegisiklikTuru.NotDosyasi), (g.Kapsam, g.EskiPuan!.Value, g.YeniPuan, g.Tur));
        }

        // Ekranda: test sorusu düzeltilemez, klasik soru düzeltilir
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/notlar/{sonucId}/sorular", new SoruPuanlariIstegi(new() { [1] = 40 }, "Test sorusu deneme"))).StatusCode);
        var ok = await elif.PutAsJsonAsync($"/api/sinavlar/{id}/notlar/{sonucId}/sorular", new SoruPuanlariIstegi(new() { [2] = 45 }, "Kısmi puan artırıldı"));
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());
        using (var db = uygulama.Veritabani()) Assert.Equal(95m, db.SinavSonuclari.Single(x => x.Id == sonucId).HamPuan);
    }

    [Fact]
    public async Task CoktanSecmeli_SoruPuaniEkrandaDuzeltilemez()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        int id, sonucId;
        using (var db = uygulama.Veritabani())
        {
            var s = new Sinav { DersId = db.Dersler.Single(d => d.Kod == "3302205").Id, Tur = SinavTuru.Butunleme, Format = SinavFormati.CoktanSecmeli, SoruSayisi = 1, MaksimumPuan = 100, TamamlananAdim = 4 };
            s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
            var sonuc = new SinavSonucu { Ogrenci = new Ogrenci { OgrenciNo = "990330002", AdSoyad = "TEST ÖĞRENCİ" }, Eslesme = EslesmeDurumu.Otomatik, HamPuan = 100 };
            s.Sonuclar.Add(sonuc);
            db.Sinavlar.Add(s);
            db.DersEgitmenleri.Add(new DersEgitmen { DersId = s.DersId, KullaniciId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id, Gorev = EgitmenGorevi.Yardimci });
            await db.SaveChangesAsync();
            (id, sonucId) = (s.Id, sonuc.Id);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/notlar/{sonucId}/sorular", new SoruPuanlariIstegi(new() { [1] = 50 }, "Deneme gerekçesi"))).StatusCode);
    }
}

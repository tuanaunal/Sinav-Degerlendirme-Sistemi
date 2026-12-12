using System.Net;
using System.Net.Http.Json;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Sds.Tests;

/// <summary>
/// Yönerge: yönetici dönemleri açar, kapatır, arşivler; arşivdeki dönemler yeni ayarlardan etkilenmez; dönem değerlendirmesinde önceki
/// dönemlerle karşılaştırma yapılır ve değişen çıktı tanımları belirtilir.
/// </summary>
public class ArsivKarsilastirmaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Kod = "9990271";

    /// <summary>
    /// Aynı kodlu ders üç dönemde: 2027-2028 Güz (ÖÇ1 eski tanım, yönetmelik planı), 2028-2029 Güz (ÖÇ1 yeni tanım + ÖÇ2, plan Vize 30 /
    /// Final 70) ve 2029-2030 Güz (henüz değerlendirilmedi). Her dönemde 4 öğrenci, tek soru ÖÇ1'i ölçer.
    /// </summary>
    private async Task<(int Eski, int Yeni, int Sonraki, int EskiDonemId, int EskiVize)> Hazirla()
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var bolumId = db.Bolumler.OrderBy(b => b.Id).First().Id;
        var donemler = new[] { "2027-2028", "2028-2029", "2029-2030" }.Select(y => new AkademikDonem { AkademikYil = y, Donem = Donem.Guz }).ToList();
        db.AkademikDonemler.AddRange(donemler);
        var ogrenciler = Enumerable.Range(1, 4).Select(i => new Ogrenci { OgrenciNo = $"99027100{i}", AdSoyad = $"ARŞİV ÖĞRENCİ {i}" }).ToList();

        Ders Ders(string yil, string ocAciklama)
        {
            var d = new Ders { Kod = Kod, Ad = "Arşiv Test Dersi", AkademikYil = yil, Donem = Donem.Guz, Sinif = 2, BolumId = bolumId };
            d.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
            d.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = 1, Aciklama = ocAciklama });
            return d;
        }
        Sinav Sinav(Ders d, SinavTuru tur, decimal[] puanlar)
        {
            var s = new Sinav { Ders = d, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
            s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
            s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = d.OgrenmeCiktilari[0], SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
            for (var i = 0; i < puanlar.Length; i++)
                s.Sonuclar.Add(new SinavSonucu { Ogrenci = ogrenciler[i], Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = puanlar[i],
                    SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = puanlar[i] }] });
            return s;
        }
        var eski = Ders("2027-2028", "Algoritma tasarlar.");
        var yeni = Ders("2028-2029", "Algoritma tasarlar ve analiz eder.");
        yeni.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = 2, Aciklama = "Yeni eklenen çıktı." });
        yeni.Bilesenler.Add(new DegerlendirmeBileseni { Tur = BilesenTuru.Vize, Ad = "Vize", Agirlik = 30, SiraNo = 1 });
        yeni.Bilesenler.Add(new DegerlendirmeBileseni { Tur = BilesenTuru.Final, Ad = "Final", Agirlik = 70, SiraNo = 2 });
        var sonraki = Ders("2029-2030", "Algoritma tasarlar ve analiz eder.");
        var eskiVize = Sinav(eski, SinavTuru.Vize, [50, 60, 40, 50]);
        db.Sinavlar.AddRange(eskiVize, Sinav(eski, SinavTuru.Final, [40, 50, 30, 40]),
            Sinav(yeni, SinavTuru.Vize, [70, 80, 60, 70]), Sinav(yeni, SinavTuru.Final, [60, 70, 50, 60]));
        db.Dersler.AddRange(eski, yeni, sonraki);
        await db.SaveChangesAsync();
        return (eski.Id, yeni.Id, sonraki.Id, donemler[0].Id, eskiVize.Id);
    }

    [Fact]
    [Trait("Kabul", "K3")]
    [Trait("Kabul", "K7")]
    public async Task DonemArsivlenir_SaltOkunur_OncekiDonemlerleKarsilastirilir()
    {
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var (eski, yeni, sonraki, eskiDonem, eskiVize) = await Hazirla();
        Task<HttpResponseMessage> Durum(string d) => dekanlik.PostAsJsonAsync($"/api/tanimlar/donemler/{eskiDonem}/durum", new { durum = d });

        // Yalnızca yönetici (bölüm başkanı değiştiremez); açık dönem doğrudan arşivlenemez; güncel dönem kapatılamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync($"/api/tanimlar/donemler/{eskiDonem}/durum", new { durum = "Kapali" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Durum("Arsiv")).StatusCode);
        var guncel = (await dekanlik.GetFromJsonAsync<List<DonemBilgisi>>("/api/tanimlar/donemler"))!.Single(d => d.Guncel);
        Assert.Equal(HttpStatusCode.BadRequest, (await dekanlik.PostAsJsonAsync($"/api/tanimlar/donemler/{guncel.Id}/durum", new { durum = "Kapali" })).StatusCode);

        // Kapalı dönem: yeni ders açılmaz, mevcut derste düzeltme yapılabilir; yeniden açılabilir
        Assert.True((await Durum("Kapali")).IsSuccessStatusCode);
        var yeniDers = await elif.PostAsJsonAsync("/api/dersler", new YeniDers("ARS9001", "Kapalı Dönem Dersi", "2027-2028", Donem.Guz, OgretimTuru.NormalOgretim, 2));
        Assert.Equal(HttpStatusCode.BadRequest, yeniDers.StatusCode);
        Assert.Contains("kapatıldı", await yeniDers.Content.ReadAsStringAsync());
        Assert.True((await elif.PutAsJsonAsync($"/api/sinavlar/{eskiVize}/degerlendirme", new DegerlendirmeKaydi("Kapalı dönemde düzeltme."))).IsSuccessStatusCode);

        // Arşiv: geri açılmaz, ders ve sınav üzerindeki her değişiklik reddedilir; okuma ve raporlar serbest
        Assert.True((await Durum("Arsiv")).IsSuccessStatusCode);
        var bilgi = (await dekanlik.GetFromJsonAsync<List<DonemBilgisi>>("/api/tanimlar/donemler"))!.Single(d => d.Id == eskiDonem);
        Assert.Equal("Arsiv", bilgi.Durum);
        Assert.False(string.IsNullOrEmpty(bilgi.DurumuDegistiren));
        Assert.NotNull(bilgi.DurumTarihi);
        Assert.Equal(HttpStatusCode.BadRequest, (await Durum("Acik")).StatusCode);
        var red = await elif.PutAsJsonAsync($"/api/sinavlar/{eskiVize}/degerlendirme", new DegerlendirmeKaydi("Arşivde değişiklik denemesi."));
        Assert.Equal(HttpStatusCode.Conflict, red.StatusCode);
        Assert.Contains("salt okunur", await red.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await elif.DeleteAsync($"/api/sinavlar/{eskiVize}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.DeleteAsync($"/api/dersler/{eski}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsJsonAsync($"/api/dersler/{eski}/onlemler",
            new OnlemKaydi("Genel", null, "Arşiv sorunu", "Arşiv önlemi"))).StatusCode);
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal("Kapalı dönemde düzeltme.", db.Sinavlar.Single(s => s.Id == eskiVize).DegerlendirmeMetni);
            Assert.True(db.Dersler.Any(d => d.Id == eski));
        }
        var detay = (await elif.GetFromJsonAsync<DersDetayi>($"/api/dersler/{eski}"))!;
        Assert.Equal(("Arsiv", false), (detay.DonemDurumu, detay.Duzenleyebilir));
        Assert.True((await elif.GetAsync($"/api/dersler/{eski}/donem")).IsSuccessStatusCode);
        Assert.True((await elif.GetAsync($"/api/sinavlar/{eskiVize}/analiz/rapor?bicim=docx")).IsSuccessStatusCode);
        // Arşivlenmemiş dönemin dersi etkilenmez
        Assert.True((await elif.PutAsJsonAsync($"/api/sinavlar/{(uygulama.Veritabani().Sinavlar.First(s => s.DersId == yeni).Id)}/degerlendirme",
            new DegerlendirmeKaydi("Yeni dönem metni."))).IsSuccessStatusCode);

        // Karşılaştırma: üç dönem, değerlendirilenlerin sonuçları dönem analiziyle aynı, fark önceki döneme göre
        // Raporu gönderilmeyen dönemlerin sonuçları bölüm başkanına kapalıdır; nedeni notta yazar
        var kapali = (await baskan.GetFromJsonAsync<KarsilastirmaYaniti>($"/api/dersler/{yeni}/karsilastirma"))!;
        Assert.All(kapali.Donemler, d => Assert.Null(d.Ortalama));
        Assert.All(kapali.Ciktilar.SelectMany(c => c.Degerler), c => Assert.Null(c.Basari));
        Assert.Contains(kapali.Notlar, n => n.Contains("gönderilmedi"));
        using (var vt = uygulama.Veritabani())
        {
            foreach (var d in vt.Dersler.Where(d => d.Id == eski || d.Id == yeni)) d.DonemRaporDurumu = RaporDurumu.Onaylandi;
            vt.SaveChanges();
        }
        var k = (await baskan.GetFromJsonAsync<KarsilastirmaYaniti>($"/api/dersler/{yeni}/karsilastirma"))!;
        Assert.Equal([eski, yeni, sonraki], k.Donemler.Select(d => d.DersId).ToList());
        var eskiAnaliz = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{eski}/donem"))!;
        var yeniAnaliz = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{yeni}/donem"))!;
        var (d0, d1, d2) = (k.Donemler[0], k.Donemler[1], k.Donemler[2]);
        Assert.Equal((eskiAnaliz.Ozet.AgirlikliOrtalama, "Arsiv", true), (d0.Ortalama, d0.DonemDurumu, d0.PlanFarkli));
        Assert.Equal((yeniAnaliz.Ozet.AgirlikliOrtalama, true, false), (d1.Ortalama, d1.Secili, d1.PlanFarkli));
        Assert.Equal(Math.Round(yeniAnaliz.Ozet.AgirlikliOrtalama!.Value - eskiAnaliz.Ozet.AgirlikliOrtalama!.Value, 2), d1.OrtalamaFarki);
        Assert.False(d2.Degerlendirildi);
        Assert.Equal("Vize %30, Final %70", d1.Plan);

        // Değişen çıktı tanımları belirtilir
        var oc1 = k.Ciktilar.Single(c => c.SiraNo == 1);
        Assert.Equal("Algoritma tasarlar ve analiz eder.", oc1.Aciklama);
        Assert.Equal((true, eskiAnaliz.Ciktilar[0].DonemBasarisi), (oc1.Degerler[0].TanimDegisti, oc1.Degerler[0].Basari));
        Assert.False(oc1.Degerler[2].TanimDegisti);
        Assert.True(k.Ciktilar.Single(c => c.SiraNo == 2).Degerler[0].Tanimsiz);
        Assert.Contains(k.Notlar, n => n.Contains("ÖÇ1 tanımı 2027-2028 Güz döneminde farklıydı"));
        Assert.Contains(k.Notlar, n => n.Contains("ÖÇ2 2027-2028 Güz döneminde tanımlı değildi"));
        Assert.Contains(k.Notlar, n => n.Contains("Değerlendirme planı 2027-2028 Güz döneminde farklıydı"));

        // Rapor
        using var doc = WordprocessingDocument.Open(new MemoryStream(await baskan.GetByteArrayAsync($"/api/dersler/{yeni}/karsilastirma/rapor?bicim=docx")), false);
        var metin = string.Join("\n", doc.MainDocumentPart!.Document.Body!.Descendants<W.Paragraph>().Select(p => p.InnerText));
        Assert.Contains("DÖNEM SONUÇLARI", metin);
        Assert.Contains("ÖNCEKİ DÖNEMLERLE KARŞILAŞTIRMA", string.Concat(doc.MainDocumentPart.HeaderParts.Select(h => h.Header.InnerText)));
        Assert.Contains("(tanım farklı)", metin);
        Assert.Contains("2027-2028 Güz [arşiv]", metin);
        Assert.Contains("Değerlendirilmedi", metin);
        Assert.DoesNotContain("990271001", metin);
    }
}

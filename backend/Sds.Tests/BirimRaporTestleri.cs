using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Sds.Tests;

/// <summary>
/// Yönerge: bölüm başkanı bölüm raporlarını ve değerlendirmelerin tamamlanmasını izler; dekanlık fakülte/bölüm raporlarını izler;
/// bölüm ve fakülte raporları PDF, Excel ve Word olarak indirilebilir; bölüm başkanı başka bölümlere erişemez.
/// </summary>
public class BirimRaporTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Yil = "2031-2032";
    private static readonly CultureInfo Tr = new("tr-TR");

    /// <summary>
    /// Bölüm başkanının bölümünde iki ders: A tamamlanmış (vize + final, eşleştirme, PÇ katkısı), B eksik (eğitmen yok, vize
    /// girişi 2. adımda, ödev notu yok). Aynı fakültede ikinci bir bölümde C dersi.
    /// </summary>
    private async Task<(int A, int B, int C, int DigerBolum)> Hazirla()
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var bolumId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).BolumId!.Value;
        var fakulteId = db.Bolumler.Single(b => b.Id == bolumId).FakulteId;
        var diger = new Bolum { FakulteId = fakulteId, Ad = "Rapor Test Bölümü" };
        db.Bolumler.Add(diger);

        var a = new Ders { Kod = "9990261", Ad = "Tamam Dersi", AkademikYil = Yil, Donem = Donem.Guz, Sinif = 2, BolumId = bolumId,
            DonemRaporDurumu = RaporDurumu.Gonderildi }; // dönem raporu bölüm başkanlığına gönderilmiş
        a.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        var oc = new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Tamam dersi çıktısı." };
        a.OgrenmeCiktilari.Add(oc);
        var ogrenciler = Enumerable.Range(1, 4).Select(i => new Ogrenci { OgrenciNo = $"99026100{i}", AdSoyad = $"BİRİM ÖĞRENCİ {i}" }).ToList();
        Sinav Sinav(Ders d, SinavTuru tur, decimal[] puanlar, bool tamam = true)
        {
            var s = new Sinav { Ders = d, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100,
                Durum = tamam ? SinavDurumu.Tamamlandi : SinavDurumu.Taslak, TamamlananAdim = tamam ? 5 : 2 };
            s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
            if (tamam && d.OgrenmeCiktilari.Count > 0)
                s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = d.OgrenmeCiktilari[0], SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
            for (var i = 0; i < puanlar.Length; i++)
                s.Sonuclar.Add(new SinavSonucu { Ogrenci = ogrenciler[i], Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = puanlar[i],
                    SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = puanlar[i] }] });
            return s;
        }
        db.Sinavlar.AddRange(Sinav(a, SinavTuru.Vize, [80, 70, 60, 50]), Sinav(a, SinavTuru.Final, [90, 60, 55, 45]));

        var b = new Ders { Kod = "9990262", Ad = "Eksik Dersi", AkademikYil = Yil, Donem = Donem.Guz, Sinif = 3, BolumId = bolumId };
        b.Bilesenler.Add(new DegerlendirmeBileseni { Tur = BilesenTuru.Vize, Ad = "Vize", Agirlik = 40, SiraNo = 1 });
        b.Bilesenler.Add(new DegerlendirmeBileseni { Tur = BilesenTuru.Odev, Ad = "Ödev", Agirlik = 20, SiraNo = 2 });
        b.Bilesenler.Add(new DegerlendirmeBileseni { Tur = BilesenTuru.Final, Ad = "Final", Agirlik = 40, SiraNo = 3 });
        db.Sinavlar.Add(Sinav(b, SinavTuru.Vize, [50], tamam: false));

        var c = new Ders { Kod = "9990263", Ad = "Diğer Bölüm Dersi", AkademikYil = Yil, Donem = Donem.Bahar, Sinif = 1, Bolum = diger };
        c.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        db.Dersler.AddRange(a, b, c);

        // A'nın ÖÇ1'i bölümün PÇ31'ine katkı verir (düzey 3)
        var pc = new ProgramCiktisi { BolumId = bolumId, SiraNo = 31, Aciklama = "Rapor test program çıktısı." };
        db.ProgramCiktilari.Add(pc);
        db.CiktiKatkilari.Add(new CiktiKatkisi { OgrenmeCiktisi = oc, ProgramCiktisi = pc, Duzey = 3 });
        await db.SaveChangesAsync();
        return (a.Id, b.Id, c.Id, diger.Id);
    }

    private static string WordMetni(byte[] icerik)
    {
        using var doc = WordprocessingDocument.Open(new MemoryStream(icerik), false);
        return string.Join("\n", doc.MainDocumentPart!.Document.Body!.Descendants<W.Paragraph>().Select(p => p.InnerText));
    }

    [Fact]
    [Trait("Kabul", "K1")]
    [Trait("Kabul", "K9")]
    public async Task BolumRaporu_TamamlanmaTakibi_FakulteRaporu_Indirme()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var (a, b, c, digerBolum) = await Hazirla();

        // Öğretim elemanı birim raporunu göremez
        Assert.Equal(HttpStatusCode.Forbidden, (await elif.GetAsync($"/api/birim/rapor?akademikYil={Yil}")).StatusCode);

        // Bölüm başkanı: kendi bölümü, iki ders; A tamam, B eksik
        var r = (await baskan.GetFromJsonAsync<BirimRaporu>($"/api/birim/rapor?akademikYil={Yil}"))!;
        Assert.Equal((2, 1), (r.Genel.DersSayisi, r.Genel.TamamlananDers));
        Assert.Single(r.Bolumler);
        Assert.DoesNotContain(r.Dersler, d => d.DersId == c);
        var da = r.Dersler.Single(d => d.DersId == a);
        Assert.True(da.Tamamlandi);
        Assert.Equal(100, da.TamamlanmaYuzdesi);
        var db = r.Dersler.Single(d => d.DersId == b);
        Assert.False(db.Tamamlandi);
        var eksikler = db.Kalemler.Where(k => !k.Tamam).Select(k => $"{k.Ad}|{k.Ayrinti}").ToList();
        Assert.Equal(["Öğretim elemanı|Atanmadı", "Vize sınavı|giriş 2/5 adımda", "Ödev notları|girilmedi", "Final sınavı|girilmedi",
            "Soru–çıktı eşleştirmesi|tamamlanan sınav yok", "Dönem değerlendirmesi|harf notları oluşmadı",
            "Rapor bölüm başkanlığına gönderildi|taslak"], eksikler);
        Assert.Equal(0, db.TamamlanmaYuzdesi);

        // Sonuçlar dersin dönem değerlendirmesiyle aynı
        var donem = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{a}/donem"))!;
        Assert.Equal((donem.Ozet.Toplam, donem.Ozet.AgirlikliOrtalama, donem.Ozet.BasariOrani), (da.OgrenciSayisi!.Value, da.Ortalama, da.BasariOrani));
        Assert.Equal((4, donem.Ozet.AgirlikliOrtalama), (r.Genel.OgrenciSayisi, r.Genel.Ortalama));
        var pc = r.ProgramCiktilari.Single(p => p.SiraNo == 31);
        Assert.Equal((1, donem.Ciktilar[0].DonemBasarisi), (pc.DersSayisi, pc.Ortalama));

        // Dönem süzgeci ve hatalı istekler; başka bölüm erişilemez
        Assert.Empty((await baskan.GetFromJsonAsync<BirimRaporu>($"/api/birim/rapor?akademikYil={Yil}&donem=Bahar"))!.Dersler);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.GetAsync($"/api/birim/rapor?akademikYil={Yil}&donem=Kis")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync($"/api/birim/rapor?akademikYil={Yil}&bolumId={digerBolum}")).StatusCode);

        // Dekanlık: fakültenin tüm bölümleri; tek bölüm seçilebilir
        var f = (await dekanlik.GetFromJsonAsync<BirimRaporu>($"/api/birim/rapor?akademikYil={Yil}"))!;
        Assert.Contains(f.Dersler, d => d.DersId == c);
        Assert.True(f.Bolumler.Count >= 2);
        Assert.Equal(f.Genel.DersSayisi, f.Bolumler.Sum(x => x.DersSayisi));
        var tek = (await dekanlik.GetFromJsonAsync<BirimRaporu>($"/api/birim/rapor?akademikYil={Yil}&bolumId={digerBolum}"))!;
        Assert.Equal(("Rapor Test Bölümü Bölümü", 1), (tek.Kapsam, tek.Dersler.Count));

        // Bölümleri İzleme: dekanlık bölümün öğretim elemanlarını görür; bölüm başkanı başka bölümünkini göremez
        var bolumId = uygulama.Veritabani().Dersler.Single(d => d.Id == a).BolumId;
        var hocalar = (await dekanlik.GetFromJsonAsync<List<BolumHocasi>>($"/api/birim/bolumler/{bolumId}/ogretim-elemanlari?akademikYil={Yil}"))!;
        Assert.True(hocalar[0].Baskan);
        Assert.Equal(["9990261 Tamam Dersi"], hocalar.Single(h => h.Eposta == "elif.yildirim@selcuk.edu.tr").Dersler);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync($"/api/birim/bolumler/{digerBolum}/ogretim-elemanlari")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await elif.GetAsync($"/api/birim/bolumler/{bolumId}/ogretim-elemanlari")).StatusCode);

        // Ekran tercihi: hesapta saklanır, yetkiyi değiştirmez; yalnızca dekanlık seçer
        Assert.True((await dekanlik.GetFromJsonAsync<KullaniciBilgisi>("/api/auth/ben"))!.BolumIzleme);
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.PutAsJsonAsync("/api/auth/ekran-tercihi", new EkranTercihi(false))).StatusCode);
        Assert.False((await dekanlik.GetFromJsonAsync<KullaniciBilgisi>("/api/auth/ben"))!.BolumIzleme);
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.GetAsync($"/api/birim/rapor?akademikYil={Yil}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PutAsJsonAsync("/api/auth/ekran-tercihi", new EkranTercihi(false))).StatusCode);

        // İndirme: üç biçim, ortak üst bilgi, ekrandaki değerler, eksik adımlar
        var pdf = await baskan.GetAsync($"/api/birim/rapor/indir?akademikYil={Yil}");
        Assert.True(pdf.IsSuccessStatusCode, await pdf.Content.ReadAsStringAsync());
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        var word = WordMetni(await baskan.GetByteArrayAsync($"/api/birim/rapor/indir?akademikYil={Yil}&bicim=docx"));
        foreach (var metin in new[] { "Akademik Yıl", Yil, "Güz ve Bahar", "Tüm dersler (2)", "Değerlendirmelerin Tamamlanma Takibi".ToUpper(Tr),
                     "Ödev notları (girilmedi)", "Atanmadı", r.Genel.Ortalama!.Value.ToString("0.##", Tr), "PÇ31" })
            Assert.Contains(metin, word);
        Assert.DoesNotContain("990261001", word);
        using (var wb = new XLWorkbook(new MemoryStream(await dekanlik.GetByteArrayAsync($"/api/birim/rapor/indir?akademikYil={Yil}&bicim=xlsx"))))
        {
            var hucreler = wb.Worksheet("Rapor").CellsUsed().Select(x => x.GetString()).ToList();
            Assert.Contains("FAKÜLTE RAPORU", hucreler);
            Assert.Contains("Tüm bölümler", hucreler);
            Assert.Contains("Rapor Test Bölümü", hucreler);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.GetAsync($"/api/birim/rapor/indir?bicim=rtf")).StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge: tekrar kullanılan soruların geçmiş başarısı soru bankasında izlenir; erişim ve gizlilik kurallarına uyulur.
/// </summary>
public class SoruBankasiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Kod = "9990281";

    /// <summary>
    /// Aynı kodlu ders iki dönemde. Eski vize: S1 "dizinin en büyük elemanı" (ort. %60), S2 "yığın" (ort. %80). Yeni vize: S1 aynı yığın
    /// sorusu numarasıyla yazılmış (ort. %50), S2 en büyük eleman sorusunun biraz değiştirilmiş hâli (ort. %70), S3 metinsiz.
    /// </summary>
    private async Task<(int EskiDers, int YeniDers, int EskiSinav, int YeniSinav)> Hazirla()
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var bolumId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).BolumId!.Value;
        var ogrenciler = Enumerable.Range(1, 4).Select(i => new Ogrenci { OgrenciNo = $"99028100{i}", AdSoyad = $"BANKA ÖĞRENCİ {i}" }).ToList();
        Ders Ders(string yil)
        {
            var d = new Ders { Kod = Kod, Ad = "Banka Test Dersi", AkademikYil = yil, Donem = Donem.Guz, Sinif = 2, BolumId = bolumId };
            d.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
            d.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Bir." });
            d.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = 2, Aciklama = "İki." });
            return d;
        }
        Sinav Sinav(Ders d, decimal[][] puanlar, string?[] metinler)
        {
            var s = new Sinav { Ders = d, Tur = SinavTuru.Vize, Format = SinavFormati.AcikUclu, SoruSayisi = puanlar.Length, MaksimumPuan = 10 * puanlar.Length,
                Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
            for (var q = 0; q < puanlar.Length; q++)
            {
                s.Sorular.Add(new SinavSorusu { SoruNo = q + 1, Puan = 10 });
                s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = d.OgrenmeCiktilari[q % 2], SoruNo = q + 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
                if (metinler[q] is { } m) db.SoruMetinleri.Add(new SoruMetni { Sinav = s, SoruNo = q + 1, Metin = m });
            }
            for (var i = 0; i < 4; i++)
                s.Sonuclar.Add(new SinavSonucu
                {
                    Ogrenci = ogrenciler[i], Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = puanlar.Sum(p => p[i]),
                    SoruCevaplari = puanlar.Select((p, q) => new SoruCevabi { SoruNo = q + 1, Puan = p[i] }).ToList(),
                });
            return s;
        }
        var eski = Ders("2032-2033");
        var yeni = Ders("2033-2034");
        var eskiSinav = Sinav(eski, [[6, 6, 6, 6], [8, 8, 8, 8]],
            ["Bir dizinin en büyük elemanını bulan algoritmayı yazınız.", "Yığın (stack) veri yapısını açıklayınız."]);
        var yeniSinav = Sinav(yeni, [[5, 5, 5, 5], [7, 7, 7, 7], [9, 9, 9, 9]],
            ["1) Yığın (stack) veri yapısını açıklayınız!", "Bir dizinin en büyük elemanını bulan bir algoritma yazınız.", null]);
        db.Sinavlar.AddRange(eskiSinav, yeniSinav);
        await db.SaveChangesAsync();
        return (eski.Id, yeni.Id, eskiSinav.Id, yeniSinav.Id);
    }

    [Fact]
    public async Task TekrarKullanilanSoru_GecmisBasarisi_Izlenir_MetinGizliligi()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        var (eskiDers, yeniDers, eskiSinav, yeniSinav) = await Hazirla();
        string Yol(int s) => $"/api/soru-bankasi/sinavlar/{s}";

        // Eski sınavın iki sorusu bankaya eklenir
        var ilk = await elif.PostAsJsonAsync(Yol(eskiSinav), new[] { new BankayaEkle(1), new BankayaEkle(2, Konu: "Yığın") });
        Assert.True(ilk.IsSuccessStatusCode, await ilk.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync(Yol(eskiSinav), new[] { new BankayaEkle(1) })).StatusCode);
        int enBuyuk, yigin;
        using (var db = uygulama.Veritabani())
        {
            var b = db.BankaSorulari.AsNoTracking().Where(x => x.DersKodu == Kod).ToList();
            Assert.Equal(2, b.Count);
            enBuyuk = b.Single(x => x.Metin.Contains("en büyük")).Id;
            yigin = b.Single(x => x.Metin.Contains("Yığın")).Id;
        }

        // Yeni sınav: S1 aynı metin (numara ve noktalama farkı), S2 benzer metin, S3 metinsiz
        var durum = (await elif.GetFromJsonAsync<SinavBankaDurumu>(Yol(yeniSinav)))!;
        var (s1, s2, s3) = (durum.Sorular[0], durum.Sorular[1], durum.Sorular[2]);
        Assert.Equal((yigin, true, 1), (s1.Oneri!.BankaSorusuId, s1.Oneri.Ayni, s1.Oneri.KullanimSayisi));
        Assert.Equal(80, s1.Oneri.OrtalamaBasari);
        Assert.Equal((enBuyuk, false), (s2.Oneri!.BankaSorusuId, s2.Oneri.Ayni));
        Assert.True(s2.Oneri.Benzerlik is >= SoruBankasiController.BenzerlikEsigi and < 1);
        Assert.Null(s3.Oneri);
        Assert.Null(s3.Metin);

        // S1 metniyle eklenince mevcut soruya bağlanır; S2 öneriyle bağlanır; S3 metin ister
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync(Yol(yeniSinav), new[] { new BankayaEkle(3) })).StatusCode);
        var ekle = await elif.PostAsJsonAsync(Yol(yeniSinav), new[] { new BankayaEkle(1), new BankayaEkle(2, BankaSorusuId: enBuyuk), new BankayaEkle(3, "Kuyruk veri yapısını açıklayınız.") });
        Assert.True(ekle.IsSuccessStatusCode, await ekle.Content.ReadAsStringAsync());
        var sonra = (await ekle.Content.ReadFromJsonAsync<SinavBankaDurumu>())!;
        Assert.Equal([yigin, enBuyuk], sonra.Sorular.Take(2).Select(x => x.Banka!.Id).ToList());

        // Banka: geçmiş başarı her kullanımın analizinden; düşüş uyarısı
        var banka = (await elif.GetFromJsonAsync<BankaListesi>($"/api/soru-bankasi/dersler/{yeniDers}"))!;
        Assert.True(banka.MetinGorunur);
        Assert.Equal(3, banka.Sorular.Count);
        var y = banka.Sorular.Single(x => x.Id == yigin);
        Assert.Equal((2, 65m, 50m, -30m, "Yığın"), (y.KullanimSayisi, y.OrtalamaBasari!.Value, y.SonBasari!.Value, y.Degisim!.Value, y.Konu));
        Assert.Equal(["2032-2033 Güz", "2033-2034 Güz"], y.Kullanimlar.Select(k => k.Donem).ToList());
        Assert.Equal([2, 1], y.Kullanimlar.Select(k => k.SoruNo).ToList());
        Assert.Contains(y.Uyarilar, u => u.Contains("30 puan düştü"));
        Assert.Equal(["ÖÇ1", "ÖÇ2"], y.Ciktilar);
        var e = banka.Sorular.Single(x => x.Id == enBuyuk);
        Assert.Equal((60m, 70m, 10m), (e.Kullanimlar[0].Basari!.Value, e.Kullanimlar[1].Basari!.Value, e.Degisim!.Value));
        Assert.Contains("en büyük", e.Metin);

        // Raporu gönderilmemiş sınavların soru istatistikleri bölüm başkanına kapalıdır
        var taslakken = (await baskan.GetFromJsonAsync<BankaListesi>($"/api/soru-bankasi/dersler/{yeniDers}"))!;
        Assert.All(taslakken.Sorular.SelectMany(s => s.Kullanimlar), k => Assert.Null(k.Basari));

        // Gizlilik: bölüm başkanı istatistikleri görür, metni göremez; sınav işlemleri ve düzenleme yalnızca eğitmene
        await elif.SinavRaporunuGonderAsync(yeniSinav);
        var bb = (await baskan.GetFromJsonAsync<BankaListesi>($"/api/soru-bankasi/dersler/{yeniDers}"))!;
        Assert.False(bb.MetinGorunur);
        Assert.All(bb.Sorular, s => Assert.Null(s.Metin));
        // İndirilen belgede de aynı kural: eğitmenin belgesinde soru metni vardır, bölüm başkanınınkinde yoktur
        async Task<string> Belge(HttpClient istemci)
        {
            using var doc = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(
                new MemoryStream(await istemci.GetByteArrayAsync($"/api/soru-bankasi/dersler/{yeniDers}/rapor?bicim=docx")), false);
            return doc.MainDocumentPart!.Document.Body!.InnerText;
        }
        Assert.Contains("en büyük", await Belge(elif));
        var baskanBelgesi = await Belge(baskan);
        Assert.DoesNotContain("en büyük", baskanBelgesi);
        Assert.Contains("sınav güvenliği için gizlidir", baskanBelgesi);
        Assert.Equal(50m, bb.Sorular.Single(x => x.Id == yigin).SonBasari);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync(Yol(yeniSinav))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync(Yol(yeniSinav), new[] { new BankayaEkle(3) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PutAsJsonAsync($"/api/soru-bankasi/{yigin}", new BankaGuncelleme(null, "x", null))).StatusCode);
        // Başka öğretim elemanı dersi göremez
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/soru-bankasi/dersler/{yeniDers}")).StatusCode);
        Assert.DoesNotContain("990281001", await baskan.GetStringAsync($"/api/soru-bankasi/dersler/{yeniDers}"));

        // Eğitmen konu ve metni düzenler
        var g = await elif.PutAsJsonAsync($"/api/soru-bankasi/{enBuyuk}", new BankaGuncelleme("Bir dizinin en büyük elemanını bulan algoritmayı yazınız.", "Diziler", "Her yıl sorulur"));
        Assert.Equal("Diziler", (await g.Content.ReadFromJsonAsync<BankaSorusuBilgisi>())!.Konu);

        // Bağlantı kaldırma: tek kullanımlı soru silinir, diğerinde yalnızca kullanım kalkar
        Assert.Equal(HttpStatusCode.NoContent, (await elif.DeleteAsync($"{Yol(yeniSinav)}/3")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await elif.DeleteAsync($"{Yol(yeniSinav)}/1")).StatusCode);
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal(2, db.BankaSorulari.Count(x => x.DersKodu == Kod));
            Assert.Equal(1, db.SoruKullanimlari.Count(x => x.BankaSorusuId == yigin));
        }
        Assert.True((await elif.GetAsync($"/api/soru-bankasi/dersler/{eskiDers}")).IsSuccessStatusCode);
    }
}

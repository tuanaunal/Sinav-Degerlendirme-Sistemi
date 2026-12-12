using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge (MÜDEK): kararlaştırılan önlemler ve sonraki dönemlerdeki etkileri kaydedilir; değişen çıktı tanımları belirtilir;
/// mimari program çıktısı eşleştirmesine uygun olmalıdır.
/// </summary>
public class SurekliIyilestirmeTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Kod = "9990024";
    private int ioId;

    /// <summary>
    /// Geçen yıl (2025-2026, sınavsız) ve bu yıl (2026-2027) aynı kodlu ders. Bu yılki derste vize ve final tamamlanmış; tek soru
    /// ÖÇ1'i ölçüyor. Vize ortalaması 70, final ortalaması 50 → dönem ÖÇ1 başarısı %60. ÖÇ1'in açıklaması bu yıl değişti.
    /// </summary>
    private async Task<(int Gecen, int Bu)> Hazirla()
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var bolumId = db.Bolumler.First().Id;
        // Aynı dönemin ikinci öğretim şubesi: kayıtları normal öğretimle karışmamalıdır
        var io = new Ders { Kod = Kod, Ad = "Önlem Test Dersi", AkademikYil = "2026-2027", Donem = Donem.Guz, OgretimTuru = OgretimTuru.IkinciOgretim, Sinif = 4, BolumId = bolumId };
        io.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        db.Dersler.Add(io);
        await db.SaveChangesAsync();
        ioId = io.Id;
        var gecen = new Ders { Kod = Kod, Ad = "Önlem Test Dersi", AkademikYil = "2025-2026", Donem = Donem.Guz, Sinif = 4, BolumId = bolumId };
        gecen.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        gecen.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Algoritma tasarlar." });
        var bu = new Ders { Kod = Kod, Ad = "Önlem Test Dersi", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 4, BolumId = bolumId };
        bu.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        var oc = new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Algoritma tasarlar ve karmaşıklığını analiz eder." };
        bu.OgrenmeCiktilari.Add(oc);
        db.Dersler.AddRange(gecen, bu);

        var ogrenciler = Enumerable.Range(1, 5).Select(i => new Ogrenci { OgrenciNo = $"99024000{i}", AdSoyad = $"ÖĞRENCİ {i}" }).ToList();
        Sinav Sinav(SinavTuru tur, decimal[] puanlar)
        {
            var s = new Sinav { Ders = bu, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
            s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
            s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc, SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
            for (var i = 0; i < 5; i++)
                s.Sonuclar.Add(new SinavSonucu
                {
                    Ogrenci = ogrenciler[i], Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = puanlar[i],
                    SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = puanlar[i] }],
                });
            return s;
        }
        db.Sinavlar.Add(Sinav(SinavTuru.Vize, [60, 80, 70, 70, 70]));
        var final = Sinav(SinavTuru.Final, [40, 60, 50, 50, 50]);
        db.Sinavlar.Add(final);
        await db.SaveChangesAsync();
        return (gecen.Id, bu.Id);
    }

    [Fact]
    public async Task Onlem_SonrakiDonemEtkisiOlculur_TanimDegisikligiBelirtilir_KararlarKaydedilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var (gecen, bu) = await Hazirla();

        // Doğrulamalar: sorun/önlem zorunlu, hedef çıktı tanımlı olmalı, uygulama dönemi sonra olmalı
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/dersler/{gecen}/onlemler", new OnlemKaydi("OgrenmeCiktisi", 1, "", "Önlem metni"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/dersler/{gecen}/onlemler", new OnlemKaydi("OgrenmeCiktisi", 9, "Düşük başarı", "Örnek çözüm artırılacak"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/dersler/{gecen}/onlemler",
            new OnlemKaydi("OgrenmeCiktisi", 1, "Düşük başarı", "Örnek çözüm artırılacak", null, "2024-2025", "Guz"))).StatusCode);

        // Geçen yıl ölçüm yok: önceki başarı elle (%40); uygulama dönemi varsayılan olarak bir sonraki yıl (2026-2027 Güz)
        var yanit = await elif.PostAsJsonAsync($"/api/dersler/{gecen}/onlemler",
            new OnlemKaydi("OgrenmeCiktisi", 1, "ÖÇ1 başarısı düşük kaldı", "Haftalık algoritma uygulaması eklenecek", OncekiBasari: 40));
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var o = (await yanit.Content.ReadFromJsonAsync<OnlemBilgisi>())!;
        Assert.Equal(("2026-2027", "Guz", 40m, true, "Planlandi"), (o.UygulamaAkademikYil, o.UygulamaDonemi, o.OncekiBasari!.Value, o.OncekiBasariElle, o.Durum));

        // Bu yılın ders sayfasında da görünür: sonraki başarı dönem analizinden (%60), fark +20; ÖÇ1 tanımı değişti
        var buYil = (await elif.GetFromJsonAsync<List<OnlemBilgisi>>($"/api/dersler/{bu}/onlemler"))!.Single(x => x.Id == o.Id);
        Assert.Equal((60m, 20m, true, true), (buYil.SonrakiBasari!.Value, buYil.Fark!.Value, buYil.UygulamaDersiVar, buYil.TanimDegisti));
        Assert.Equal("Algoritma tasarlar ve karmaşıklığını analiz eder.", buYil.YeniHedefAciklamasi);
        Assert.True(buYil.Duzenleyebilir);
        Assert.Empty((await elif.GetFromJsonAsync<List<OnlemBilgisi>>($"/api/dersler/{ioId}/onlemler"))!);

        // Önlem dönem sonucunu içerir: kaynak dönemin raporu gönderilmeden bölüm başkanı görmez; uygulama döneminin raporu
        // gönderilmeden de sonraki başarıyı görmez
        Assert.Empty((await baskan.GetFromJsonAsync<List<OnlemBilgisi>>($"/api/dersler/{bu}/onlemler"))!);
        using (var db = uygulama.Veritabani()) { db.Dersler.Single(d => d.Id == gecen).DonemRaporDurumu = RaporDurumu.Onaylandi; db.SaveChanges(); }
        using (var db = uygulama.Veritabani()) { var x = db.Onlemler.Single(y => y.Id == o.Id); (x.Etki, x.DegerlendirmeNotu) = (OnlemEtkisi.Etkili, "+20 puan arttı"); db.SaveChanges(); }
        var sonucsuz = (await baskan.GetFromJsonAsync<List<OnlemBilgisi>>($"/api/dersler/{bu}/onlemler"))!.Single(x => x.Id == o.Id);
        Assert.Equal((null, null, null), (sonucsuz.SonrakiBasari, sonucsuz.Etki, sonucsuz.DegerlendirmeNotu));
        using (var db = uygulama.Veritabani()) { var x = db.Onlemler.Single(y => y.Id == o.Id); (x.Etki, x.DegerlendirmeNotu) = (null, null); db.SaveChanges(); }
        using (var db = uygulama.Veritabani()) { db.Dersler.Single(d => d.Id == bu).DonemRaporDurumu = RaporDurumu.Gonderildi; db.SaveChanges(); }
        Assert.Equal(60m, (await baskan.GetFromJsonAsync<List<OnlemBilgisi>>($"/api/dersler/{bu}/onlemler"))!.Single(x => x.Id == o.Id).SonrakiBasari);
        using (var db = uygulama.Veritabani()) { db.Dersler.Single(d => d.Id == bu).DonemRaporDurumu = RaporDurumu.Taslak; db.SaveChanges(); }

        // Bölüm başkanı görür ama güncelleyemez
        var baskanGorur = (await baskan.GetFromJsonAsync<List<OnlemBilgisi>>($"/api/dersler/{bu}/onlemler"))!.Single(x => x.Id == o.Id);
        Assert.False(baskanGorur.Duzenleyebilir);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PutAsJsonAsync($"/api/dersler/{bu}/onlemler/{o.Id}", new OnlemGuncelleme("Uygulandi"))).StatusCode);

        // Değerlendirme etki ister; değerlendirilen önlem silinemez
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"/api/dersler/{bu}/onlemler/{o.Id}", new OnlemGuncelleme("Degerlendirildi"))).StatusCode);
        var deg = (await (await elif.PutAsJsonAsync($"/api/dersler/{bu}/onlemler/{o.Id}",
            new OnlemGuncelleme("Degerlendirildi", "Etkili", "Başarı 20 puan arttı; uygulama sürdürülecek."))).Content.ReadFromJsonAsync<OnlemBilgisi>())!;
        Assert.Equal(("Degerlendirildi", "Etkili"), (deg.Durum, deg.Etki));
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.DeleteAsync($"/api/dersler/{gecen}/onlemler/{o.Id}")).StatusCode);

        // Kabul edilmiş öneriden önlem: sorun/önlem metni ve hedef çıktı öneriden; önceki başarı bu dönemin analizinden (%60)
        int oneriId;
        using (var db = uygulama.Veritabani())
        {
            var sinavId = db.Sinavlar.Single(s => s.DersId == bu && s.Tur == SinavTuru.Final).Id;
            var oneri = new IyilestirmeOnerisi
            {
                SinavId = sinavId, Sira = 1, Tur = OneriTuru.Cikti, Baslik = "ÖÇ1 konularını pekiştirin", Metin = "Örnek soru çözümü artırılmalı.",
                DayanaklarJson = OneriUretici.JsonDayanaklar([new OneriDayanagi("ciktiBasari", null, 1, null, 50)]), Durum = OneriDurumu.Kabul,
            };
            db.IyilestirmeOnerileri.Add(oneri);
            await db.SaveChangesAsync();
            oneriId = oneri.Id;
        }
        var oneridenYanit = await elif.PostAsJsonAsync($"/api/dersler/{bu}/onlemler", new OnlemKaydi("OgrenmeCiktisi", null, null, null, OneriId: oneriId));
        Assert.True(oneridenYanit.IsSuccessStatusCode, await oneridenYanit.Content.ReadAsStringAsync());
        var oneriden = (await oneridenYanit.Content.ReadFromJsonAsync<OnlemBilgisi>())!;
        Assert.Equal(("ÖÇ1 konularını pekiştirin", 1, 60m, false, "2027-2028"),
            (oneriden.Sorun, oneriden.HedefNo!.Value, oneriden.OncekiBasari!.Value, oneriden.OncekiBasariElle, oneriden.UygulamaAkademikYil));
        Assert.False(oneriden.UygulamaDersiVar); // 2027-2028 dersi henüz açılmadı
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/dersler/{bu}/onlemler", new OnlemKaydi("OgrenmeCiktisi", null, null, null, OneriId: oneriId))).StatusCode);

        // MÜDEK kaydı (Excel)
        using (var wb = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/dersler/{bu}/onlemler/excel"))))
        {
            var ws = wb.Worksheet("Sürekli İyileştirme");
            Assert.Equal("SÜREKLİ İYİLEŞTİRME KAYDI (MÜDEK)", ws.Cell(5, 2).GetString());
            var satirlar = Enumerable.Range(9, 2).ToList();
            Assert.Contains(satirlar, r => ws.Cell(r, 3).GetString() == "ÖÇ1 (tanım değişti)" && ws.Cell(r, 10).GetString() == "+20" && ws.Cell(r, 11).GetString().Contains("Etkili"));
            Assert.Contains(satirlar, r => ws.Cell(r, 9).GetString() == "Dönem açılmadı");
        }

        // Planlanan önlem silinebilir
        Assert.Equal(HttpStatusCode.NoContent, (await elif.DeleteAsync($"/api/dersler/{bu}/onlemler/{oneriden.Id}")).StatusCode);
    }
}

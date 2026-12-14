using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Api.Altyapi;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge: KVKK ve kurum bilgi güvenliği kurallarına uyulur; yedekleme, veri kurtarma ve işlem geri alma mekanizmaları bulunur.
/// </summary>
public class VeriKurtarmaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private Task<HttpClient> Admin() => uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
    private Task<HttpClient> Dekanlik() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
    private Task<HttpClient> Elif() => uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

    /// <summary>Elif'in sorumlu olduğu ders, tamamlanmış vize ve verilen numaralı öğrencilerin sonuçları.</summary>
    private async Task<(int DersId, int SinavId)> DersHazirla(string kod, string yil, string[] nolar, bool arsivDonemi = false)
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        if (arsivDonemi) db.AkademikDonemler.Add(new AkademikDonem { AkademikYil = yil, Donem = Donem.Guz, Durum = DonemDurumu.Arsiv });
        var d = new Ders { Kod = kod, Ad = "Kurtarma Dersi", AkademikYil = yil, Donem = Donem.Guz, Sinif = 1, BolumId = db.Bolumler.OrderBy(b => b.Id).First().Id };
        d.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        var s = new Sinav { Ders = d, Tur = SinavTuru.Vize, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
        s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
        foreach (var no in nolar)
        {
            var o = db.Ogrenciler.FirstOrDefault(x => x.OgrenciNo == no) ?? new Ogrenci { OgrenciNo = no, AdSoyad = $"KVKK ÖĞRENCİ {no[^1]}" };
            s.Sonuclar.Add(new SinavSonucu { Ogrenci = o, Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = 60, OptikOgrenciNo = no, OptikAdSoyad = o.AdSoyad,
                SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = 60 }] });
        }
        db.Sinavlar.Add(s);
        await db.SaveChangesAsync();
        return (d.Id, s.Id);
    }

    [Fact]
    public async Task CopKutusu_SilinenGeriAlinir_Cakismada_Engellenir_SuresiDolanTemizlenir()
    {
        var elif = await Elif();
        var mehmet = await Mehmet();
        var (dersId, sinavId) = await DersHazirla("9990291", "2026-2027", ["990291001"]);

        // Sınav çöp kutusuna taşınır: gizlenir, verileri durur
        var sil = await elif.DeleteAsync($"/api/sinavlar/{sinavId}");
        Assert.Contains("30 gün", await sil.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/api/sinavlar/{sinavId}/analiz")).StatusCode);
        var liste = (await elif.GetFromJsonAsync<List<CopOgesi>>("/api/cop-kutusu"))!;
        var oge = liste.Single(x => x.Tur == "Sinav" && x.Id == sinavId);
        Assert.Equal(("Ara Sınav (Vize)", 30, (string?)null), (oge.Sinav, oge.KalanGun, oge.Engel));
        Assert.DoesNotContain(await (await Mehmet()).GetFromJsonAsync<List<CopOgesi>>("/api/cop-kutusu") ?? [], x => x.Id == sinavId && x.Tur == "Sinav");

        // Yetkisiz kullanıcı geri alamaz; sorumlu geri alır
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.PostAsync($"/api/cop-kutusu/sinavlar/{sinavId}/geri-al", null)).StatusCode);
        Assert.True((await elif.PostAsync($"/api/cop-kutusu/sinavlar/{sinavId}/geri-al", null)).IsSuccessStatusCode);
        Assert.True((await elif.GetAsync($"/api/sinavlar/{sinavId}/analiz")).IsSuccessStatusCode);

        // Aynı türde yeni sınav girildiyse geri alma çakışma verir
        Assert.True((await elif.DeleteAsync($"/api/sinavlar/{sinavId}")).IsSuccessStatusCode);
        using (var db = uygulama.Veritabani())
        {
            db.Sinavlar.Add(new Sinav { DersId = dersId, Tur = SinavTuru.Vize, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100 });
            await db.SaveChangesAsync();
        }
        Assert.NotNull((await elif.GetFromJsonAsync<List<CopOgesi>>("/api/cop-kutusu"))!.Single(x => x.Id == sinavId && x.Tur == "Sinav").Engel);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsync($"/api/cop-kutusu/sinavlar/{sinavId}/geri-al", null)).StatusCode);

        // Ders silinir ve geri alınır (sınavları da görünür olur)
        Assert.True((await elif.DeleteAsync($"/api/dersler/{dersId}")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/api/dersler/{dersId}")).StatusCode);
        Assert.Contains((await elif.GetFromJsonAsync<List<CopOgesi>>("/api/cop-kutusu"))!, x => x.Tur == "Ders" && x.Id == dersId);
        Assert.True((await elif.PostAsync($"/api/cop-kutusu/dersler/{dersId}/geri-al", null)).IsSuccessStatusCode);
        Assert.True((await elif.GetAsync($"/api/dersler/{dersId}")).IsSuccessStatusCode);

        // Saklama süresi dolan kayıt kalıcı olarak silinir
        using (var db = uygulama.Veritabani())
        {
            var s = db.Sinavlar.IgnoreQueryFilters().Single(x => x.Id == sinavId);
            s.SilinmeTarihi = DateTime.UtcNow.AddDays(-31);
            await db.SaveChangesAsync();
            Assert.Equal(1, await CopKutusu.TemizleAsync(db, 30));
        }
        using (var db = uygulama.Veritabani())
        {
            Assert.False(db.Sinavlar.IgnoreQueryFilters().Any(x => x.Id == sinavId));
            Assert.False(db.SinavSonuclari.Any(x => x.SinavId == sinavId));
            Assert.True(db.Dersler.Any(x => x.Id == dersId));
        }
    }

    [Fact]
    public async Task Yedekleme_AlinirIndirilirDogrulanir_GeriYuklemeTeyitVeGuvenlikYedegiIster()
    {
        var admin = await Admin();
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Mehmet()).GetAsync("/api/yonetim/yedekler")).StatusCode);

        var yedek = (await (await admin.PostAsync("/api/yonetim/yedekler", null)).Content.ReadFromJsonAsync<YedekDosyasi>())!;
        Assert.Equal("Elle", yedek.Tur);
        var durum = (await admin.GetFromJsonAsync<YedeklemeDurumu>("/api/yonetim/yedekler"))!;
        Assert.True(durum.Kullanilabilir);
        Assert.Contains(durum.Yedekler, y => y.Ad == yedek.Ad);
        Assert.StartsWith("SAHTE YEDEK", await admin.GetStringAsync($"/api/yonetim/yedekler/{yedek.Ad}/indir"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/yonetim/yedekler/..%2F..%2Fappsettings.json/indir")).StatusCode);

        var dogrulama = (await (await admin.PostAsync($"/api/yonetim/yedekler/{yedek.Ad}/dogrula", null)).Content.ReadFromJsonAsync<DogrulamaYaniti>())!;
        Assert.True(dogrulama.Basarili);
        Assert.Equal(3, dogrulama.Tablolar["Dersler"]);

        Assert.Contains(dogrulama.Icerik!, i => i.Ad == "Sınavlar" && i.Sayi == 5);
        Assert.Null(dogrulama.Uyari);
        Assert.NotNull(YedekIcerigi.Uyari(new Dictionary<string, long> { ["Dersler"] = 0 }));

        // İçerik raporu üç biçimde iner; yalnızca bilgi işlem alır
        var raporYolu = $"/api/yonetim/yedekler/{yedek.Ad}/rapor";
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(await admin.GetByteArrayAsync($"{raporYolu}?bicim=pdf&onizleme=true"), 0, 4));
        Assert.Equal("PK", System.Text.Encoding.ASCII.GetString(await admin.GetByteArrayAsync($"{raporYolu}?bicim=docx"), 0, 2));
        using (var wb = new XLWorkbook(new MemoryStream(await admin.GetByteArrayAsync($"{raporYolu}?bicim=xlsx"))))
            Assert.Contains(wb.Worksheets.SelectMany(w => w.CellsUsed()), c => c.GetString() == "Dersler");
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{raporYolu}?bicim=odt")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Mehmet()).GetAsync(raporYolu)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/yonetim/yedekler/sds_elle_20200101_000000.dump/rapor")).StatusCode);

        // Geri yükleme: teyit ve gerekçe zorunlu; önce güvenlik yedeği alınır
        var sahte = (SahteYedekSaglayici)uygulama.Services.GetRequiredService<IYedekSaglayici>();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/yonetim/yedekler/{yedek.Ad}/geri-yukle", new GeriYuklemeIstegi("evet", "Hatalı toplu silme sonrası kurtarma"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/yonetim/yedekler/{yedek.Ad}/geri-yukle", new GeriYuklemeIstegi("GERİ YÜKLE", "kısa"))).StatusCode);
        Assert.Empty(sahte.GeriYuklenenler);
        var geri = await admin.PostAsJsonAsync($"/api/yonetim/yedekler/{yedek.Ad}/geri-yukle", new GeriYuklemeIstegi("GERİ YÜKLE", "Hatalı toplu silme sonrası kurtarma"));
        Assert.True(geri.IsSuccessStatusCode, await geri.Content.ReadAsStringAsync());
        Assert.Equal([yedek.Ad], sahte.GeriYuklenenler);
        Assert.Contains((await admin.GetFromJsonAsync<YedeklemeDurumu>("/api/yonetim/yedekler"))!.Yedekler, y => y.Tur == "GeriYuklemeOncesi");
        using (var db = uygulama.Veritabani())
        {
            var islemler = db.IslemKayitlari.AsNoTracking().Where(k => k.Kategori == IslemKategorisi.Sistem).Select(k => k.Islem).ToList();
            Assert.Contains("Yedek alındı", islemler);
            Assert.Contains("Yedek indirildi", islemler);
            Assert.Contains("Veritabanı yedekten geri yüklendi", islemler);
        }

        // Dışarıdan yedek yükleme: geçersiz dosya reddedilir
        async Task<HttpResponseMessage> Yukle(string ad, string icerik)
        {
            var c = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(icerik));
            c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return await admin.PostAsync("/api/yonetim/yedekler/yukle", new MultipartFormDataContent { { c, "dosya", ad } });
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Yukle("kotu.dump", "rastgele içerik")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Yukle("yedek.txt", "SAHTE YEDEK")).StatusCode);
        var yuklenen = (await (await Yukle("baska_sunucu.dump", "SAHTE YEDEK 1")).Content.ReadFromJsonAsync<YedekDosyasi>())!;
        Assert.Equal("Yuklenen", yuklenen.Tur);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/yonetim/yedekler/{yuklenen.Ad}")).StatusCode);
        Assert.DoesNotContain((await admin.GetFromJsonAsync<YedeklemeDurumu>("/api/yonetim/yedekler"))!.Yedekler, y => y.Ad == yuklenen.Ad);
    }

    [Fact]
    public async Task Kvkk_VeriDokumu_Anonimlestirme_TumKopyalarda_IstatistikKalir()
    {
        var dekanlik = await Dekanlik();
        var elif = await Elif();
        var (_, sinavId) = await DersHazirla("9990292", "2026-2027", ["990292001", "990292002"]);
        int ogrenciId;
        using (var db = uygulama.Veritabani())
        {
            var o = db.Ogrenciler.Single(x => x.OgrenciNo == "990292001");
            ogrenciId = o.Id;
            db.OptikKayitlari.Add(new OptikKaydi { SinavId = sinavId, SatirNo = 1, OgrenciNo = "990292001", AdSoyad = o.AdSoyad, Cevaplar = "A" });
            db.NotDegisiklikleri.Add(new NotDegisikligi { DersId = db.Sinavlar.Single(s => s.Id == sinavId).DersId, SinavId = sinavId, Kapsam = "Vize",
                OgrenciId = o.Id, OgrenciNo = o.OgrenciNo, AdSoyad = o.AdSoyad, EskiPuan = 50, YeniPuan = 60, Gerekce = "Kâğıt yeniden okundu" });
            await db.SaveChangesAsync();
        }

        // Yalnızca dekanlık (bilgi işlem öğrenci görmez); öğrenci bilgisi ve kişisel veri dökümü
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Mehmet()).GetAsync("/api/yonetim/kvkk/ogrenciler/990292001")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Admin()).GetAsync("/api/yonetim/kvkk/ogrenciler/990292001")).StatusCode);
        // Başka fakültenin öğrencisi bulunamaz ve toplu anonimleştirmeye girmez
        using (var db = uygulama.Veritabani())
        {
            var d = new Ders { Kod = "9990299", Ad = "Dış Ders", AkademikYil = "2014-2015", Donem = Donem.Guz, Sinif = 1, Bolum = new Bolum { Ad = "KVKK Dış Bölüm", Fakulte = new Fakulte { Ad = "KVKK Dış Fakülte" } } };
            db.AkademikDonemler.Add(new AkademikDonem { AkademikYil = "2014-2015", Donem = Donem.Guz, Durum = DonemDurumu.Arsiv });
            db.SinavSonuclari.Add(new SinavSonucu { Sinav = new Sinav { Ders = d, Tur = SinavTuru.Vize, SoruSayisi = 1 }, OptikOgrenciNo = "990299001", OptikAdSoyad = "DIŞ ÖĞRENCİ",
                Ogrenci = new Ogrenci { OgrenciNo = "990299001", AdSoyad = "DIŞ ÖĞRENCİ" }, HamPuan = 50 });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.GetAsync("/api/yonetim/kvkk/ogrenciler/990299001")).StatusCode);
        var bilgi = (await dekanlik.GetFromJsonAsync<OgrenciKvkkBilgisi>("/api/yonetim/kvkk/ogrenciler/990292001"))!;
        Assert.Equal((1, 1, false), (bilgi.SinavSayisi, bilgi.NotDegisikligiSayisi, bilgi.Anonim));
        using (var wb = new XLWorkbook(new MemoryStream(await dekanlik.GetByteArrayAsync("/api/yonetim/kvkk/ogrenciler/990292001/dokum"))))
        {
            Assert.Equal("990292001", wb.Worksheet("Öğrenci").Cell(3, 2).GetString());
            Assert.Equal("9990292", wb.Worksheet("Sınav Sonuçları").Cell(2, 1).GetString());
            Assert.Equal("Kâğıt yeniden okundu", wb.Worksheet("Not Değişiklikleri").Cell(2, 5).GetString());
        }

        // Anonimleştirme: teyit ve gerekçe; numara ve ad tüm kopyalarda değişir, puan kalır
        Assert.Equal(HttpStatusCode.BadRequest, (await dekanlik.PostAsJsonAsync("/api/yonetim/kvkk/ogrenciler/990292001/anonimlestir", new AnonimlestirmeIstegi("990292009", "Öğrencinin silme talebi"))).StatusCode);
        var an = await dekanlik.PostAsJsonAsync("/api/yonetim/kvkk/ogrenciler/990292001/anonimlestir", new AnonimlestirmeIstegi("990292001", "Öğrencinin silme talebi"));
        Assert.True(an.IsSuccessStatusCode, await an.Content.ReadAsStringAsync());
        var yeniNo = KvkkServisi.AnonimNo(ogrenciId);
        using (var db = uygulama.Veritabani())
        {
            Assert.False(db.Ogrenciler.Any(o => o.OgrenciNo == "990292001"));
            var o = db.Ogrenciler.Single(x => x.Id == ogrenciId);
            Assert.Equal((yeniNo, KvkkServisi.AnonimAd), (o.OgrenciNo, o.AdSoyad));
            Assert.NotNull(o.AnonimlestirmeTarihi);
            var sonuc = db.SinavSonuclari.Single(s => s.OgrenciId == ogrenciId);
            Assert.Equal((yeniNo, KvkkServisi.AnonimAd, 60m), (sonuc.OptikOgrenciNo, sonuc.OptikAdSoyad, sonuc.HamPuan));
            Assert.Equal(yeniNo, db.OptikKayitlari.Single(k => k.SinavId == sinavId).OgrenciNo);
            Assert.Equal((yeniNo, KvkkServisi.AnonimAd, 60m), db.NotDegisiklikleri.Where(n => n.OgrenciId == ogrenciId).Select(n => new Tuple<string, string, decimal>(n.OgrenciNo, n.AdSoyad, n.YeniPuan!.Value).ToValueTuple()).Single());
            Assert.Equal("990292002", db.Ogrenciler.Single(x => x.OgrenciNo == "990292002").OgrenciNo);
            Assert.DoesNotContain(db.IslemKayitlari.AsNoTracking().Select(k => (k.Hedef ?? "") + (k.Ayrinti ?? "")).ToList(), m => m.Contains("990292001"));
        }
        var analiz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{sinavId}/analiz"))!;
        Assert.Equal((2, 60m), (analiz.Ozet.Giren, analiz.Ozet.Ortalama!.Value));
        Assert.Equal(HttpStatusCode.NotFound, (await dekanlik.GetAsync("/api/yonetim/kvkk/ogrenciler/990292001")).StatusCode);

        // Toplu: yalnızca tüm kayıtları saklama süresini aşmış arşiv dönemlerinde olan öğrenciler
        await DersHazirla("9990293", "2015-2016", ["990293001", "990292002"], arsivDonemi: true);
        var onizleme = (await dekanlik.GetFromJsonAsync<AnonimlestirmeOnizleme>("/api/yonetim/kvkk/anonimlestirme-onizleme?yil=4"))!;
        Assert.Equal(1, onizleme.OgrenciSayisi); // 990292002'nin güncel dönemde de kaydı var
        Assert.Equal(HttpStatusCode.BadRequest, (await dekanlik.PostAsJsonAsync("/api/yonetim/kvkk/toplu-anonimlestir", new TopluAnonimlestirme(4, "evet", "Saklama süresi doldu"))).StatusCode);
        Assert.True((await dekanlik.PostAsJsonAsync("/api/yonetim/kvkk/toplu-anonimlestir", new TopluAnonimlestirme(4, "ANONİMLEŞTİR", "Saklama süresi doldu"))).IsSuccessStatusCode);
        using (var db = uygulama.Veritabani())
        {
            Assert.False(db.Ogrenciler.Any(o => o.OgrenciNo == "990293001"));
            Assert.True(db.Ogrenciler.Any(o => o.OgrenciNo == "990292002"));
            Assert.True(db.Ogrenciler.Any(o => o.OgrenciNo == "990299001"));
        }
    }
}

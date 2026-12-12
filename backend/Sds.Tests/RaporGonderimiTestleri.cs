using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Raporların bölüm başkanlığına gönderilmesi: rapor oluşturulduğu anda bölüm başkanlığına açılmaz; öğretim elemanı inceleyip
/// gönderir, bölüm başkanı onaylar veya gerekçeyle revizyon ister. Durumlar taslak, gönderildi, revizyon istendi ve onaylandı
/// olarak izlenir; gönderilmiş raporun içeriği değiştirilemez.
/// </summary>
public class RaporGonderimiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Yil = "2032-2033";

    private async Task<(int DersId, int VizeId, int FinalId)> Hazirla()
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var bolumId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).BolumId!.Value;
        var ders = new Ders { Kod = "9990371", Ad = "Rapor Gönderim Dersi", AkademikYil = Yil, Donem = Donem.Guz, Sinif = 2, BolumId = bolumId };
        ders.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId, Gorev = EgitmenGorevi.Sorumlu });
        var oc = new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Rapor gönderim dersi çıktısı." };
        ders.OgrenmeCiktilari.Add(oc);
        var ogrenciler = Enumerable.Range(1, 4).Select(i => new Ogrenci { OgrenciNo = $"99037100{i}", AdSoyad = $"GÖNDERİM ÖĞRENCİ {i}" }).ToList();
        Sinav Sinav(SinavTuru tur, decimal[] puanlar, bool tamam)
        {
            var s = new Sinav { Ders = ders, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100,
                Durum = tamam ? SinavDurumu.Tamamlandi : SinavDurumu.Taslak, TamamlananAdim = tamam ? 5 : 2 };
            s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
            s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc, SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
            for (var i = 0; i < puanlar.Length; i++)
                s.Sonuclar.Add(new SinavSonucu { Ogrenci = ogrenciler[i], Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = puanlar[i],
                    SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = puanlar[i] }] });
            return s;
        }
        var vize = Sinav(SinavTuru.Vize, [80, 70, 60, 50], tamam: true);
        var final = Sinav(SinavTuru.Final, [90, 60, 55, 45], tamam: false);
        if (!db.AkademikDonemler.Any(d => d.AkademikYil == Yil && d.Donem == Donem.Guz))
            db.AkademikDonemler.Add(new AkademikDonem { AkademikYil = Yil, Donem = Donem.Guz });
        db.Dersler.Add(ders);
        db.Sinavlar.AddRange(vize, final);
        await db.SaveChangesAsync();
        return (ders.Id, vize.Id, final.Id);
    }

    private static async Task<RaporGonderimBilgisi> Islem(HttpClient c, string yol, string islem, string? not = null)
    {
        var y = await c.PostAsJsonAsync($"{yol}/{islem}", new RaporIslemIstegi(not, Incelendi: islem == "gonder"));
        Assert.True(y.IsSuccessStatusCode, $"{islem}: {(int)y.StatusCode} {await y.Content.ReadAsStringAsync()}");
        return (await y.Content.ReadFromJsonAsync<RaporGonderimBilgisi>())!;
    }

    [Fact]
    [Trait("Kabul", "K1")]
    public async Task SinavRaporu_GonderilmedenBaskanGormez_GonderGeriCekRevizyonOnay_IcerikKilitlenir()
    {
        var (dersId, vizeId, finalId) = await Hazirla();
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        var yol = $"/api/sinavlar/{vizeId}/rapor-gonderimi";

        // Taslak: eğitmen görür ve gönderebilir; bölüm başkanı ve dekanlık analizi göremez, panoda sonuç görünmez
        var bilgi = (await elif.GetFromJsonAsync<RaporGonderimBilgisi>(yol))!;
        Assert.Equal(("Taslak", true, false), (bilgi.Durum, bilgi.Gonderebilir, bilgi.KararVerebilir));
        Assert.Equal(HttpStatusCode.OK, (await elif.GetAsync($"/api/sinavlar/{vizeId}/analiz")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync($"/api/sinavlar/{vizeId}/analiz")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz/rapor")).StatusCode);
        var pano = (await baskan.GetFromJsonAsync<BirimOzeti>($"/api/birim?akademikYil={Yil}"))!;
        var hucre = pano.Bolumler.SelectMany(b => b.Dersler).Single(d => d.Id == dersId).Sinavlar.Single(s => s.Id == vizeId);
        Assert.Equal(("Taslak", false, (decimal?)null), (hucre.RaporDurumu, hucre.RaporAcik, hucre.Ortalama));

        // Yalnızca dersin ekibi gönderir; tamamlanmamış sınavın raporu gönderilemez
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.PostAsJsonAsync($"{yol}/gonder", new RaporIslemIstegi(null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.PostAsJsonAsync($"{yol}/gonder", new RaporIslemIstegi(null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/sinavlar/{finalId}/rapor-gonderimi/gonder", new RaporIslemIstegi(null))).StatusCode);

        // Göndermeden önce: kontroller yalnızca ekibe açıktır; inceleme onayı işaretlenmeden sunucu göndermez
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync($"{yol}/kontrol")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"{yol}/kontrol")).StatusCode);
        async Task<GonderimKontrolSatiri> Kontrol(string ad) =>
            (await elif.GetFromJsonAsync<List<GonderimKontrolSatiri>>($"{yol}/kontrol"))!.Single(x => x.Ad == ad);
        Assert.True((await Kontrol("Değerlendirme metni")).Uyari);
        Assert.False((await Kontrol("Soru ve öğrenme çıktısı eşleştirmesi")).Uyari);
        Assert.True((await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/degerlendirme", new DegerlendirmeKaydi("Sınav ortalaması 12,0 olmuştur."))).IsSuccessStatusCode);
        Assert.False((await Kontrol("Değerlendirme metni")).Uyari);
        var sayilar = await Kontrol("Metindeki sayılar");
        Assert.True(sayilar.Uyari);
        Assert.Contains("analizde 65", sayilar.Aciklama);
        Assert.True((await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/degerlendirme", new DegerlendirmeKaydi("Sınav ortalaması 65,0 olmuştur."))).IsSuccessStatusCode);
        Assert.False((await Kontrol("Metindeki sayılar")).Uyari);
        var onaysiz = await elif.PostAsJsonAsync($"{yol}/gonder", new RaporIslemIstegi("Onay kutusu işaretlenmedi"));
        Assert.Equal(HttpStatusCode.BadRequest, onaysiz.StatusCode);
        Assert.Contains("inceleyip onayladığınızı", await onaysiz.Content.ReadAsStringAsync());
        Assert.Equal("Taslak", (await elif.GetFromJsonAsync<RaporGonderimBilgisi>(yol))!.Durum);

        // Gönderildi: bölüm başkanı ve dekanlık görür; içerik kilitlenir; bölüm başkanı onaylayabilir
        bilgi = await Islem(elif, yol, "gonder", "İnceledim, gönderiyorum.");
        Assert.Equal(("Gonderildi", false, true), (bilgi.Durum, bilgi.Gonderebilir, bilgi.GeriCekebilir));
        Assert.Equal(HttpStatusCode.OK, (await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await dekanlik.GetAsync($"/api/sinavlar/{vizeId}/analiz")).StatusCode);
        Assert.True((await baskan.GetFromJsonAsync<RaporGonderimBilgisi>(yol))!.KararVerebilir);
        Assert.False((await dekanlik.GetFromJsonAsync<RaporGonderimBilgisi>(yol))!.KararVerebilir);
        pano = (await baskan.GetFromJsonAsync<BirimOzeti>($"/api/birim?akademikYil={Yil}"))!;
        Assert.NotNull(pano.Bolumler.SelectMany(b => b.Dersler).Single(d => d.Id == dersId).Sinavlar.Single(s => s.Id == vizeId).Ortalama);
        Assert.True(pano.OnayBekleyenRapor >= 1);
        var kilit = await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/degerlendirme", new DegerlendirmeKaydi("Değiştirme denemesi"));
        Assert.Equal(HttpStatusCode.Conflict, kilit.StatusCode);
        Assert.Contains("geri çekin", await kilit.Content.ReadAsStringAsync());

        // Geri çekilen rapor yeniden taslaktır ve bölüm başkanına kapanır
        bilgi = await Islem(elif, yol, "geri-cek");
        Assert.Equal("Taslak", bilgi.Durum);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz")).StatusCode);
        Assert.True((await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/degerlendirme", new DegerlendirmeKaydi("İlk değerlendirme"))).IsSuccessStatusCode);

        // Revizyon: gerekçe zorunlu; revizyondaki rapor bölüm başkanına kapanır, ekip düzeltip yeniden gönderir
        await Islem(elif, yol, "gonder");
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsJsonAsync($"{yol}/revizyon", new RaporIslemIstegi("kısa"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await elif.PostAsJsonAsync($"{yol}/onayla", new RaporIslemIstegi(null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsJsonAsync($"{yol}/onayla", new RaporIslemIstegi(null))).StatusCode);
        bilgi = await Islem(baskan, yol, "revizyon", "Değerlendirme metnine öğrenme çıktısı yorumu eklenmeli.");
        Assert.Equal("RevizyonIstendi", bilgi.Durum);
        var elifGorur = (await elif.GetFromJsonAsync<RaporGonderimBilgisi>(yol))!;
        Assert.Equal(("Değerlendirme metnine öğrenme çıktısı yorumu eklenmeli.", true), (elifGorur.SonRevizyonNotu, elifGorur.Gonderebilir));
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz")).StatusCode);
        Assert.True((await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/degerlendirme", new DegerlendirmeKaydi("Düzeltilmiş değerlendirme"))).IsSuccessStatusCode);
        await Islem(elif, yol, "gonder");

        // Onaylandı: geri çekilemez, içerik kilitli; bölüm başkanı gerekirse yeniden revizyon isteyebilir
        bilgi = await Islem(baskan, yol, "onayla");
        Assert.Equal("Onaylandi", bilgi.Durum);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsJsonAsync($"{yol}/geri-cek", new RaporIslemIstegi(null))).StatusCode);
        var onayliKilit = await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/degerlendirme", new DegerlendirmeKaydi("x"));
        Assert.Equal(HttpStatusCode.Conflict, onayliKilit.StatusCode);
        Assert.Contains("revizyon", await onayliKilit.Content.ReadAsStringAsync());

        // Geçmiş ve işlem kaydı: her durum değişikliği kimin yaptığıyla
        var gecmis = (await elif.GetFromJsonAsync<RaporGonderimBilgisi>(yol))!.Gecmis;
        Assert.Equal(["Onaylandi", "Gonderildi", "RevizyonIstendi", "Gonderildi", "Taslak", "Gonderildi"], gecmis.Select(h => h.Durum));
        Assert.Contains("Ahmet", gecmis[0].Kullanici);
        using var db = uygulama.Veritabani();
        Assert.Contains(db.IslemKayitlari.AsNoTracking().Where(k => k.SinavId == vizeId).Select(k => k.Islem).ToList(), x => x == "Sınav raporu onaylandı");
        Assert.Contains(db.IslemKayitlari.AsNoTracking().Where(k => k.SinavId == vizeId).Select(k => k.Ayrinti).ToList(), x => x != null && x.Contains("inceleyip onayladı"));
    }

    [Fact]
    public async Task DonemRaporu_DonemAcilincaGonderilir_GonderilinceSinavlarVePlanKilitlenir()
    {
        var (dersId, _, finalId) = await Hazirla();
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var yol = $"/api/dersler/{dersId}/donem-raporu-gonderimi";

        // Final girilmeden dönem raporu gönderilemez
        var bilgi = (await elif.GetFromJsonAsync<RaporGonderimBilgisi>(yol))!;
        Assert.False(bilgi.Hazir);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"{yol}/gonder", new RaporIslemIstegi(null))).StatusCode);

        using (var db = uygulama.Veritabani())
        {
            var f = db.Sinavlar.Single(s => s.Id == finalId);
            (f.Durum, f.TamamlananAdim) = (SinavDurumu.Tamamlandi, 5);
            db.SaveChanges();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/dersler/{dersId}/donem")).StatusCode);
        // Karşılaştırma ekranı da gönderilmemiş raporun sonuçlarını ele vermez
        async Task<KarsilastirmaDonemi> Karsilastirma(HttpClient c) =>
            (await c.GetFromJsonAsync<KarsilastirmaYaniti>($"/api/dersler/{dersId}/karsilastirma"))!.Donemler.Single(x => x.DersId == dersId);
        Assert.NotNull((await Karsilastirma(elif)).Ortalama);
        var gizli = await Karsilastirma(baskan);
        Assert.Equal((false, (decimal?)null, 0, 0), (gizli.Erisilebilir, gizli.Ortalama, gizli.Harfler.Count, gizli.Sinavlar.Count));
        // Dönem kontrolleri: gönderilmemiş sınav raporu ve üretilmemiş dönem yorumu uyarı olarak gösterilir
        var kontroller = (await elif.GetFromJsonAsync<List<GonderimKontrolSatiri>>($"{yol}/kontrol"))!;
        Assert.Equal((false, true, true), (kontroller.Single(x => x.Ad == "Sınavlar ve notlar").Uyari, kontroller.Single(x => x.Ad == "Sınav raporları").Uyari,
            kontroller.Single(x => x.Ad == "Dönem değerlendirmesi ve öneriler").Uyari));
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"{yol}/gonder", new RaporIslemIstegi(null))).StatusCode);
        bilgi = await Islem(elif, yol, "gonder");
        Assert.Equal("Gonderildi", bilgi.Durum);
        Assert.NotNull((await Karsilastirma(baskan)).Ortalama);
        Assert.Equal(HttpStatusCode.OK, (await baskan.GetAsync($"/api/dersler/{dersId}/donem")).StatusCode);

        // Dönem raporu gönderildiyse dersin sınavları ve değerlendirme planı değiştirilemez; MÜDEK önlemleri serbesttir
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PutAsJsonAsync($"/api/sinavlar/{finalId}/degerlendirme", new DegerlendirmeKaydi("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PutAsJsonAsync($"/api/dersler/{dersId}/degerlendirme-plani", Array.Empty<object>())).StatusCode);

        // Bölüm raporu tamamlanma takibinde gönderim adımı görünür
        var r = (await baskan.GetFromJsonAsync<BirimRaporu>($"/api/birim/rapor?akademikYil={Yil}"))!;
        var satir = r.Dersler.Single(d => d.DersId == dersId);
        Assert.Contains(satir.Kalemler, k => k.Ad == "Rapor bölüm başkanlığına gönderildi" && k.Tamam && k.Ayrinti == "onay bekliyor");
        await Islem(baskan, yol, "onayla");
        r = (await baskan.GetFromJsonAsync<BirimRaporu>($"/api/birim/rapor?akademikYil={Yil}"))!;
        Assert.Contains(r.Dersler.Single(d => d.DersId == dersId).Kalemler, k => k.Ad == "Rapor bölüm başkanlığına gönderildi" && k.Ayrinti == "onaylandı");
    }

    [Fact]
    public async Task BirimRaporu_TaslakSayilmaz_DersiVerenBolumBaskanindaDaAyniToplam()
    {
        var (dersId, _, finalId) = await Hazirla();
        using (var db = uygulama.Veritabani())
        {
            var f = db.Sinavlar.Single(s => s.Id == finalId);
            (f.Durum, f.TamamlananAdim) = (SinavDurumu.Tamamlandi, 5);
            // Bölüm başkanı bu dersin yardımcı öğretim elemanıdır: kendi taslağını görür ama bölüm toplamına sayılmaz
            var baskanId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).Id;
            db.Add(new DersEgitmen { DersId = dersId, KullaniciId = baskanId, Gorev = EgitmenGorevi.Yardimci });
            db.SaveChanges();
        }
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        async Task<int?> Ogrenci(HttpClient c) =>
            (await c.GetFromJsonAsync<BirimRaporu>($"/api/birim/rapor?akademikYil={Yil}"))!.Dersler.Single(d => d.DersId == dersId).OgrenciSayisi;

        Assert.Equal(HttpStatusCode.OK, (await baskan.GetAsync($"/api/dersler/{dersId}/donem")).StatusCode);
        Assert.Equal(((int?)null, (int?)null), (await Ogrenci(baskan), await Ogrenci(dekanlik)));
        await Islem(baskan, $"/api/dersler/{dersId}/donem-raporu-gonderimi", "gonder");
        Assert.Equal(((int?)4, (int?)4), (await Ogrenci(baskan), await Ogrenci(dekanlik)));
    }
}

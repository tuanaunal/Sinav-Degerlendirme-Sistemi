using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönergenin 8. bölümündeki kabul kriterlerinden, diğer test sınıflarında tek başına gösterilmeyen ikisinin uçtan uca testi.
/// Tüm kriterler <c>dotnet test --filter Kabul=K1</c> … <c>Kabul=K9</c> ile çalıştırılır; eşleştirme docs/KABUL_KRITERLERI.md'de.
/// Testlerde gerçek öğrenci verisi yerine sentetik veri kullanılır.
/// </summary>
public class KabulTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private Task<HttpClient> Elif() => uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");

    /// <summary>Elif'in dersi; vize ve final tamamlanmış, tek soru ÖÇ1'i ölçer. 4 sentetik öğrenci.</summary>
    private async Task<(int DersId, int VizeId, int FinalId)> Ders(string kod, string yil, decimal[] vize, decimal[] final, string ocAciklama = "Algoritma tasarlar.")
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var d = new Ders { Kod = kod, Ad = "Kabul Dersi", AkademikYil = yil, Donem = Donem.Guz, Sinif = 2, BolumId = db.Bolumler.OrderBy(b => b.Id).First().Id };
        d.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        var oc = new OgrenmeCiktisi { SiraNo = 1, Aciklama = ocAciklama };
        d.OgrenmeCiktilari.Add(oc);
        var ogrenciler = Enumerable.Range(1, vize.Length).Select(i => db.Ogrenciler.FirstOrDefault(o => o.OgrenciNo == $"{kod}{i:D2}")
                                                                  ?? new Ogrenci { OgrenciNo = $"{kod}{i:D2}", AdSoyad = $"SENTETİK ÖĞRENCİ {i}" }).ToList();
        Sinav Sinav(SinavTuru tur, decimal[] p)
        {
            var s = new Sinav { Ders = d, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
            s.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
            s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc, SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
            for (var i = 0; i < p.Length; i++)
                s.Sonuclar.Add(new SinavSonucu { Ogrenci = ogrenciler[i], Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = p[i], SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = p[i] }] });
            return s;
        }
        var v = Sinav(SinavTuru.Vize, vize);
        var f = Sinav(SinavTuru.Final, final);
        db.Sinavlar.AddRange(v, f);
        await db.SaveChangesAsync();
        return (d.Id, v.Id, f.Id);
    }

    /// <summary>K3 — Bologna değişiklikleri eski kayıtları bozmaz.</summary>
    [Fact]
    [Trait("Kabul", "K3")]
    public async Task K3_BolognaDegisikligi_EskiDonemKayitlariniVeAnalizleriniBozmaz()
    {
        var elif = await Elif();
        var (eski, eskiVize, _) = await Ders("9990301", "2025-2026", [60, 70, 80, 90], [50, 60, 70, 80]);
        var (yeni, _, _) = await Ders("9990301", "2026-2027", [40, 50, 60, 70], [40, 50, 60, 70]);
        var eskiAnalizOnce = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{eskiVize}/analiz"))!;
        var eskiDonemOnce = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{eski}/donem"))!;

        // Bu yılın Bologna bilgisi güncellenir: ÖÇ1 açıklaması değişir, ÖÇ2 eklenir, katkı matrisi yazılır
        var b = (await elif.GetFromJsonAsync<BolognaBilgisi>($"/api/dersler/{yeni}/bologna"))!;
        var kayit = new BolognaKaydi(6, 3, 0, false,
        [
            new(b.OgrenmeCiktilari[0].Id, "Algoritma tasarlar ve karmaşıklığını analiz eder.", new() { [1] = 5 }),
            new(null, "Veri yapısı seçimini gerekçelendirir.", new() { [2] = 4 }),
        ]);
        var yanit = await elif.PutAsJsonAsync($"/api/dersler/{yeni}/bologna", kayit);
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());

        // Geçen yılın kayıtları ve analizleri aynen kalır
        using (var db = uygulama.Veritabani())
            Assert.Equal(["Algoritma tasarlar."], db.OgrenmeCiktilari.Where(c => c.DersId == eski).Select(c => c.Aciklama).ToList());
        var eskiAnalizSonra = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{eskiVize}/analiz"))!;
        var eskiDonemSonra = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{eski}/donem"))!;
        Assert.Equal(eskiAnalizOnce.Ciktilar.Select(c => (c.SiraNo, c.Aciklama, c.BasariOrani)), eskiAnalizSonra.Ciktilar.Select(c => (c.SiraNo, c.Aciklama, c.BasariOrani)));
        Assert.Equal(eskiDonemOnce.Ozet.AgirlikliOrtalama, eskiDonemSonra.Ozet.AgirlikliOrtalama);
        Assert.Equal(eskiDonemOnce.Ciktilar.Select(c => c.DonemBasarisi), eskiDonemSonra.Ciktilar.Select(c => c.DonemBasarisi));

        // Değişen tanım karşılaştırmada belirtilir
        var k = (await elif.GetFromJsonAsync<KarsilastirmaYaniti>($"/api/dersler/{yeni}/karsilastirma"))!;
        Assert.True(k.Ciktilar.Single(c => c.SiraNo == 1).Degerler.Single(v => v.DersId == eski).TanimDegisti);
        Assert.True(k.Ciktilar.Single(c => c.SiraNo == 2).Degerler.Single(v => v.DersId == eski).Tanimsiz);

        // Sınav sorusuyla ilişkili çıktı silinemez (eski analizler bozulmasın); açıklaması değiştirilebilir
        var eb = (await elif.GetFromJsonAsync<BolognaBilgisi>($"/api/dersler/{eski}/bologna"))!;
        Assert.True(eb.OgrenmeCiktilari[0].SinavdaKullaniliyor);
        var sil = await elif.PutAsJsonAsync($"/api/dersler/{eski}/bologna", new BolognaKaydi(6, 3, 0, false, [new(null, "Başka bir çıktı.", new() { [1] = 3 })]));
        Assert.Equal(HttpStatusCode.Conflict, sil.StatusCode);
        Assert.Contains("silinemez", await sil.Content.ReadAsStringAsync());
    }

    /// <summary>K7 — Not düzeltmeleri istatistiklere doğru yansır; arşivdeki dönemler yeni ayarlardan etkilenmez.</summary>
    [Fact]
    [Trait("Kabul", "K7")]
    public async Task K7_NotDuzeltmesiIstatistigeYansir_ArsivYeniAyarlardanEtkilenmez()
    {
        var elif = await Elif();
        var kuralBaskani = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var (dersId, vizeId, _) = await Ders("9990302", "2026-2027", [40, 60, 80, 100], [50, 50, 50, 50]);

        // Not düzeltmesi: 40 → 80. Ortalama 70'ten 80'e, medyan 70'ten 80'e çıkar; dönem ortalaması da değişir
        var once = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{vizeId}/analiz"))!;
        var donemOnce = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        Assert.Equal((70m, 70m), (once.Ozet.Ortalama!.Value, once.Ozet.Medyan!.Value));
        var hedef = once.Ogrenciler.Single(o => o.OgrenciNo == "999030201");
        (await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/notlar/{hedef.SonucId}/manuel", new ManuelPuanIstegi(80, "İtiraz: kâğıt yeniden okundu"))).EnsureSuccessStatusCode();
        var sonra = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{vizeId}/analiz"))!;
        Assert.Equal((80m, 80m), (sonra.Ozet.Ortalama!.Value, sonra.Ozet.Medyan!.Value));
        // Not: öğrenme çıktısı başarısı soru puanlarından hesaplanır; toplam puana yapılan elle düzeltme bir soruya dağıtılamadığı için ÖÇ'yi değiştirmez
        var donemSonra = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        Assert.Equal(Math.Round(donemOnce.Ozet.AgirlikliOrtalama!.Value + 0.4m * 40 / 4, 2), donemSonra.Ozet.AgirlikliOrtalama); // vize ağırlığı %40
        using (var db = uygulama.Veritabani())
            Assert.Equal((40m, 80m), db.NotDegisiklikleri.Where(n => n.SinavId == vizeId).Select(n => new Tuple<decimal, decimal>(n.EskiPuan!.Value, n.YeniPuan!.Value).ToValueTuple()).Single());

        // Arşivlenmiş dönem: yeni kural sürümü (farklı ağırlık ve harf aralıkları) ondan sonra yürürlüğe girer ve arşivi değiştirmez
        using (var db = uygulama.Veritabani())
        {
            db.AkademikDonemler.Add(new AkademikDonem { AkademikYil = "2020-2021", Donem = Donem.Guz, Durum = DonemDurumu.Arsiv });
            await db.SaveChangesAsync();
        }
        var (arsiv, arsivVize, _) = await Ders("9990303", "2020-2021", [40, 60, 80, 100], [50, 50, 50, 50]);
        var arsivOnce = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{arsiv}/donem"))!;
        var mevcut = (await kuralBaskani.GetFromJsonAsync<NotlandirmaBilgisi>("/api/ayarlar/notlandirma"))!;
        var harfler = mevcut.Harfler.Select(h => h.Harf switch { "AA" => h with { AltSinir = 95 }, "BA" => h with { UstSinir = 94 }, _ => h }).ToList();
        // Geçmişe dönük sürüm oluşturulamaz
        Assert.Equal(HttpStatusCode.BadRequest, (await kuralBaskani.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler",
            new KuralSurumuKaydi(new DateTime(2020, 10, 1, 0, 0, 0, DateTimeKind.Utc), 20, 80, 50, harfler, "Geriye dönük deneme"))).StatusCode);
        (await kuralBaskani.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler",
            new KuralSurumuKaydi(DateTime.UtcNow.AddYears(1), 20, 80, 50, harfler, "Yeni yönetmelik", CiktiBasariEsigi: 70))).EnsureSuccessStatusCode();
        var arsivSonra = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{arsiv}/donem"))!;
        Assert.Equal(arsivOnce.Ozet.AgirlikliOrtalama, arsivSonra.Ozet.AgirlikliOrtalama);
        Assert.Equal(arsivOnce.Ogrenciler.Select(o => (o.Harf, o.Durum)), arsivSonra.Ogrenciler.Select(o => (o.Harf, o.Durum)));
        Assert.Equal((arsivOnce.Genel.VizeAgirligi, arsivOnce.Genel.KuralSurumNo), (arsivSonra.Genel.VizeAgirligi, arsivSonra.Genel.KuralSurumNo));
        // Diğer yeni ayarlar da arşivi değiştirmez: bölüme özel kural sürümü ve optik şablon düzenlemesi (sürümlenir)
        int sablonId;
        using (var db = uygulama.Veritabani())
        {
            var sablon = db.OptikSablonlari.Single(s => s.Varsayilan && s.FakulteId == null);
            var bolum = db.Bolumler.Single(b => b.Id == db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).BolumId);
            (sablon.BolumId, sablon.FakulteId) = (bolum.Id, bolum.FakulteId); // bölümün kendi şablonu
            sablonId = sablon.Id;
            var sinav = db.Sinavlar.Single(s => s.Id == arsivVize);
            (sinav.OptikSablonId, sinav.OptikSablonAdi, sinav.OptikSablonSurumNo) = (sablon.Id, sablon.Ad, 1); // arşivdeki sınav 1. sürümle okunmuştu
            await db.SaveChangesAsync();
        }
        var bolumSurumu = await kuralBaskani.PostAsJsonAsync("/api/ayarlar/notlandirma/surumler",
            new KuralSurumuKaydi(DateTime.UtcNow.Date, 30, 70, 45, mevcut.Harfler, "Bölüm kurulu kararı"));
        Assert.True(bolumSurumu.IsSuccessStatusCode, await bolumSurumu.Content.ReadAsStringAsync());
        var sablonBilgisi = (await kuralBaskani.GetFromJsonAsync<List<OptikSablonBilgisi>>("/api/ayarlar/optik-sablonlar"))!.Single(s => s.Id == sablonId);
        (await kuralBaskani.PutAsJsonAsync($"/api/ayarlar/optik-sablonlar/{sablonId}", new OptikSablonKaydi(sablonBilgisi.Ad, sablonBilgisi.Aciklama,
            sablonBilgisi.Alanlar.Select(a => a.Alan == "Cevaplar" ? a with { Bitis = (a.Bitis ?? a.Baslangic + 30) + 10 } : a).ToList()))).EnsureSuccessStatusCode();
        var arsivEnSon = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{arsiv}/donem"))!;
        Assert.Equal(arsivOnce.Ozet.AgirlikliOrtalama, arsivEnSon.Ozet.AgirlikliOrtalama);
        Assert.Equal(arsivOnce.Ogrenciler.Select(o => (o.Harf, o.Durum)), arsivEnSon.Ogrenciler.Select(o => (o.Harf, o.Durum)));
        Assert.Equal((arsivOnce.Genel.VizeAgirligi, arsivOnce.Genel.FinalAltSiniri, arsivOnce.Genel.KuralSurumNo),
            (arsivEnSon.Genel.VizeAgirligi, arsivEnSon.Genel.FinalAltSiniri, arsivEnSon.Genel.KuralSurumNo));
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal(1, db.Sinavlar.AsNoTracking().Single(s => s.Id == arsivVize).OptikSablonSurumNo);           // okunduğu sürüm korunur
            Assert.True(db.OptikSablonSurumleri.Count(s => s.SablonId == sablonId) >= 2);                          // düzenleme yeni sürüm oldu
        }

        // Arşivdeki not değiştirilemez
        var arsivAnaliz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{arsivVize}/analiz"))!;
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PutAsJsonAsync($"/api/sinavlar/{arsivVize}/notlar/{arsivAnaliz.Ogrenciler[0].SonucId}/manuel",
            new ManuelPuanIstegi(90, "Arşivde değişiklik denemesi"))).StatusCode);
    }
}

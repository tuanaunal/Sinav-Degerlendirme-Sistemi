using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge 7. bölüm (geliştirme aşamaları) uçtan uca: tek bir ders yedi aşamanın hepsinden sırayla geçer ve her adımın sonucu
/// bir sonrakine girdi olur. Gerçek örnek dosyalar (optik, sınıf listesi, soru dosyası, açık uçlu notlar) kullanılır.
/// 1 roller ve yardımcı · 2 Bologna çıktıları · 3 optik ve puanlama · 4 soru dosyası, yapay zekâ anahtarı ve çıktı eşleştirme ·
/// 5 analizler · 6 yapay zekâ iyileştirme ve değerlendirme · 7 dönem sonu, karşılaştırma, raporlar ve arşiv.
/// </summary>
public class UctanUcaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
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

    private static async Task<T> Oku<T>(HttpResponseMessage yanit)
    {
        Assert.True(yanit.IsSuccessStatusCode, $"{yanit.RequestMessage?.Method} {yanit.RequestMessage?.RequestUri}: {(int)yanit.StatusCode} {await yanit.Content.ReadAsStringAsync()}");
        return (await yanit.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task Basarili(HttpResponseMessage yanit) =>
        Assert.True(yanit.IsSuccessStatusCode, $"{yanit.RequestMessage?.Method} {yanit.RequestMessage?.RequestUri}: {(int)yanit.StatusCode} {await yanit.Content.ReadAsStringAsync()}");

    [Fact]
    [Trait("Kabul", "UctanUca")]
    public async Task YediAsama_TekDersBastanSonaIslenir()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        int elifId, mehmetId, donemId;
        using (var db = uygulama.Veritabani())
        {
            elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
            donemId = db.AkademikDonemler.Single(d => d.AkademikYil == "2025-2026" && d.Donem == Donem.Bahar).Id;
        }

        // ---- Aşama 1: roller, yardımcı yetkisi, dönem/bölüm ----
        // Öğretim elemanı dersi açar (sorumlu olur); bölüm başkanı ekibi belirler: Elif sorumlu, Mehmet yardımcı
        var ders = await Oku<DersKarti>(await elif.PostAsJsonAsync("/api/dersler",
            new YeniDers("3301751", "Bilgisayar Mühendisliği Uygulamaları", "2025-2026", Donem.Bahar, OgretimTuru.NormalOgretim, 4)));
        await Basarili(await baskan.PutAsJsonAsync($"/api/birim/dersler/{ders.Id}/ekip", new EgitmenAtama([elifId, mehmetId], elifId)));
        var mehmetinDersi = await Oku<DersDetayi>(await mehmet.GetAsync($"/api/dersler/{ders.Id}"));
        Assert.Equal(("Yardimci", true), (mehmetinDersi.Gorevim, mehmetinDersi.Duzenleyebilir));

        // ---- Aşama 3: optik ve öğrenci verileri (yardımcı yükler) ----
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Icerik("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var vize = await Oku<SinavBilgisi>(await mehmet.PostAsync($"/api/dersler/{ders.Id}/sinavlar/vize/dosyalar", form));
        Assert.Equal((120, "Ara Sınav (Vize)"), (vize.SinifMevcudu, vize.Ad));
        var v = $"/api/sinavlar/{vize.Id}";

        // ---- Aşama 4: soru dosyası, yapay zekâ ile cevap ayrıştırma (onaylanmadan kesinleşmez) ----
        var soru = new MultipartFormDataContent { { Icerik("Vize_Sorulari_3301751.docx"), "dosya", "Vize_Sorulari.docx" } };
        await Basarili(await mehmet.PostAsync($"{v}/soru-dosyasi", soru));
        var oneri = await Oku<AnahtarOnerisi>(await mehmet.PostAsJsonAsync($"{v}/soru-dosyasi/ayristir", new AyristirmaIstegi(true)));
        Assert.Equal(25, oneri.Sorular.Count);
        Assert.Empty((await Oku<List<CevapAnahtariSurumBilgisi>>(await mehmet.GetAsync($"{v}/cevap-anahtari/surumler"))));
        var mevcut = await Oku<CevapAnahtari>(await mehmet.GetAsync($"{v}/cevap-anahtari"));
        var b = mevcut.OptikSecenekleri.Single(o => o.CevapAnahtariMi && o.Kitapcik == 'B').Cevaplar.Select(c => c.ToString()).ToList();
        await Basarili(await mehmet.PutAsJsonAsync($"{v}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [],
            [new KitapcikCevaplari('A', oneri.Sorular.Select(s => s.Cevap).ToList()), new KitapcikCevaplari('B', b)],
            oneri.Sorular.Select(s => new SoruMetniKaydi(s.SoruNo, s.Metin, s.Secenekler)).ToList(), oneri.CagriId)));
        Assert.Single(await Oku<List<CevapAnahtariSurumBilgisi>>(await mehmet.GetAsync($"{v}/cevap-anahtari/surumler")));

        // Veri eşleştirme: şüpheli eşleşmeler öneri olarak gelir, onaylanınca birleşir; kitapçığı boş olana kitapçık seçilir
        var esl = await Oku<EslestirmeDurumu>(await mehmet.GetAsync($"{v}/eslestirme"));
        foreach (var k in esl.BekleyenKagitlar)
            if (k.OneriSonucId is { } o) await Basarili(await mehmet.PostAsJsonAsync($"{v}/eslestirme/eslestir", new ElleEslestir(k.Id, o)));
            else await Basarili(await mehmet.PostAsync($"{v}/eslestirme/gozardi/{k.Id}", null));
        esl = await Oku<EslestirmeDurumu>(await mehmet.GetAsync($"{v}/eslestirme"));
        foreach (var e in esl.Eslesenler.Where(e => e.Kitapcik is null))
            await Basarili(await mehmet.PostAsJsonAsync($"{v}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B')));
        await Basarili(await mehmet.PostAsync($"{v}/eslestirme/tamamla", null));
        await Basarili(await mehmet.PostAsync($"{v}/notlar/tamamla", null));
        var notlar = await Oku<NotListesi>(await mehmet.GetAsync($"{v}/notlar"));
        Assert.True(notlar.Satirlar.Count(s => s.SinavaGirdi) >= 100);

        // Kitapçık soru eşleştirmesi (B → A) ve öğrenme çıktıları
        var bdenAya = File.ReadAllLines(Path.Combine(Ornek, "_dogrulama", "vize_cevap_anahtari.txt"))
            .Where(l => l.StartsWith('B') && l.Contains('→')).Select(l => (int?)int.Parse(l.Split('→')[1].Trim()[1..])).ToList();
        await Basarili(await mehmet.PutAsJsonAsync($"{v}/kitapcik-eslestirme", new KitapcikEslestirmeKaydi([new('B', bdenAya)])));

        // ---- Aşama 2: Bologna'daki ders öğrenme çıktıları (aynı ders kodunun önceki döneminden) ----
        var ciktilar = await Oku<CiktiDurumu>(await mehmet.PostAsync($"{v}/ogrenme-ciktilari/getir", null));
        Assert.Equal(5, ciktilar.Ciktilar.Count);
        var oc = ciktilar.Ciktilar.ToDictionary(c => c.SiraNo, c => c.Id);

        // Yapay zekâ soru–çıktı önerisi; kabul edilir, önerisiz sorular elle ÖÇ1'e bağlanır ve sınav tamamlanır
        var ciktiOnerisi = await Oku<CiktiOnerisi>(await mehmet.PostAsJsonAsync($"{v}/ogrenme-ciktilari/oneri", new CiktiOneriIstegi()));
        var iliskiler = ciktiOnerisi.Oneriler.SelectMany(o => o.Iliskiler).ToList();
        foreach (var no in Enumerable.Range(1, 25).Where(n => ciktiOnerisi.Oneriler.All(o => o.SoruNo != n)))
            iliskiler.Add(new(no, oc[1], "Birincil", 100));
        await Basarili(await mehmet.PutAsJsonAsync($"{v}/ogrenme-ciktilari/eslestirme", new CiktiEslestirmeKaydi(null, true, iliskiler, ciktiOnerisi.CagriId)));
        Assert.Equal("Tamamlandi", (await Oku<SinavBilgisi>(await mehmet.GetAsync($"/api/dersler/{ders.Id}/sinavlar/vize"))).Durum);

        // ---- Aşama 5: öğrenci, soru, çıktı analizleri ----
        var analiz = await Oku<SinavAnaliziYaniti>(await elif.GetAsync($"{v}/analiz"));
        Assert.Equal(25, analiz.Sorular.Count);
        Assert.Equal(analiz.Ozet.Giren, notlar.Satirlar.Count(s => s.SinavaGirdi));
        Assert.True(analiz.MaddeAnalizi!.Yeterli);                                     // madde güçlük ve ayırt edicilik
        Assert.All(analiz.Sorular.Where(q => !q.Iptal), q => Assert.NotNull(q.Guclik));
        Assert.Contains(analiz.Ciktilar, c => c.BasariOrani is not null && c.Detay is { Count: > 0 }); // çıktı başarısı ve hesap dökümü
        Assert.Equal(3, analiz.OrnekKagitlar!.Count);                                   // yüksek / orta / düşük örnek kâğıt
        var ogrenci = await Oku<OgrenciAnalizi>(await elif.GetAsync($"{v}/analiz/ogrenci/{analiz.OrnekKagitlar[0].SonucId}"));
        Assert.Equal(25, ogrenci.Sorular.Count);
        Assert.NotNull(ogrenci.Ciktilar);
        // Grup başına seçilebilir sayıda örnek kâğıt: ayrık gruplar, yüksek ≥ orta ≥ düşük, soru soru cevap ve puan
        var ornekler = await Oku<OrnekKagitlarYaniti>(await elif.GetAsync($"{v}/analiz/ornek-kagitlar?sayi=3"));
        Assert.Equal((3, false), (ornekler.Sayi, ornekler.KimlikGizli));
        Assert.Equal(["Yuksek", "Orta", "Dusuk"], ornekler.Gruplar.Select(g => g.Duzey));
        Assert.All(ornekler.Gruplar, g => Assert.Equal(3, g.Kagitlar.Count));
        var tumu = ornekler.Gruplar.SelectMany(g => g.Kagitlar).ToList();
        Assert.Equal(9, tumu.Select(k => k.SonucId).Distinct().Count());
        Assert.True(ornekler.Gruplar[0].Kagitlar.Min(k => k.DuzeltilmisPuan) >= ornekler.Gruplar[1].Kagitlar.Max(k => k.DuzeltilmisPuan));
        Assert.True(ornekler.Gruplar[1].Kagitlar.Min(k => k.DuzeltilmisPuan) >= ornekler.Gruplar[2].Kagitlar.Max(k => k.DuzeltilmisPuan));
        Assert.All(tumu, k => Assert.Equal(25, k.Sorular.Count(q => q.DogruCevap is not null)));
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.GetAsync($"{v}/analiz/ornek-kagitlar?sayi=11")).StatusCode);
        // Seçilen sayı sınava kaydedilir: Sınav Raporu ve sayı verilmeyen istekler bu sayıyla hazırlanır; bölüm başkanı değiştiremez
        Assert.Equal(HttpStatusCode.NoContent, (await elif.PutAsJsonAsync($"{v}/analiz/ornek-kagitlar/sayi", new OrnekSayisi(3))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{v}/analiz/ornek-kagitlar/sayi", new OrnekSayisi(0))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.PutAsJsonAsync($"{v}/analiz/ornek-kagitlar/sayi", new OrnekSayisi(2))).StatusCode);
        Assert.Equal(9, (await Oku<SinavAnaliziYaniti>(await elif.GetAsync($"{v}/analiz"))).OrnekKagitlar!.Count);
        Assert.Equal(3, (await Oku<OrnekKagitlarYaniti>(await elif.GetAsync($"{v}/analiz/ornek-kagitlar"))).Sayi);
        // Rapor bölüm başkanlığına gönderilmeden bölüm başkanı analizi göremez; gönderilince kimlik gizli görür
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"{v}/analiz")).StatusCode);
        await elif.SinavRaporunuGonderAsync(vize.Id);
        Assert.True((await Oku<SinavAnaliziYaniti>(await baskan.GetAsync($"{v}/analiz"))).KimlikGizli);
        var baskanOrnek = await Oku<OrnekKagitlarYaniti>(await baskan.GetAsync($"{v}/analiz/ornek-kagitlar?sayi=2"));
        Assert.True(baskanOrnek.KimlikGizli);
        Assert.All(baskanOrnek.Gruplar.SelectMany(g => g.Kagitlar), k => Assert.Equal("(kimlik gizli)", k.AdSoyad));
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PutAsJsonAsync($"{v}/analiz/ornek-kagitlar/sayi", new OrnekSayisi(1))).StatusCode);
        // Gönderilmiş rapor kilitlidir; değerlendirmeye devam etmek için ekip gönderimi geri çeker
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PutAsJsonAsync($"{v}/degerlendirme", new DegerlendirmeKaydi("Deneme"))).StatusCode);
        Assert.True((await elif.PostAsJsonAsync($"{v}/rapor-gonderimi/geri-cek", new { })).IsSuccessStatusCode);

        // ---- Aşama 6: yapay zekâ destekli değerlendirme ve iyileştirme ----
        var oneriler = await Oku<List<OneriBilgisi>>(await elif.PostAsync($"{v}/oneriler/uret", null));
        Assert.NotEmpty(oneriler);
        Assert.All(oneriler, o => Assert.NotEmpty(o.Dayanaklar));                      // her öneri sayılarla gerekçeli
        await Basarili(await elif.PutAsJsonAsync($"{v}/oneriler/{oneriler[0].Id}", new OneriKarari("Kabul", null)));
        await Basarili(await mehmet.PutAsJsonAsync($"{v}/degerlendirme", new { metin = "Sınav genel olarak dengeli; S17 ifadesi gözden geçirilecek." }));
        var onlem = await elif.PostAsJsonAsync($"/api/dersler/{ders.Id}/onlemler",
            new OnlemKaydi("OgrenmeCiktisi", 1, "ÖÇ1 başarısı eşiğe yakın", "Haftalık uygulama oturumu eklenecek"));
        await Basarili(onlem);

        // ---- Aşama 7: dönem sonu, karşılaştırma, raporlar, arşiv ----
        // Açık uçlu final
        var fForm = new MultipartFormDataContent { { new StringContent("AcikUclu"), "format" } };
        fForm.Add(Icerik("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var final = await Oku<SinavBilgisi>(await elif.PostAsync($"/api/dersler/{ders.Id}/sinavlar/final/dosyalar", fForm));
        var f = $"/api/sinavlar/{final.Id}";
        await Basarili(await elif.PutAsJsonAsync($"{f}/acik-uclu/soru-ayarlari", new SoruAyarlari(10, 100, true, [])));
        await Basarili(await elif.PostAsync($"{f}/acik-uclu/notlar",
            new MultipartFormDataContent { { Icerik("Final_Acik_Uclu_Notlar_3301751.xlsx"), "dosya", "final.xlsx" } }));
        await Basarili(await elif.PostAsync($"{f}/notlar/tamamla", null));
        (await Oku<CiktiDurumu>(await elif.GetAsync($"{f}/ogrenme-ciktilari"))).Ciktilar.ForEach(c => oc[c.SiraNo] = c.Id);
        await Basarili(await elif.PutAsJsonAsync($"{f}/ogrenme-ciktilari/eslestirme", new CiktiEslestirmeKaydi(null, true,
            [.. Enumerable.Range(1, 10).Select(n => new SoruCiktiIliskisi(n, oc[n % 5 + 1], "Birincil", 100))])));

        // Dönem değerlendirmesi açılır: vize %40 + final %60, harf notları oluşur
        Assert.True((await Oku<DersDetayi>(await elif.GetAsync($"/api/dersler/{ders.Id}"))).DonemDegerlendirmeAcik);
        var donem = await Oku<DonemAnaliziYaniti>(await elif.GetAsync($"/api/dersler/{ders.Id}/donem"));
        Assert.Equal(["Ara Sınav (Vize)", "Final"], donem.Sinavlar.Select(s => s.Sinav));
        Assert.True(donem.Ozet.Toplam >= 100);
        Assert.Equal(donem.Ozet.Toplam, donem.HarfDagilimi.Sum(h => h.Sayi));
        Assert.Contains(donem.Ciktilar, c => c.DonemBasarisi is not null);

        // Önceki dönemlerle karşılaştırma (aynı ders kodu)
        var karsilastirma = await Oku<KarsilastirmaYaniti>(await elif.GetAsync($"/api/dersler/{ders.Id}/karsilastirma"));
        Assert.True(karsilastirma.Donemler.Count >= 2);
        Assert.Contains(karsilastirma.Donemler, d => d.DersId == ders.Id && d.Secili && d.Degerlendirildi);

        // Raporlar üç biçimde
        foreach (var (yol, tur) in new[]
        {
            ($"{v}/analiz/rapor", "application/pdf"),
            ($"{v}/analiz/rapor?bicim=docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            ($"{v}/analiz/rapor?bicim=xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
            ($"{v}/analiz/ogrenci/{analiz.OrnekKagitlar[0].SonucId}/rapor?bicim=docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            ($"{v}/analiz/ornek-kagitlar/rapor?sayi=3", "application/pdf"),
            ($"{v}/analiz/ornek-kagitlar/rapor?sayi=2&bicim=docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            ($"{v}/analiz/ornek-kagitlar/rapor?sayi=1&bicim=xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
            ($"/api/dersler/{ders.Id}/donem/rapor", "application/pdf"),
            ($"/api/dersler/{ders.Id}/donem/cikti-raporu?bicim=xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
            ($"/api/dersler/{ders.Id}/onlemler/rapor?bicim=docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            ($"/api/dersler/{ders.Id}/karsilastirma/rapor", "application/pdf"),
        })
        {
            var r = await elif.GetAsync(yol);
            await Basarili(r);
            Assert.Equal(tur, r.Content.Headers.ContentType!.MediaType);
            Assert.True((await r.Content.ReadAsByteArrayAsync()).Length > 500, yol);
        }
        // Bölüm raporu (bölüm başkanı)
        await Basarili(await baskan.GetAsync("/api/birim/rapor/indir?akademikYil=2025-2026&bicim=xlsx"));

        // Arşiv: dönem kapatılıp arşivlenir; arşivdeki ders salt okunur, analiz okunmaya devam eder
        await Basarili(await dekanlik.PostAsJsonAsync($"/api/tanimlar/donemler/{donemId}/durum", new { durum = "Kapali" }));
        await Basarili(await dekanlik.PostAsJsonAsync($"/api/tanimlar/donemler/{donemId}/durum", new { durum = "Arsiv" }));
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PutAsJsonAsync($"{v}/degerlendirme", new { metin = "Arşivden sonra değişiklik" })).StatusCode);
        Assert.Equal("Arsiv", (await Oku<DersDetayi>(await elif.GetAsync($"/api/dersler/{ders.Id}"))).DonemDurumu);
        await Basarili(await elif.GetAsync($"{v}/analiz"));

        // Denetim kaydı: kritik işlemler yazılmıştır
        using (var db = uygulama.Veritabani())
        {
            var islemler = db.IslemKayitlari.Where(k => k.DersId == ders.Id).Select(k => k.Islem).ToList();
            foreach (var beklenen in new[] { "Ders oluşturuldu", "Sınav dosyaları yüklendi", "Cevap anahtarı kaydedildi", "Veri eşleştirme tamamlandı" })
                Assert.Contains(beklenen, islemler);
        }
    }
}

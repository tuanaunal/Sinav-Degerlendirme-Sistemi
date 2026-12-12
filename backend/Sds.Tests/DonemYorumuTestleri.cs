using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Tests;

/// <summary>
/// Dönem değerlendirmesinde yapay zekâ (hocanın şartı: yapay zekâ analiz ve değerlendirmede aktif kullanılır). Yorum dönemin bütün
/// sınavlarını, çıktıları ve önceki dönemi kapsar; sayılar dönem analiziyle karşılaştırılır; öneriler MÜDEK önlemine dönüştürülür.
/// </summary>
public class DonemYorumuTestleri(SahteGeminiUygulamasi uygulama) : IClassFixture<SahteGeminiUygulamasi>
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static string Y(decimal d) => d.ToString("0.#", Tr);

    /// <summary>Aynı kodlu iki dönem (2025-2026 Güz ve 2026-2027 Güz), her birinde vize + final, 5 öğrenci, ÖÇ1 ve ÖÇ2.</summary>
    private async Task<(int Onceki, int Simdiki)> Hazirla(string kod)
    {
        using var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var bolumId = db.Bolumler.OrderBy(b => b.Id).First().Id;
        Ders Ders(string yil, decimal[] vize, decimal[] final)
        {
            var d = new Ders { Kod = kod, Ad = "Dönem Yorumu Dersi", AkademikYil = yil, Donem = Donem.Guz, Sinif = 3, BolumId = bolumId };
            d.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
            var oc1 = new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Birinci çıktı." };
            var oc2 = new OgrenmeCiktisi { SiraNo = 2, Aciklama = "İkinci çıktı." };
            d.OgrenmeCiktilari.AddRange([oc1, oc2]);
            var ogrenciler = Enumerable.Range(0, 5).Select(i => new Ogrenci { OgrenciNo = $"{kod}{yil[..4]}{i}", AdSoyad = $"DÖNEM ÖĞRENCİ {i}" }).ToList();
            foreach (var (tur, puan) in new[] { (SinavTuru.Vize, vize), (SinavTuru.Final, final) })
            {
                var s = new Sinav { Ders = d, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 2, MaksimumPuan = 100, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
                s.Sorular.AddRange([new SinavSorusu { SoruNo = 1, Puan = 50 }, new SinavSorusu { SoruNo = 2, Puan = 50 }]);
                s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc1, SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
                s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc2, SoruNo = 2, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
                for (var i = 0; i < 5; i++)
                {
                    var p1 = Math.Min(50, puan[i]);
                    s.Sonuclar.Add(new SinavSonucu
                    {
                        Ogrenci = ogrenciler[i], Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = puan[i],
                        SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = p1 }, new SoruCevabi { SoruNo = 2, Puan = puan[i] - p1 }],
                    });
                }
                db.Sinavlar.Add(s);
            }
            db.Dersler.Add(d);
            return d;
        }
        var onceki = Ders("2025-2026", [90, 80, 70, 60, 50], [95, 85, 75, 65, 55]);
        var simdiki = Ders("2026-2027", [80, 60, 55, 40, 30], [70, 65, 50, 45, 20]);
        await db.SaveChangesAsync();
        return (onceki.Id, simdiki.Id);
    }

    private async Task SaglayiciAsync(YzSaglayiciTuru tur)
    {
        using var db = uygulama.Veritabani();
        var ayar = await db.YzAyarlari.FirstOrDefaultAsync();
        if (ayar is null) db.YzAyarlari.Add(ayar = new YzAyari());
        ayar.Etkin = true;
        ayar.Saglayici = tur;
        await db.SaveChangesAsync();
    }

    private static JsonObject D(string tur, decimal deger, int cikti = 0, string sinav = "") =>
        new() { ["tur"] = tur, ["sinav"] = sinav, ["ciktiNo"] = cikti, ["deger"] = deger };

    private static Func<CancellationToken, Task<YzYaniti>> Yanit(string yorum, params JsonObject[] oneriler) => _ =>
        Task.FromResult(new YzYaniti(new JsonObject { ["yorum"] = yorum, ["oneriler"] = new JsonArray(oneriler.Select(o => (JsonNode)o).ToArray()) }.ToJsonString(),
            "gemini-test", 1, 1));

    private static JsonObject Oneri(string baslik, string metin, int cikti, params JsonObject[] dayanaklar) => new()
    {
        ["baslik"] = baslik, ["metin"] = metin, ["hedefTuru"] = cikti > 0 ? "cikti" : "genel", ["ciktiNo"] = cikti,
        ["dayanaklar"] = new JsonArray(dayanaklar.Select(d => (JsonNode)d).ToArray()),
    };

    [Fact]
    [Trait("Kabul", "K8")]
    public async Task DonemYorumu_OncekiDonemleKarsilastirir_SayilarDenetlenir_OnlemeDonusur()
    {
        var (oncekiId, id) = await Hazirla("9995201");
        await SaglayiciAsync(YzSaglayiciTuru.Gemini);
        YzServisi.TekrarBeklemeleri = [TimeSpan.Zero, TimeSpan.Zero];
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var a = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{id}/donem"))!;
        var p = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{oncekiId}/donem"))!;
        var vize = a.Sinavlar.First();
        var oc2 = a.Ciktilar.Single(c => c.SiraNo == 2).DonemBasarisi!.Value;
        var oncekiOc2 = p.Ciktilar.Single(c => c.SiraNo == 2).DonemBasarisi!.Value;
        var s = uygulama.Saglayici;

        // Henüz yorum yok
        Assert.Equal(HttpStatusCode.NoContent, (await elif.GetAsync($"/api/dersler/{id}/donem/yorum")).StatusCode);

        // Doğru sayılar: dönem, sınav ve önceki dönem değerleri; yüzde önce yazılan çıktı biçimi de tanınır
        s.Sifirla();
        s.Sira.Enqueue(Yanit(
            $"Dönem ağırlıklı ortalaması 100 üzerinden {Y(a.Ozet.AgirlikliOrtalama!.Value)}, dönem başarı oranı %{Y(a.Ozet.BasariOrani!.Value)} olmuştur. " +
            $"{vize.Sinav} ortalaması {Y(vize.Ortalama!.Value)} olarak gerçekleşmiştir. Önceki dönemde ortalama {Y(p.Ozet.AgirlikliOrtalama!.Value)} idi.\n" +
            $"ÖÇ2 dönem başarısı %{Y(oc2)} ile önceki dönemdeki %{Y(oncekiOc2)} değerinin gerisinde kalmıştır.",
            Oneri("ÖÇ2 konularını pekiştirin", $"ÖÇ2 dönem başarısı %{Y(oc2)} olup uygulama saatleri artırılmalıdır.", 2,
                D("ciktiDonemBasari", oc2, 2), D("oncekiCiktiBasari", oncekiOc2, 2), D("sinavOrtalama", vize.Ortalama!.Value, sinav: "Vize")),
            Oneri("Genel tekrar oturumu", "Final öncesi genel tekrar oturumu düzenlenmelidir.", 0, D("donemOrtalama", a.Ozet.AgirlikliOrtalama!.Value)),
            Oneri("Hatalı öneri", "ÖÇ1 için ek ödev verilmelidir.", 1, D("ciktiDonemBasari", 99, 1))));
        var yanit = await elif.PostAsync($"/api/dersler/{id}/donem/yorum", null);
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var y = (await yanit.Content.ReadFromJsonAsync<DonemYorumuYaniti>())!;
        Assert.Equal(("gemini-test", "2025-2026 Güz", 3), (y.Model, y.OncekiDonem, y.Oneriler.Count));
        Assert.False(y.Tutarli);                                         // yalnızca "Hatalı öneri" tutarsız
        Assert.True(y.Oneriler[0].Tutarli, y.Oneriler[0].TutarlilikNotu);
        Assert.True(y.Oneriler[1].Tutarli, y.Oneriler[1].TutarlilikNotu);
        Assert.False(y.Oneriler[2].Tutarli);
        Assert.Single(y.Tutarsizliklar);
        Assert.Contains("ÖÇ1 dönem başarısı %99", y.Tutarsizliklar[0]);
        Assert.Equal(("OgrenmeCiktisi", 2), (y.Oneriler[0].HedefTuru, y.Oneriler[0].CiktiNo!.Value));
        Assert.True(y.DenetlenenSayi >= 10, $"denetlenen {y.DenetlenenSayi}");
        using (var db = uygulama.Veritabani())
            Assert.DoesNotContain("DÖNEM ÖĞRENCİ", db.YzCagrilari.AsNoTracking().Single(c => c.Id == y.CagriId).GonderilenMetin);

        // Yanlış yorum sayıları da yakalanır
        s.Sifirla();
        s.Sira.Enqueue(Yanit($"Dönem ortalaması {Y(a.Ozet.AgirlikliOrtalama!.Value + 20)} olmuştur. ÖÇ2 dönem başarısı %{Y(oc2 + 25)} olarak ölçülmüştür. ÖÇ7 başarısı %40 olmuştur."));
        var hatali = (await (await elif.PostAsync($"/api/dersler/{id}/donem/yorum", null)).Content.ReadFromJsonAsync<DonemYorumuYaniti>())!;
        Assert.Equal(3, hatali.Tutarsizliklar.Count);

        // "bu çıktının başarı oranı": oran genel başarı oranı değil, aynı cümlede anılan çıktınındır; başka cümledeki çıktı sayılmaz
        var vizeOc2 = a.Ciktilar.Single(c => c.SiraNo == 2).Sinavlar[0].Basari!.Value;
        List<(string, bool Tutarli, decimal?)> Denetim(string metin) => Sds.Api.Degerlendirme.DonemYorumu.MetinDenetimi(metin, a, null);
        const string uzun = "konusu ders boyunca birçok farklı uygulamayla ele alınmış olup bu çıktının vize sınavındaki";
        Assert.DoesNotContain(a.Sinavlar.Select(x => x.BasariOrani).Append(a.Ozet.BasariOrani), x => Math.Abs(x!.Value - vizeOc2) <= 1);
        Assert.Equal([true], Denetim($"ÖÇ2 {uzun} başarı oranı %{Y(vizeOc2)} olmuştur.").Select(x => x.Tutarli));
        Assert.Equal([false], Denetim($"ÖÇ2 {uzun} başarı oranı %97,0 olmuştur.").Select(x => x.Tutarli));
        Assert.Equal([false], Denetim($"ÖÇ2 {uzun} değerine bakılmıştır. Genel başarı oranı %{Y(vizeOc2)} olmuştur.").Select(x => x.Tutarli));

        // Son yorum kayıttan okunur (en son üretilen); bölüm başkanı okur ama üretemez
        var son = (await elif.GetFromJsonAsync<DonemYorumuYaniti>($"/api/dersler/{id}/donem/yorum"))!;
        Assert.Equal(hatali.CagriId, son.CagriId);
        // Dönem raporu (Word) son yorumu ekrandakiyle aynı içerir; resmî belgede yapay zekâ ve model adı geçmez
        using (var doc = WordprocessingDocument.Open(new MemoryStream(await elif.GetByteArrayAsync($"/api/dersler/{id}/donem/rapor?bicim=word")), false))
        {
            var metin = string.Join(" ", doc.MainDocumentPart!.Document.Body!.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>().Select(x => x.InnerText));
            Assert.Contains("DÖNEM DEĞERLENDİRMESİ VE ÖNERİLER", metin);
            Assert.DoesNotContain("yapay zek", metin, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("gemini", metin, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(son.Yorum[..40], metin);
            Assert.DoesNotContain("uyuşmuyor", metin); // sayı denetiminin uyarıları yalnızca ekranda
        }

        // Bölüm başkanı dönem yorumunu rapor gönderildikten sonra görür; gönderilmiş raporun yorumu değiştirilemez
        var baskan = await uygulama.GirisYapmisIstemciAsync("ahmet.arslan@selcuk.edu.tr", "ahmet.arslan20101*");
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/dersler/{id}/donem/yorum")).StatusCode);
        await elif.DersRaporlariniGonderAsync(id);
        Assert.Equal(hatali.CagriId, (await baskan.GetFromJsonAsync<DonemYorumuYaniti>($"/api/dersler/{id}/donem/yorum"))!.CagriId);
        Assert.Contains((await baskan.PostAsync($"/api/dersler/{id}/donem/yorum", null)).StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound, HttpStatusCode.Conflict });

        // Öneri sürekli iyileştirme önlemine dönüştürülür (bir kez); başka dersin yorum çağrısı kabul edilmez
        var o = y.Oneriler[0];
        var kayit = new OnlemKaydi(o.HedefTuru, o.CiktiNo, o.Baslik, o.Metin, YzCagriId: y.CagriId);
        var ekle = await elif.PostAsJsonAsync($"/api/dersler/{id}/onlemler", kayit);
        Assert.True(ekle.IsSuccessStatusCode, await ekle.Content.ReadAsStringAsync());
        var onlem = (await ekle.Content.ReadFromJsonAsync<OnlemBilgisi>())!;
        Assert.Equal(("OgrenmeCiktisi", 2, "2027-2028"), (onlem.HedefTuru, onlem.HedefNo!.Value, onlem.UygulamaAkademikYil));
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/dersler/{id}/onlemler", kayit)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"/api/dersler/{oncekiId}/onlemler", kayit with { Sorun = "Başka bir sorun metni" })).StatusCode);
        using (var db = uygulama.Veritabani())
            Assert.Contains(db.IslemKayitlari.AsNoTracking().Where(k => k.Islem == "Sürekli iyileştirme önlemi eklendi").Select(k => k.Ayrinti).ToList(),
                x => x != null && x.Contains("yapay zekâ dönem önerisinden (gemini-test"));
    }

    /// <summary>Deneme sağlayıcısının yerel yorumu (yapay zekâ değil) denetimden tutarlı geçer: yanlış alarm yok.</summary>
    [Fact]
    public async Task DenemeSaglayicisi_YerelYorum_TutarliSayilir()
    {
        var (_, id) = await Hazirla("9995202");
        await SaglayiciAsync(YzSaglayiciTuru.Deneme);
        try
        {
            var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
            var yanit = await elif.PostAsync($"/api/dersler/{id}/donem/yorum", null);
            Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
            var y = (await yanit.Content.ReadFromJsonAsync<DonemYorumuYaniti>())!;
            Assert.True(y.Tutarli, string.Join("; ", y.Tutarsizliklar));
            Assert.True(y.DenetlenenSayi >= 4, $"denetlenen {y.DenetlenenSayi}");
            Assert.Equal("2025-2026 Güz", y.OncekiDonem);
        }
        finally { await SaglayiciAsync(YzSaglayiciTuru.Gemini); }
    }

    /// <summary>İlk kurulumda API anahtarı tanımlı sağlayıcı seçilir: Gemini, yoksa Claude, ikisi de yoksa Deneme.</summary>
    [Fact]
    public void IlkKurulum_AnahtarTanimliSaglayiciSecilir()
    {
        static IConfiguration Ayar(params (string, string)[] x) => new ConfigurationBuilder().AddInMemoryCollection(x.Select(p => KeyValuePair.Create(p.Item1, (string?)p.Item2))).Build();
        Assert.Equal(YzSaglayiciTuru.Gemini, BaslangicVerisi.VarsayilanSaglayici(Ayar(("Yz:Gemini:ApiKey", "g"), ("Yz:Claude:ApiKey", "c"))));
        Assert.Equal(YzSaglayiciTuru.Claude, BaslangicVerisi.VarsayilanSaglayici(Ayar(("Yz:Claude:ApiKey", "c"))));
        Assert.Equal(YzSaglayiciTuru.Deneme, BaslangicVerisi.VarsayilanSaglayici(Ayar(("Yz:Gemini:ApiKey", " "))));
    }
}

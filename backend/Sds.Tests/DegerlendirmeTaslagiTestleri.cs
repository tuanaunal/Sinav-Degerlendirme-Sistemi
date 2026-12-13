using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Tests;

/// <summary>
/// Yapay zekâ "Sınavın Değerlendirmesi" taslağı (hocanın şartı: yapay zekâ analiz ve değerlendirmede aktif kullanılır; yönerge K8:
/// yapay zekâ önerileri gerçek sayısal analizlerle tutarlıdır). Taslaktaki sayılar analizle karşılaştırılır, taslak kaydedilmez;
/// öğretim elemanı kaydedince taslağı üreten model sınav kaydına ve rapora geçer.
/// </summary>
public class DegerlendirmeTaslagiTestleri(SahteGeminiUygulamasi uygulama) : IClassFixture<SahteGeminiUygulamasi>
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static string Y(decimal d) => d.ToString("0.#", Tr);

    /// <summary>2 soruluk açık uçlu sınav, 5 öğrenci, ÖÇ1 (S1) ve ÖÇ2 (S2).</summary>
    private async Task<(int DersId, int SinavId)> Hazirla(string kod)
    {
        using var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var ders = new Ders { Kod = kod, Ad = "Taslak Test Dersi", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 3, BolumId = db.Bolumler.OrderBy(b => b.Id).First().Id };
        ders.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        var oc1 = new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Birinci çıktı açıklaması." };
        var oc2 = new OgrenmeCiktisi { SiraNo = 2, Aciklama = "İkinci çıktı açıklaması." };
        ders.OgrenmeCiktilari.AddRange([oc1, oc2]);
        var s = new Sinav { Ders = ders, Tur = SinavTuru.Vize, Format = SinavFormati.AcikUclu, SoruSayisi = 2, MaksimumPuan = 100, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
        s.Sorular.AddRange([new SinavSorusu { SoruNo = 1, Puan = 50 }, new SinavSorusu { SoruNo = 2, Puan = 50 }]);
        s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc1, SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
        s.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc2, SoruNo = 2, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
        decimal[] s1 = [50, 40, 30, 20, 10], s2 = [50, 50, 25, 0, 0];
        for (var i = 0; i < 5; i++)
            s.Sonuclar.Add(new SinavSonucu
            {
                Ogrenci = new Ogrenci { OgrenciNo = $"{kod}{i}", AdSoyad = $"TASLAK ÖĞRENCİ {i}" },
                Eslesme = EslesmeDurumu.NotDosyasindan, HamPuan = s1[i] + s2[i],
                SoruCevaplari = [new SoruCevabi { SoruNo = 1, Puan = s1[i] }, new SoruCevabi { SoruNo = 2, Puan = s2[i] }],
            });
        db.Sinavlar.Add(s);
        await db.SaveChangesAsync();
        return (ders.Id, s.Id);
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

    private static Func<CancellationToken, Task<YzYaniti>> Json(string metin, params JsonObject[] dayanaklar) => _ =>
        Task.FromResult(new YzYaniti(new JsonObject { ["metin"] = metin, ["dayanaklar"] = new JsonArray(dayanaklar.Select(d => (JsonNode)d).ToArray()) }.ToJsonString(),
            "gemini-test", 1, 1));

    private static JsonObject D(string tur, decimal deger, int soru = 0, int cikti = 0) =>
        new() { ["tur"] = tur, ["soruNo"] = soru, ["ciktiNo"] = cikti, ["sik"] = "", ["deger"] = deger };

    [Fact]
    [Trait("Kabul", "K8")]
    public async Task Taslak_SayilarAnalizleKarsilastirilir_KaydedilinceModelSaklanir()
    {
        var (_, id) = await Hazirla("9995101");
        var (_, digerId) = await Hazirla("9995102");
        await SaglayiciAsync(YzSaglayiciTuru.Gemini);
        YzServisi.TekrarBeklemeleri = [TimeSpan.Zero, TimeSpan.Zero];
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var a = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{id}/analiz"))!;
        var (s1, s2) = (a.Sorular.Single(q => q.SoruNo == 1).BasariOrani, a.Sorular.Single(q => q.SoruNo == 2).BasariOrani);
        var oc2 = a.Ciktilar.Single(c => c.SiraNo == 2).BasariOrani!.Value;
        var s = uygulama.Saglayici;

        // 1) Doğru sayılarla yazılmış taslak: metindeki ve dayanaklardaki bütün sayılar tutarlı
        s.Sifirla();
        s.Sira.Enqueue(Json(
            $"Sınava 5 öğrenci katılmış, sınav ortalaması 100 üzerinden {Y(a.Ozet.Ortalama!.Value)}, medyan {Y(a.Ozet.Medyan!.Value)} olarak hesaplanmıştır.\n" +
            $"En düşük başarı S2 (%{Y(s2)}) sorusunda, en yüksek başarı S1 (%{Y(s1)}) sorusunda gözlenmiştir.\n" +
            // Gemini bazen yüzdeyi önce yazar: yüzde sonraki soruya aittir, önceki soruya yazılmaz
            $"Başarı sıralaması %{Y(s1)} ile S1 (güçlük yüksek) ve %{Y(s2)} ile S2 biçimindedir.\n" +
            $"En yüksek başarı %{Y(s1)} oranıyla S1 (p: 0,6) ve %{Y(s2)} oranıyla S2 sorularında görülmüştür.\n" +
            // "%25,5 oranı ile ÖÇ3": yüzde, önceki cümledeki çıktıya değil sonrakine aittir
            $"İzlenecek çıktılardan biri ÖÇ1'dir. En düşük başarı %{Y(oc2)} oranı ile ÖÇ2 için hesaplanmıştır.\n" +
            // Eşik değerleri oran sayılmaz (gerçek Gemini metinlerinden)
            "Başarı oranı %50,0'ın altında kalan ÖÇ2 ve ÖÇ1 %50 başarı eşiğinin üzerindeki çıktılar ayrıca izlenmelidir.\n" +
            $"ÖÇ2 başarısı %{Y(oc2)} ile eşiğin altında kalmıştır; ilgili konuların pekiştirilmesi önerilmektedir.",
            D("soruBasari", s2, soru: 2), D("ciktiBasari", oc2, cikti: 2), D("ortalama", a.Ozet.Ortalama!.Value)));
        var yanit = await elif.PostAsync($"/api/sinavlar/{id}/degerlendirme/taslak", null);
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var t = (await yanit.Content.ReadFromJsonAsync<DegerlendirmeTaslakYaniti>())!;
        Assert.True(t.Tutarli, string.Join("; ", t.Tutarsizliklar));
        Assert.Equal("gemini-test", t.Model);
        Assert.True(t.DenetlenenSayi >= 7, $"denetlenen {t.DenetlenenSayi}"); // 3 dayanak + ortalama, medyan, S2, S1, ÖÇ2
        // Taslak kaydedilmez; öğrenci kimliği gönderilmez
        using (var db = uygulama.Veritabani())
        {
            Assert.Null(db.Sinavlar.AsNoTracking().Single(x => x.Id == id).DegerlendirmeMetni);
            Assert.DoesNotContain("TASLAK ÖĞRENCİ", db.YzCagrilari.AsNoTracking().Single(c => c.Id == t.CagriId).GonderilenMetin);
        }

        // 2) Yanlış sayılar: metindeki yanlış soru yüzdesi, yanlış ortalama, var olmayan soru ve yanlış dayanak yakalanır
        s.Sifirla();
        s.Sira.Enqueue(Json(
            $"Sınav ortalaması {Y(a.Ozet.Ortalama!.Value + 15)} olmuştur. S2 sorusunda başarı %{Y(s2 + 30)} olmuştur. S9 sorusunda başarı %50 olmuştur.",
            D("ciktiBasari", oc2 + 20, cikti: 2)));
        var hatali = (await (await elif.PostAsync($"/api/sinavlar/{id}/degerlendirme/taslak", null)).Content.ReadFromJsonAsync<DegerlendirmeTaslakYaniti>())!;
        Assert.False(hatali.Tutarli);
        Assert.Equal(4, hatali.Tutarsizliklar.Count);
        Assert.Contains(hatali.Tutarsizliklar, x => x.Contains("ortalama"));
        Assert.Contains(hatali.Tutarsizliklar, x => x.Contains("S2 sorusunda"));
        Assert.Contains(hatali.Tutarsizliklar, x => x.Contains("S9") && x.Contains("böyle bir soru"));
        Assert.Contains(hatali.Tutarsizliklar, x => x.StartsWith("ÖÇ2 başarısı"));

        // "bu çıktının başarı oranı" genel başarı oranıyla değil, aynı cümlede anılan çıktıyla karşılaştırılır
        const string uzun = "konusu ders boyunca birçok farklı uygulamayla ele alınmış olup bu çıktının sınavdaki";
        Assert.Equal([true, false], new[] { oc2, 97m }.Select(v =>
            DegerlendirmeTaslagi.MetinDenetimi($"ÖÇ2 {uzun} başarı oranı %{Y(v)} olmuştur.", a).Single().Tutarli));

        // 3) Öğretim elemanı taslağı düzenleyip kaydeder: model sınav kaydına geçer; başka sınavın taslak çağrısı kabul edilmez
        Assert.Equal(HttpStatusCode.BadRequest,
            (await elif.PutAsJsonAsync($"/api/sinavlar/{digerId}/degerlendirme", new DegerlendirmeKaydi("Metin.", t.CagriId))).StatusCode);
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/degerlendirme", new DegerlendirmeKaydi(t.Metin + " Düzenlendi.", t.CagriId))).EnsureSuccessStatusCode();
        var kayitli = (await elif.GetFromJsonAsync<DegerlendirmeMetni>($"/api/sinavlar/{id}/degerlendirme"))!;
        Assert.Equal(("gemini-test", true), (kayitli.YzModeli, kayitli.Kayitli!.EndsWith("Düzenlendi.")));
        using (var db = uygulama.Veritabani())
            Assert.Contains(db.IslemKayitlari.AsNoTracking().Where(k => k.Islem == "Sınav değerlendirme metni kaydedildi").Select(k => k.Ayrinti).ToList(),
                x => x != null && x.Contains("yapay zekâ taslağından (gemini-test"));

        // Elle yeniden yazılınca (taslaksız kayıt) model bilgisi temizlenir
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/degerlendirme", new DegerlendirmeKaydi("Tamamen elle yazılmış metin.", null))).EnsureSuccessStatusCode();
        Assert.Null((await elif.GetFromJsonAsync<DegerlendirmeMetni>($"/api/sinavlar/{id}/degerlendirme"))!.YzModeli);

        // Bölüm başkanı taslak üretemez (yalnızca ders ekibi)
        var baskan = await uygulama.GirisYapmisIstemciAsync("ahmet.arslan@selcuk.edu.tr", "ahmet.arslan20101*");
        Assert.Contains((await baskan.PostAsync($"/api/sinavlar/{id}/degerlendirme/taslak", null)).StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
    }

    /// <summary>
    /// Deneme sağlayıcısının yerel taslağı (istatistiklerden üretilen otomatik metin) denetimden geçer: denetim doğru metni tutarsız
    /// saymaz (yanlış alarm yok).
    /// </summary>
    [Fact]
    public async Task DenemeSaglayicisi_OtomatikMetin_TutarliSayilir()
    {
        var (_, id) = await Hazirla("9995103");
        await SaglayiciAsync(YzSaglayiciTuru.Deneme);
        try
        {
            var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
            var t = (await (await elif.PostAsync($"/api/sinavlar/{id}/degerlendirme/taslak", null)).Content.ReadFromJsonAsync<DegerlendirmeTaslakYaniti>())!;
            var otomatik = (await elif.GetFromJsonAsync<DegerlendirmeMetni>($"/api/sinavlar/{id}/degerlendirme"))!.Otomatik;
            Assert.Equal(otomatik, t.Metin);
            Assert.True(t.Tutarli, string.Join("; ", t.Tutarsizliklar));
            Assert.True(t.DenetlenenSayi >= 5, $"denetlenen {t.DenetlenenSayi}");
        }
        finally { await SaglayiciAsync(YzSaglayiciTuru.Gemini); }
    }

    /// <summary>
    /// Gerçek Gemini denemesinden: yanıt geçerli JSON olduğu hâlde metin cümlenin ortasında bitti. Yarım metin gösterilmez; yanıt bir kez
    /// daha istenir, yine yarımsa açık bir hata verilir.
    /// </summary>
    [Fact]
    [Trait("Kabul", "K8")]
    public async Task YarimKalanTaslak_BirKezDahaIstenir_YineYarimsaHataVerilir()
    {
        var (_, id) = await Hazirla("9995104");
        await SaglayiciAsync(YzSaglayiciTuru.Gemini);
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var s = uygulama.Saglayici;
        const string yarim = "Sınavın genel değerlendirmesi yapılmıştır. En düşük başarı ÖÇ3'te (";

        s.Sifirla();
        s.Sira.Enqueue(Json(yarim));
        s.Sira.Enqueue(Json("Sınavın genel değerlendirmesi yapılmıştır."));
        var yanit = await elif.PostAsync($"/api/sinavlar/{id}/degerlendirme/taslak", null);
        Assert.Equal("Sınavın genel değerlendirmesi yapılmıştır.", (await yanit.Content.ReadFromJsonAsync<DegerlendirmeTaslakYaniti>())!.Metin);
        Assert.Equal(2, s.CagriSayisi);

        s.Sifirla();
        s.Sira.Enqueue(Json(yarim));
        s.Sira.Enqueue(Json(yarim));
        yanit = await elif.PostAsync($"/api/sinavlar/{id}/degerlendirme/taslak", null);
        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Contains("yarım", await yanit.Content.ReadAsStringAsync());
        Assert.Equal(2, s.CagriSayisi);
    }

    [Theory]
    [InlineData("S17 %78.3 ve p: 0.71; ortalama 60.5.", "S17 %78,3 ve p: 0,71; ortalama 60,5.")]
    [InlineData("Sınav 09.12.2026 tarihinde yapıldı; %54,1.", "Sınav 09.12.2026 tarihinde yapıldı; %54,1.")]
    public void YapayZekaMetni_TurkceOndalikVirgulluYazilir(string gelen, string beklenen) =>
        Assert.Equal(beklenen, DegerlendirmeTaslagi.TurkceOndalik(gelen));
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;
using M = DocumentFormat.OpenXml.Math;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Sds.Tests;

/// <summary>
/// Yönerge: yapay zekâ soru dosyasından soru numarası, metin, seçenek, cevap ve puanları ayrıştırır; okunamayan kısımlar
/// uydurulmaz, bildirilir; anahtar öğretim elemanı onaylamadan kesinleşmez. Testlerde Deneme sağlayıcısı (kural tabanlı) kullanılır.
/// </summary>
public class SoruDosyasiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string VizeAnahtari = "CACADACABBACCACADEECCBBAE";
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private static ByteArrayContent Icerik(byte[] b)
    {
        var c = new ByteArrayContent(b);
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return c;
    }

    private static MultipartFormDataContent Dosya(byte[] b, string ad) => new() { { Icerik(b), "dosya", ad } };

    [Fact]
    public void KuralTabanliAyristirma_OrnekWordDosyasindanSoruSecenekCevapVePuanCikarir()
    {
        var metin = AnahtarAyristirici.WordMetni(File.ReadAllBytes(Path.Combine(Ornek, "Vize_Sorulari_3301751.docx")));
        var (sorular, uyarilar) = AnahtarAyristirici.Dogrula(AnahtarAyristirici.KuralTabanli(metin));
        Assert.Equal(25, sorular.Count);
        Assert.Equal(VizeAnahtari, string.Concat(sorular.Select(s => s.Cevap)));
        Assert.All(sorular, s => Assert.Equal((5, 4m), (s.Secenekler.Count, s.Puan!.Value)));
        Assert.StartsWith("Yazılım geliştirme yaşam döngüsünde", sorular[0].Metin);
        Assert.Equal("Analiz", sorular[0].Secenekler.Single(x => x.Harf == "C").Metin);
        Assert.Contains(uyarilar, u => u.Contains("kural tabanlı"));
    }

    /// <summary>Word'de görseller "[Görsel n]", denklemler yapısı korunarak "[Denklem: …]" olur; görselli soru kontrol için işaretlenir.</summary>
    [Fact]
    public void WordGorselVeDenklemleri_YerTutucuylaKorunur_GorselliSoruIsaretlenir()
    {
        using var akis = new MemoryStream();
        using (var belge = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Create(akis, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var ana = belge.AddMainDocumentPart();
            M.Run MRun(string t) => new(new M.Text(t));
            ana.Document = new W.Document(new W.Body(
                new W.Paragraph(new W.Run(new W.Text("1. Şekildeki devrenin eşdeğer direnci kaçtır? (4 puan)")), new W.Run(new W.Drawing())),
                new W.Paragraph(new W.Run(new W.Text("A) 2 B) 4 C) 6 D) 8 E) 10"))),
                new W.Paragraph(new W.Run(new W.Text("2. "), new W.Text(" ") { Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve }),
                    new M.OfficeMath(new M.Fraction(new M.Numerator(MRun("1")), new M.Denominator(new M.Superscript(new M.Base(MRun("x")), new M.SuperArgument(MRun("2")))))),
                    new W.Run(new W.Text(" ifadesinin türevi hangisidir? (4 puan)"))),
                new W.Paragraph(new W.Run(new W.Text("A) x B) -2/x^3 C) 2x D) 1 E) 0"))),
                new W.Paragraph(new W.Run(new W.Text("CEVAP ANAHTARI: 1-B 2-B")))));
        }
        var (metin, gorsel, denklem) = AnahtarAyristirici.WordMetniAyrintili(akis.ToArray());
        Assert.Equal((1, 1), (gorsel, denklem));
        Assert.Contains("[Görsel 1]", metin);
        Assert.Contains("[Denklem: 1/(x^2)]", metin);

        var (sorular, _) = AnahtarAyristirici.Dogrula(AnahtarAyristirici.KuralTabanli(metin));
        Assert.True(sorular.Single(x => x.SoruNo == 1).Okunamadi);
        Assert.Contains("görsel", sorular.Single(x => x.SoruNo == 1).Not);
        Assert.False(sorular.Single(x => x.SoruNo == 2).Okunamadi);
        Assert.Contains("[Denklem: 1/(x^2)]", sorular.Single(x => x.SoruNo == 2).Metin);
    }

    [Fact]
    [Trait("Kabul", "K5")]
    public void Dogrulama_GecersizCevabiUydurmazBosaltir_EksikVeTekrarlariBildirir()
    {
        const string json = """
            {"sorular":[
              {"soruNo":1,"metin":"S1","secenekler":[],"cevap":"b","puan":5,"okunamadi":false,"not":""},
              {"soruNo":1,"metin":"tekrar","secenekler":[],"cevap":"C","puan":5,"okunamadi":false,"not":""},
              {"soruNo":2,"metin":"S2","secenekler":[],"cevap":"F","puan":0,"okunamadi":false,"not":""},
              {"soruNo":4,"metin":"S4","secenekler":[],"cevap":"","puan":0,"okunamadi":true,"not":"Görsel okunamadı"}
            ],"uyarilar":["3. sayfa eksik"]}
            """;
        var (sorular, uyarilar) = AnahtarAyristirici.Dogrula(json);
        Assert.Equal([1, 2, 4], sorular.Select(s => s.SoruNo));
        Assert.Equal(("B", 5m), (sorular[0].Cevap, sorular[0].Puan!.Value));
        Assert.Equal("", sorular[1].Cevap); // F geçerli şık değil: uydurulmaz, boş bırakılır
        Assert.Null(sorular[1].Puan);
        Assert.True(sorular[2].Okunamadi);
        Assert.Contains(uyarilar, u => u == "3. sayfa eksik");
        Assert.Contains(uyarilar, u => u.Contains("birden fazla kez"));
        Assert.Contains(uyarilar, u => u.Contains("geçerli bir şık değil"));
        Assert.Contains(uyarilar, u => u.Contains("bulunamadı: 3"));
        Assert.Contains(uyarilar, u => u.Contains("2 sorunun cevabı belgede bulunamadı"));
        Assert.Throws<Sds.Api.YapayZeka.YzHatasi>(() => AnahtarAyristirici.Dogrula("bu json değil"));
    }

    [Fact]
    [Trait("Kabul", "K5")]
    public async Task Ayristirma_OneriUretir_AnahtarOnaylanincaKesinlesir_MetinlerVeIzKaydedilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "Optik_3301751_Vize.txt"))), "optik", "optik.txt");
        form.Add(Icerik(File.ReadAllBytes(Path.Combine(Ornek, "OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"))), "sinifListeleri", "liste.xlsx");
        var id = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;
        var yol = $"/api/sinavlar/{id}/soru-dosyasi";

        // Yalnızca PDF ve Word; uzantısıyla uyuşmayan içerik reddedilir
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsync(yol, Dosya("metin"u8.ToArray(), "sorular.txt"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsync(yol, Dosya("metin"u8.ToArray(), "sorular.pdf"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"{yol}/ayristir", new AyristirmaIstegi(true))).StatusCode);

        var docx = File.ReadAllBytes(Path.Combine(Ornek, "Vize_Sorulari_3301751.docx"));
        var bilgi = (await (await elif.PostAsync(yol, Dosya(docx, "Vize_Sorulari_3301751.docx"))).Content.ReadFromJsonAsync<SoruDosyasiBilgisi>())!;
        Assert.Equal(("Vize_Sorulari_3301751.docx", docx.Length), (bilgi.DosyaAdi, bilgi.Boyut));
        Assert.Null(bilgi.Oneri);

        // Kişisel veri onayı olmadan gönderilmez
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"{yol}/ayristir", new AyristirmaIstegi(false))).StatusCode);
        var oneri = (await (await elif.PostAsJsonAsync($"{yol}/ayristir", new AyristirmaIstegi(true))).Content.ReadFromJsonAsync<AnahtarOnerisi>())!;
        Assert.Equal(25, oneri.Sorular.Count);
        Assert.Equal(VizeAnahtari, string.Concat(oneri.Sorular.Select(s => s.Cevap)));
        Assert.Equal("sds-deneme-1", oneri.Model);
        Assert.True(oneri.CagriId > 0);

        // Öneri hiçbir şeyi kesinleştirmez: anahtar hâlâ kaydedilmemiş; öneri dosyayla saklanır
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal(1, db.Sinavlar.Single(s => s.Id == id).TamamlananAdim);
            Assert.False(db.KitapcikSorulari.Any(k => k.SinavId == id));
            var cagri = db.YzCagrilari.Single(c => c.Id == oneri.CagriId);
            Assert.Equal(("Cevap anahtarı ayrıştırma", id), (cagri.Amac, cagri.SinavId));
        }
        Assert.Equal(oneri.CagriId, (await elif.GetFromJsonAsync<SoruDosyasiBilgisi>(yol))!.Oneri!.CagriId);
        Assert.Equal(docx, await elif.GetByteArrayAsync($"{yol}/indir"));

        // Öğretim elemanı öneriyi aktarır, 17. soruyu B olarak düzeltir ve kaydeder
        var a = oneri.Sorular.Select(s => s.Cevap).ToList();
        a[16] = "B";
        var anahtar = (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        var b = anahtar.OptikSecenekleri.Single(o => o.CevapAnahtariMi && o.Kitapcik == 'B').Cevaplar.Select(c => c.ToString()).ToList();
        var metinler = oneri.Sorular.Select(s => new SoruMetniKaydi(s.SoruNo, s.Metin, s.Secenekler)).ToList();
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [],
            [new KitapcikCevaplari('A', a), new KitapcikCevaplari('B', b)], metinler, oneri.CagriId))).EnsureSuccessStatusCode();

        anahtar = (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!;
        Assert.Equal(25, anahtar.SoruMetinleri!.Count);
        Assert.Equal("Analiz", anahtar.SoruMetinleri[0].Secenekler!.Single(x => x.Harf == "C").Metin);
        Assert.Equal("B", anahtar.Kitapciklar.Single(k => k.Kitapcik == 'A').Cevaplar[16]);
        var iz = uygulama.Veritabani().IslemKayitlari.AsNoTracking().Where(k => k.SinavId == id && k.Islem == "Cevap anahtarı kaydedildi")
            .Select(k => k.Ayrinti).ToList();
        Assert.Contains(iz, x => x != null && x.Contains($"çağrı #{oneri.CagriId}") && x.Contains("1 soruda"));

        // Metinsiz yeniden kayıt metinleri korur; soru sayısı azalırsa fazlası silinir
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(20, 100, 2, true, false, [],
            [new KitapcikCevaplari('A', a.Take(20).ToList()), new KitapcikCevaplari('B', b.Take(20).ToList())]))).EnsureSuccessStatusCode();
        Assert.Equal(20, (await elif.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{id}/cevap-anahtari"))!.SoruMetinleri!.Count);

        // PDF olduğu gibi gönderilir; Deneme sağlayıcısı PDF okuyamaz ve bunu açıkça bildirir (soru uydurmaz)
        var pdf = "%PDF-1.4\n%deneme\n"u8.ToArray();
        (await elif.PostAsync(yol, Dosya(pdf, "sorular.pdf"))).EnsureSuccessStatusCode();
        var pdfOneri = (await (await elif.PostAsJsonAsync($"{yol}/ayristir", new AyristirmaIstegi(true))).Content.ReadFromJsonAsync<AnahtarOnerisi>())!;
        Assert.Empty(pdfOneri.Sorular);
        Assert.Contains(pdfOneri.Uyarilar, u => u.Contains("PDF okuyamaz"));
        Assert.Contains("[Ek] sorular.pdf", uygulama.Veritabani().YzCagrilari.Single(c => c.Id == pdfOneri.CagriId).GonderilenMetin);

        Assert.Equal(HttpStatusCode.NoContent, (await elif.DeleteAsync(yol)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await elif.GetAsync(yol)).StatusCode); // dosya yok
    }
}

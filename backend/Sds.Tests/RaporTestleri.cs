using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Sds.Tests;

/// <summary>
/// Yönerge: raporlar PDF, Excel ve Word olarak indirilebilir; rapor üst bilgisinde yıl, dönem, bölüm, ders, öğretim elemanı, sınav
/// türü ve rapor tarihi bulunur; indirilen raporlardaki değerler ekrandakilerle aynıdır. Toplu raporlarda kimlikler gizlenir.
/// </summary>
public class RaporTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static string Sayi(decimal d) => d.ToString("0.##", Tr);

    /// <summary>Vize ve final tamamlanmış ders (2026-2027 Güz). Vize ortalaması 70,2 (ondalık biçimini de sınamak için).</summary>
    private async Task<(int DersId, int VizeId)> Hazirla(string kod = "9990025", string ogrenciOnEki = "99025")
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var ders = new Ders { Kod = kod, Ad = "Rapor Test Dersi", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 3, BolumId = db.Bolumler.OrderBy(b => b.Id).First().Id };
        ders.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        var oc = new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Rapor çıktısı açıklaması." };
        ders.OgrenmeCiktilari.Add(oc);
        db.Dersler.Add(ders);
        var ogrenciler = Enumerable.Range(1, 5).Select(i => new Ogrenci { OgrenciNo = $"{ogrenciOnEki}000{i}", AdSoyad = $"RAPOR ÖĞRENCİ {i}" }).ToList();
        Sinav Sinav(SinavTuru tur, decimal[] puanlar)
        {
            var s = new Sinav { Ders = ders, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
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
        var vize = Sinav(SinavTuru.Vize, [61, 80, 70, 70, 70]);
        db.Sinavlar.AddRange(vize, Sinav(SinavTuru.Final, [40, 60, 50, 50, 50]));
        await db.SaveChangesAsync();
        return (ders.Id, vize.Id);
    }

    private static string WordMetni(byte[] icerik)
    {
        using var doc = WordprocessingDocument.Open(new MemoryStream(icerik), false);
        // Dosya Word'ün şemasına uygun olmalı; yoksa Word "içerik okunamadı" uyarısı verir
        Assert.Empty(new OpenXmlValidator(FileFormatVersions.Office2019).Validate(doc).Select(h => $"{h.Path?.XPath}: {h.Description}").Take(5));
        var govde = doc.MainDocumentPart!.Document.Body!.Descendants<W.Paragraph>().Select(p => p.InnerText);
        var ust = doc.MainDocumentPart.HeaderParts.SelectMany(h => h.Header.Descendants<W.Paragraph>().Select(p => p.InnerText));
        return string.Join("\n", ust.Concat(govde));
    }

    private static List<string> ExcelMetinleri(byte[] icerik)
    {
        using var wb = new XLWorkbook(new MemoryStream(icerik));
        return wb.Worksheet("Rapor").CellsUsed().Select(c => c.GetString()).ToList();
    }

    /// <summary>
    /// K9 (diğer raporlar): öğrenci performans, ders öğrenme çıktısı, iyileştirme ve dönem karşılaştırma raporlarındaki değerler de
    /// ekrandaki (API) değerlerle aynıdır.
    /// </summary>
    [Fact]
    [Trait("Kabul", "K9")]
    public async Task OgrenciCiktiIyilestirmeVeKarsilastirmaRaporlari_EkrandakiDegerlerle()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var (dersId, vizeId) = await Hazirla("9990026", "99026");

        // Öğrenci performans raporu: öğrencinin puanı, harfi ve çıktı başarısı
        var analiz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{vizeId}/analiz"))!;
        var sonucId = analiz.Ogrenciler.Single(o => o.OgrenciNo == "990260002").SonucId;
        var ogrenci = (await elif.GetFromJsonAsync<OgrenciAnalizi>($"/api/sinavlar/{vizeId}/analiz/ogrenci/{sonucId}"))!;
        var ogrenciRaporu = WordMetni(await elif.GetByteArrayAsync($"/api/sinavlar/{vizeId}/analiz/ogrenci/{sonucId}/rapor?bicim=docx"));
        Assert.Contains("990260002", ogrenciRaporu);
        Assert.Contains($"{Sayi(ogrenci.DuzeltilmisPuan!.Value)} / 100", ogrenciRaporu);
        Assert.Contains(ogrenci.HarfNotu!, ogrenciRaporu);
        Assert.Contains($"%{Sayi(ogrenci.Ciktilar!.Single().Basari!.Value)}", ogrenciRaporu);
        Assert.Contains(Sayi(analiz.Ozet.Ortalama!.Value), ogrenciRaporu);

        // Ders öğrenme çıktısı raporu: dönem başarıları (Word ve Excel)
        var donem = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        var ciktiBasarisi = $"%{Sayi(donem.Ciktilar.Single().DonemBasarisi!.Value)}";
        Assert.Contains(ciktiBasarisi, WordMetni(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/cikti-raporu?bicim=docx")));
        Assert.Contains(ciktiBasarisi, ExcelMetinleri(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/cikti-raporu?bicim=xlsx")));

        // İyileştirme raporu: kaydedilen önlem (MÜDEK) ve kabul edilen yapay zekâ önerisi
        (await elif.PostAsJsonAsync($"/api/dersler/{dersId}/onlemler",
            new OnlemKaydi("OgrenmeCiktisi", 1, "ÖÇ1 rapor testinde düşük kaldı", "Ek uygulama saati planlandı"))).EnsureSuccessStatusCode();
        var oneriler = (await (await elif.PostAsync($"/api/sinavlar/{vizeId}/oneriler/uret", null)).Content.ReadFromJsonAsync<List<OneriBilgisi>>())!;
        (await elif.PutAsJsonAsync($"/api/sinavlar/{vizeId}/oneriler/{oneriler[0].Id}", new OneriKarari("Kabul", null))).EnsureSuccessStatusCode();
        var iyilestirme = WordMetni(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/onlemler/rapor?bicim=docx"));
        Assert.Contains("Ek uygulama saati planlandı", iyilestirme);
        Assert.Contains(oneriler[0].Baslik, iyilestirme);

        // Hocanın isteği: indirilen belgelerde yapay zekâ / model adı geçmez (öneri ekranda yapay zekâ kaynaklı olsa da)
        var sinavRaporu = WordMetni(await elif.GetByteArrayAsync($"/api/sinavlar/{vizeId}/analiz/rapor?bicim=docx"));
        Assert.Contains(oneriler[0].Baslik, sinavRaporu);
        string form;
        using (var wb = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/sinavlar/{vizeId}/resmi-form"))))
            form = string.Join("\n", wb.Worksheets.SelectMany(w => w.CellsUsed().Select(c => c.GetString())));
        Assert.Contains(oneriler[0].Baslik, form);
        foreach (var belge in new[] { iyilestirme, sinavRaporu, form })
        {
            Assert.DoesNotContain("yapay zek", belge, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(oneriler[0].Model!, belge);
        }
        // Resmî düzen: hazırlayan ve onaylayan imza alanı, numaralı bölümler
        Assert.Contains("Hazırlayan", sinavRaporu);
        Assert.Contains("Bölüm Başkanı", sinavRaporu);
        Assert.Contains("1. SINAV BİLGİLERİ", sinavRaporu);

        // Dönem karşılaştırma raporu: seçili dönemin ortalaması ve başarı oranı
        var k = (await elif.GetFromJsonAsync<KarsilastirmaYaniti>($"/api/dersler/{dersId}/karsilastirma"))!;
        var secili = k.Donemler.Single(d => d.Secili);
        var karsilastirma = WordMetni(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/karsilastirma/rapor?bicim=docx"));
        Assert.Contains(Sayi(secili.Ortalama!.Value), karsilastirma);
        Assert.Contains($"%{Sayi(secili.BasariOrani!.Value)}", karsilastirma);
    }

    [Fact]
    [Trait("Kabul", "K9")]
    public async Task Raporlar_UcBicimde_OrtakUstBilgiyle_EkrandakiDegerlerle()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var (dersId, vizeId) = await Hazirla();
        string egitmenAdi, bolumAdi, fakulteAdi;
        using (var db = uygulama.Veritabani())
        {
            egitmenAdi = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").TamAd;
            var bolum = db.Bolumler.Include(b => b.Fakulte).OrderBy(b => b.Id).First();
            (bolumAdi, fakulteAdi) = (bolum.Ad, bolum.Fakulte.Ad);
        }

        // Ekrandaki değerler (analiz uç noktaları)
        var analiz = (await elif.GetFromJsonAsync<SinavAnaliziYaniti>($"/api/sinavlar/{vizeId}/analiz", new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
        var ortalama = Sayi(analiz.Ozet.Ortalama!.Value);
        Assert.Equal("70,2", ortalama);

        // Sınav raporu: PDF, Word, Excel
        var pdf = await elif.GetAsync($"/api/sinavlar/{vizeId}/analiz/rapor");
        Assert.True(pdf.IsSuccessStatusCode, await pdf.Content.ReadAsStringAsync());
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        Assert.Equal("9990025_Vize_Sinav_Raporu.pdf", pdf.Content.Headers.ContentDisposition!.FileNameStar);
        var pdfBayt = await pdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdfBayt, 0, 4));

        var word = WordMetni(await elif.GetByteArrayAsync($"/api/sinavlar/{vizeId}/analiz/rapor?bicim=docx"));
        var excel = ExcelMetinleri(await elif.GetByteArrayAsync($"/api/sinavlar/{vizeId}/analiz/rapor?bicim=xlsx"));
        var excelMetni = string.Join("\n", excel);
        foreach (var metin in new[] { word, excelMetni })
        {
            // Ortak üst bilgi: yıl, dönem, fakülte, bölüm, ders, öğretim elemanı, sınav türü, rapor tarihi
            foreach (var alan in new[] { "Akademik Yıl", "2026-2027", "Dönem", "Güz", fakulteAdi, bolumAdi, "9990025 Rapor Test Dersi (NÖ)", egitmenAdi,
                         "Sınav Türü", "Ara Sınav (Vize)", "Rapor Tarihi", DateTime.Now.ToString("dd.MM.yyyy", Tr), "SINAV RAPORU", "SELÇUK ÜNİVERSİTESİ" })
                Assert.Contains(alan, metin);
            // Ekrandaki değerler (katılım: giren / kayıtlı ve oranı)
            Assert.Contains(ortalama, metin);
            Assert.Contains($"{analiz.Ozet.Giren} / {analiz.Ozet.Toplam} (%{Sayi(Math.Round(analiz.Ozet.Giren * 100m / analiz.Ozet.Toplam, 1))})", metin);
            Assert.Contains($"%{Sayi(analiz.Ciktilar[0].BasariOrani!.Value)}", metin);
            // Toplu rapor: öğrenci numarası açık görünmez
            Assert.DoesNotContain("990250001", metin);
        }
        Assert.Contains("Ortalama", excel);
        Assert.Equal(400, (int)(await elif.GetAsync($"/api/sinavlar/{vizeId}/analiz/rapor?bicim=odt")).StatusCode);

        // Gönderilmeden bölüm başkanı raporu indiremez; gönderilince sınav raporunu indirir, öğrenci performans raporunu indiremez
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz/rapor?bicim=docx")).StatusCode);
        await elif.SinavRaporunuGonderAsync(vizeId);
        Assert.True((await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz/rapor?bicim=docx")).IsSuccessStatusCode);
        var sonucId = analiz.Ogrenciler.First(o => o.OgrenciNo == "990250001").SonucId;
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/sinavlar/{vizeId}/analiz/ogrenci/{sonucId}/rapor")).StatusCode);
        var ogrenci = WordMetni(await elif.GetByteArrayAsync($"/api/sinavlar/{vizeId}/analiz/ogrenci/{sonucId}/rapor?bicim=docx"));
        Assert.Contains("990250001", ogrenci);
        Assert.Contains("ÖĞRENCİ PERFORMANS RAPORU", ogrenci);
        var ogrenciPdf = await elif.GetAsync($"/api/sinavlar/{vizeId}/analiz/ogrenci/{sonucId}/rapor");
        Assert.Equal("application/pdf", ogrenciPdf.Content.Headers.ContentType!.MediaType);

        // Dönem raporu: varsayılan kimlik gizli; kimlikli yalnızca eğitmen, kaydedilir
        var donem = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        var donemWord = WordMetni(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/rapor?bicim=docx"));
        Assert.Contains("DÖNEM DEĞERLENDİRME RAPORU", donemWord);
        Assert.Contains("Dönem geneli", donemWord);
        var vizeIst = donem.Sinavlar.First();
        Assert.Contains($"{vizeIst.Giren} / {vizeIst.Toplam} (%", donemWord); // sınav istatistiklerinde katılım
        Assert.Contains(Sayi(donem.Ozet.AgirlikliOrtalama!.Value), donemWord);
        Assert.Contains("990****01", donemWord);
        Assert.DoesNotContain("990250001", donemWord);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/dersler/{dersId}/donem/rapor?kimlik=acik")).StatusCode);
        var kimlikli = ExcelMetinleri(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/rapor?bicim=xlsx&kimlik=acik"));
        Assert.Contains("990250001", kimlikli);
        Assert.Contains("RAPOR ÖĞRENCİ 1", kimlikli);
        Assert.True((await elif.GetAsync($"/api/dersler/{dersId}/donem/rapor")).IsSuccessStatusCode);

        // Ders öğrenme çıktısı raporu: dönem başarısı ekrandakiyle aynı
        var cikti = ExcelMetinleri(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/cikti-raporu?bicim=xlsx"));
        Assert.Contains("DERS ÖĞRENME ÇIKTISI RAPORU", cikti);
        Assert.Contains("ÖÇ1", cikti);
        Assert.Contains($"%{Sayi(donem.Ciktilar[0].DonemBasarisi!.Value)}", cikti);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"/api/dersler/{dersId}/donem/cikti-raporu")).StatusCode);
        await elif.DersRaporlariniGonderAsync(dersId);
        Assert.True((await baskan.GetAsync($"/api/dersler/{dersId}/donem/cikti-raporu")).IsSuccessStatusCode);

        // İyileştirme raporu: önlemler ve kabul edilmiş öneriler
        Assert.True((await elif.PostAsJsonAsync($"/api/dersler/{dersId}/onlemler",
            new OnlemKaydi("OgrenmeCiktisi", 1, "Rapor testi sorunu", "Rapor testi önlemi"))).IsSuccessStatusCode);
        var iyilestirme = WordMetni(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/onlemler/rapor?bicim=docx"));
        Assert.Contains("İYİLEŞTİRME RAPORU", iyilestirme);
        Assert.Contains("Rapor testi önlemi", iyilestirme);
        Assert.Contains("Kabul edilmiş iyileştirme önerisi yok.", iyilestirme);

        using (var db = uygulama.Veritabani())
            Assert.Contains(db.IslemKayitlari.AsNoTracking().Where(k => k.DersId == dersId).Select(k => k.Islem).ToList(), i => i == "Kimlikli dönem raporu indirildi");
    }

    /// <summary>
    /// Hocanın isteği: ekrandaki her bölüm tek başına PDF veya Word olarak indirilebilir. Ekrandaki "İndir" düğmelerinin kullandığı
    /// bölüm anahtarları burada yazılıdır; rapordaki bir başlık değişirse bu test düşer.
    /// </summary>
    [Fact]
    public async Task RaporBolumleri_TekTekIndirilir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var (dersId, vizeId) = await Hazirla("9990076", "99076");
        using (var db = uygulama.Veritabani())
        {
            // Şık dağılımı için ayrı bir test sınavı: 1. soruda B doğru, iki öğrenci C'ye yönelmiş
            var ogrenciler = db.Ogrenciler.Where(o => o.OgrenciNo.StartsWith("99076")).OrderBy(o => o.OgrenciNo).ToList();
            var test = new Sinav { DersId = dersId, Tur = SinavTuru.Butunleme, Format = SinavFormati.CoktanSecmeli, SoruSayisi = 1, MaksimumPuan = 100, KitapcikSayisi = 1, Durum = SinavDurumu.Tamamlandi, TamamlananAdim = 5 };
            test.Sorular.Add(new SinavSorusu { SoruNo = 1, Puan = 100 });
            test.KitapcikSorulari.Add(new KitapcikSorusu { Kitapcik = 'A', SoruNo = 1, AnaSoruNo = 1, DogruCevap = "B" });
            for (var i = 0; i < 5; i++)
                test.Sonuclar.Add(new SinavSonucu
                {
                    OgrenciId = ogrenciler[i].Id, Eslesme = EslesmeDurumu.Otomatik, Kitapcik = 'A', HamPuan = i < 2 ? 100 : 0,
                    SoruCevaplari = [new SoruCevabi { SoruNo = 1, VerilenCevap = i < 2 ? 'B' : i < 4 ? 'C' : null, DogruMu = i < 2 ? true : i < 4 ? false : null, Puan = i < 2 ? 100 : 0 }],
                });
            db.Sinavlar.Add(test);
            await db.SaveChangesAsync();
            var siklar = WordMetni(await elif.GetByteArrayAsync($"/api/sinavlar/{test.Id}/analiz/rapor?bicim=docx&kisim=sik-dagilimi"));
            foreach (var m in new[] { "ŞIK DAĞILIMI", "S1", "%40 *", "C (%40)", "%20" }) Assert.Contains(m, siklar);
            Assert.DoesNotContain("ÖÇ1", siklar);
        }

        async Task Dogrula(string yol, (string Anahtar, string Baslik)[] kisimlar)
        {
            foreach (var (anahtar, baslik) in kisimlar)
            {
                var pdf = await elif.GetAsync($"{yol}?kisim={anahtar}");
                Assert.True(pdf.IsSuccessStatusCode, $"{yol} {anahtar}: {await pdf.Content.ReadAsStringAsync()}");
                var word = WordMetni(await elif.GetByteArrayAsync($"{yol}?kisim={anahtar}&bicim=docx"));
                Assert.Contains(baslik.ToUpper(Tr), word);
                Assert.Contains("Akademik Yıl", word);
                // Yalnızca istenen bölüm: diğer bölümlerin numaralı başlığı yok
                Assert.DoesNotContain("2. ", word.Split('\n').Where(s => s.StartsWith("2. ") && s == s.ToUpper(Tr)));
            }
            Assert.Equal(HttpStatusCode.BadRequest, (await elif.GetAsync($"{yol}?kisim=olmayan-bolum")).StatusCode);
        }
        await Dogrula($"/api/sinavlar/{vizeId}/analiz/rapor", [
            ("sinav-bilgileri", "Sınav Bilgileri"), ("puan-ve-harf-dagilimi", "Puan ve Harf Dağılımı"), ("soru-analizi", "Soru Analizi"), ("klasik-sorularin-puan-dilimleri", "Klasik Soruların Puan Dilimleri"),
            ("madde-analizi", "Madde Analizi"), ("ogrenme-ciktilari", "Öğrenme Çıktıları"), ("sinavin-degerlendirmesi", "Sınavın Değerlendirmesi"), ("iyilestirme-onerileri", "İyileştirme Önerileri")]);
        await Dogrula($"/api/dersler/{dersId}/donem/rapor", [
            ("donem-ozeti", "Dönem Özeti"), ("sinav-istatistikleri", "Sınav İstatistikleri"), ("harf-ve-puan-dagilimi", "Harf ve Puan Dağılımı"),
            ("ogrenme-ciktilari", "Öğrenme Çıktıları"), ("ogrenci-sonuclari", "Öğrenci Sonuçları")]);
        // Kimlik gizleme tek bölümde de geçerlidir
        var liste = WordMetni(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/rapor?kisim=ogrenci-sonuclari&bicim=docx"));
        Assert.Contains("990****01", liste);
        Assert.DoesNotContain("990760001", liste);

        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        foreach (var kisim in new[] { "degerlendirmelerin-tamamlanma-takibi", "ders-sonuclari", "program-ciktilari" })
            Assert.True((await baskan.GetAsync($"/api/birim/rapor/indir?kisim={kisim}")).IsSuccessStatusCode, kisim);
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        Assert.True((await dekanlik.GetAsync("/api/birim/rapor/indir?kisim=bolumlere-gore")).IsSuccessStatusCode);
    }

    /// <summary>Önceden yalnızca Excel olan veya hiç indirilemeyen belgeler üç biçimde de iner; kimlik kuralları korunur.</summary>
    [Fact]
    public async Task EkBelgeler_UcBicimdeIner_KimlikKurallariKorunur()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var admin = await uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
        var (dersId, vizeId) = await Hazirla("9990077", "99077");

        async Task<string> UcBicim(HttpClient istemci, string yol)
        {
            var ek = yol.Contains('?') ? '&' : '?';
            var pdf = await istemci.GetAsync($"{yol}{ek}bicim=pdf");
            Assert.True(pdf.IsSuccessStatusCode, $"{yol}: {await pdf.Content.ReadAsStringAsync()}");
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(await pdf.Content.ReadAsByteArrayAsync(), 0, 4));
            using (var wb = new XLWorkbook(new MemoryStream(await istemci.GetByteArrayAsync($"{yol}{ek}bicim=xlsx")))) Assert.NotEmpty(wb.Worksheets);
            Assert.Equal(HttpStatusCode.BadRequest, (await istemci.GetAsync($"{yol}{ek}bicim=odt")).StatusCode);
            return WordMetni(await istemci.GetByteArrayAsync($"{yol}{ek}bicim=docx"));
        }

        // Resmî form: varsayılan biçim Excel kalır; PDF ve Word'de kimlik gizli, kimlikli istenirse açık
        Assert.EndsWith(".xlsx", (await elif.GetAsync($"/api/sinavlar/{vizeId}/resmi-form")).Content.Headers.ContentDisposition!.FileNameStar);
        var form = await UcBicim(elif, $"/api/sinavlar/{vizeId}/resmi-form");
        foreach (var m in new[] { "SINAV BAŞARISI ANALİZ VE DEĞERLENDİRME FORMU", "TF-BM-SBA-01", "990****01", "70,2", "DERSTE EN YÜKSEK PUAN ALAN" }) Assert.Contains(m, form);
        Assert.DoesNotContain("990770001", form);
        Assert.Contains("990770001", WordMetni(await elif.GetByteArrayAsync($"/api/sinavlar/{vizeId}/resmi-form?kimlik=acik&bicim=docx")));

        // Not listesi: yalnızca ders ekibi; indirme işlem kaydına yazılır
        var notlar = await UcBicim(elif, $"/api/sinavlar/{vizeId}/notlar/rapor");
        foreach (var m in new[] { "990770001", "RAPOR ÖĞRENCİ 1", "70,2" }) Assert.Contains(m, notlar);
        Assert.False((await baskan.GetAsync($"/api/sinavlar/{vizeId}/notlar/rapor")).IsSuccessStatusCode);

        // Değerlendirme planı ve bileşen notları: bölüm başkanı kimlikleri görmez (ekranda ve belgede)
        var planYolu = $"/api/dersler/{dersId}/degerlendirme-plani";
        Assert.Contains("%40", await UcBicim(elif, $"{planYolu}/rapor"));
        var planYaniti = await elif.PutAsJsonAsync(planYolu, new PlanKaydi(40, [
            new(null, BilesenTuru.Vize, "Vize", 80, DegerlendirmeGrubu.AraSinav), new(null, BilesenTuru.Odev, "Ödev 1", 20, DegerlendirmeGrubu.AraSinav),
            new(null, BilesenTuru.Final, "Final", 100, DegerlendirmeGrubu.DonemSonu)]));
        Assert.True(planYaniti.IsSuccessStatusCode, await planYaniti.Content.ReadAsStringAsync());
        var odev = (await planYaniti.Content.ReadFromJsonAsync<DegerlendirmePlani>())!.Bilesenler.Single(b => b.Ad == "Ödev 1");
        (await elif.PutAsJsonAsync($"{planYolu}/{odev.Id}/notlar", new BilesenNotKaydi([new("990770001", "", 85)]))).EnsureSuccessStatusCode();
        var odevNotlari = await UcBicim(elif, $"{planYolu}/{odev.Id}/notlar/rapor");
        Assert.Contains("990770001", odevNotlari);
        Assert.Contains("85", odevNotlari);
        // Dönem raporu gönderilmeden bölüm başkanı notları göremez; gönderilince kimlikler gizli görünür
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"{planYolu}/{odev.Id}/notlar")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskan.GetAsync($"{planYolu}/{odev.Id}/notlar/rapor")).StatusCode);
        async Task DonemDurumu(RaporDurumu durum)
        {
            using var vt = uygulama.Veritabani();
            vt.Dersler.Single(d => d.Id == dersId).DonemRaporDurumu = durum;
            await vt.SaveChangesAsync();
        }
        await DonemDurumu(RaporDurumu.Gonderildi);
        var baskanBelgesi = await UcBicim(baskan, $"{planYolu}/{odev.Id}/notlar/rapor");
        var baskanEkrani = await baskan.GetStringAsync($"{planYolu}/{odev.Id}/notlar");
        foreach (var metin in new[] { baskanBelgesi, baskanEkrani })
        {
            Assert.Contains("990****01", metin);
            Assert.DoesNotContain("990770001", metin);
            Assert.DoesNotContain("RAPOR ÖĞRENCİ 1", metin);
        }
        await DonemDurumu(RaporDurumu.Taslak);

        // Diğer belgeler
        Assert.Contains("Rapor çıktısı açıklaması.", await UcBicim(elif, $"/api/dersler/{dersId}/bologna/rapor"));
        Assert.Contains("SORU BANKASI RAPORU", await UcBicim(elif, $"/api/soru-bankasi/dersler/{dersId}/rapor"));
        (await elif.PostAsJsonAsync($"/api/dersler/{dersId}/onlemler", new OnlemKaydi("OgrenmeCiktisi", 1, "Ek belge sorunu", "Ek belge önlemi"))).EnsureSuccessStatusCode();
        Assert.Contains("Ek belge önlemi", await UcBicim(elif, $"/api/dersler/{dersId}/onlemler/rapor"));
        // Excel: ilk sayfa MÜDEK kayıt formu, ikinci sayfa kabul edilmiş öneriler; birleştirilmiş hücreler geçerli olmalı
        using (var wb = new ClosedXML.Excel.XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/onlemler/rapor?bicim=xlsx"))))
        {
            Assert.Equal(["Sürekli İyileştirme", "Kabul Edilmiş Öneriler"], wb.Worksheets.Select(w => w.Name).ToArray());
            Assert.All(wb.Worksheets.SelectMany(w => w.MergedRanges), r => Assert.True(r.RangeAddress.FirstAddress.ColumnNumber <= r.RangeAddress.LastAddress.ColumnNumber));
        }
        // Eski MÜDEK Kaydı adresi aynı belgeyi verir
        Assert.Contains("Ek belge önlemi", await UcBicim(elif, $"/api/dersler/{dersId}/onlemler/mudek-kaydi"));
        // Bilgi işlem yalnızca hesap ve sistem kayıtlarını görür; belgede de not işlemleri yer almaz
        var adminKayitlari = await UcBicim(admin, "/api/yonetim/islem-kayitlari/rapor");
        Assert.Contains("İŞLEM KAYITLARI", adminKayitlari);
        Assert.DoesNotContain("Not listesi indirildi", adminKayitlari);
        Assert.Contains("Not listesi indirildi", await UcBicim(elif, "/api/islem-gecmisi/rapor"));

        // Birim panosu belgesi: gönderilmemiş sınavın sonucu yazılmaz
        var pano = await UcBicim(baskan, "/api/birim/pano/rapor?akademikYil=2026-2027");
        Assert.Contains("9990077", pano);
        Assert.DoesNotContain("Ort. 70,2\nBaşarı", pano);
        Assert.Equal(HttpStatusCode.NotFound, (await baskan.GetAsync("/api/birim/pano/rapor?bolumId=99999")).StatusCode);
        Assert.False((await elif.GetAsync("/api/birim/pano/rapor")).IsSuccessStatusCode);
    }

    /// <summary>Çok satırlı, uzun hücreli tablolar ve metinler PDF üretimini durdurmaz; gerekirse sayfalara bölünür.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pdf_UzunVeCokSatirliHucrelerleUretilir(bool yatay)
    {
        var siklar = "Soru metni\n" + string.Join("\n", Enumerable.Range(1, 6).Select(i => $"{i}) seçenek metni"));
        var dar = new string('x', 80) + " " + string.Join(' ', Enumerable.Repeat("açıklama", 95));
        var ust = new RaporUstBilgisi("2026-2027", "Güz", "Teknoloji Fakültesi", "Bilgisayar Mühendisliği", "Ders", "Öğretim Elemanı", "", DateTime.Now);
        foreach (var adet in new[] { 1, 6, 10, 40 })
        {
            var rapor = new RaporBelgesi("Deneme", ust, [
                new("Çok satırlı", [new RaporTablosu(["NO", "SORU", "A", "B", "C", "D"], Enumerable.Range(1, adet).Select(i => new[] { $"{i}", siklar, "", "", "", "" }).ToList(), [0.5f, 7, 1, 1, 1, 1])]),
                new("Dar sütun", [new RaporTablosu(["A", "B", "C", "D", "E", "F", "G", "H"], [.. Enumerable.Repeat(new[] { dar, "", "", "", "", "", "", dar }, 3)])]),
                new("Uzun metin", [new RaporParagrafi(string.Join("\n", Enumerable.Repeat("satır", adet * 3)))]),
            ], "Deneme", Yatay: yatay, AltNot: "Not", Imzalar: [new("Hazırlayan", "Ad Soyad", "Görev")]);
            Assert.True(RaporCizici.Pdf(rapor).Length > 1000);
        }
    }
}

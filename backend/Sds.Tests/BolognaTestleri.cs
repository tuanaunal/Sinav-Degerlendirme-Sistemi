using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;

namespace Sds.Tests;

/// <summary>Bologna ders bilgileri: program çıktıları, öğrenme çıktısı–program çıktısı katkı matrisi ve Excel şablonu.</summary>
public class BolognaTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private Task<HttpClient> Admin() => uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
    private Task<HttpClient> Elif() => uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
    private Task<HttpClient> Baskan() => uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");

    private int DersId(string kod) => uygulama.Veritabani().Dersler.Single(d => d.Kod == kod && d.AkademikYil == "2026-2027").Id;
    private int BolumId => uygulama.Veritabani().Bolumler.Single(b => b.Ad == BaslangicVerisi.VarsayilanBolum).Id;
    private string Yol(string kod) => $"/api/dersler/{DersId(kod)}/bologna";

    private static async Task<string> Mesaj(HttpResponseMessage y) =>
        (await y.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["mesaj"];

    [Fact]
    public async Task GonderilmisRaporluDersin_BolognaBilgileriKilitlenir()
    {
        var elif = await Elif();
        var dersId = DersId("3301104");
        using (var db = uygulama.Veritabani())
        {
            var d = db.Dersler.Single(x => x.Id == dersId);
            Assert.Equal(Sds.Api.Domain.RaporDurumu.Taslak, d.DonemRaporDurumu);
            d.DonemRaporDurumu = Sds.Api.Domain.RaporDurumu.Onaylandi;
            await db.SaveChangesAsync();
        }
        try
        {
            // Öğretim elemanı: bilgiler salt okunur, kayıt 409 ve gerekçe
            var b = (await elif.GetFromJsonAsync<BolognaBilgisi>(Yol("3301104")))!;
            Assert.False(b.Duzenleyebilir);
            Assert.Contains("dönem raporu (onaylandı)", b.Kilit);
            var kayit = new BolognaKaydi(b.Akts, b.TeorikSaat, b.UygulamaSaat, b.Secmeli,
                b.OgrenmeCiktilari.Select(c => c with { }).ToList(), b.Yariyil, b.Kredi);
            var red = await elif.PutAsJsonAsync(Yol("3301104"), kayit);
            Assert.Equal(HttpStatusCode.Conflict, red.StatusCode);
            Assert.Contains("revizyon", await Mesaj(red));

            // Bölüm başkanının toplu aktarımı: değişen ders "Kilitli" görünür ve uygulanmaz
            using var db = uygulama.Veritabani();
            var ders = db.Dersler.Single(x => x.Id == dersId);
            var bolum = db.Bolumler.Single(x => x.Id == ders.BolumId);
            var v = await Sds.Api.Degerlendirme.BolognaKarsilastirici.DersVerisiAsync(db, dersId);
            var yeni = v with { Akts = (v.Akts ?? 5) + 1, Yariyil = v.Yariyil ?? (ders.Donem == Sds.Api.Domain.Donem.Guz ? ders.Sinif * 2 - 1 : ders.Sinif * 2) };
            var o = await Sds.Api.Degerlendirme.BolognaAktarimServisi.OnizleAsync(db, bolum, ders.AkademikYil, ders.Donem, ders.OgretimTuru, [yeni], [], []);
            var satir = o.Dersler.Single();
            Assert.Equal("Kilitli", satir.Durum);
            Assert.NotEmpty(satir.Degisiklikler);
            var s = await Sds.Api.Degerlendirme.BolognaAktarimServisi.UygulaAsync(db, bolum, ders.AkademikYil, ders.Donem, ders.OgretimTuru, [yeni], [], [],
                new HashSet<string> { ders.Kod });
            Assert.Equal((0, 1), (s.Guncellenen, s.Atlanan));
            Assert.Equal(v.Akts, uygulama.Veritabani().Dersler.Single(x => x.Id == dersId).Akts);
        }
        finally
        {
            using var db = uygulama.Veritabani();
            db.Dersler.Single(x => x.Id == dersId).DonemRaporDurumu = Sds.Api.Domain.RaporDurumu.Taslak;
            await db.SaveChangesAsync();
        }
        Assert.True((await elif.GetFromJsonAsync<BolognaBilgisi>(Yol("3301104")))!.Duzenleyebilir);
    }

    [Fact]
    public async Task BolumunProgramCiktilariBaslangictaTanimli()
    {
        var b = await (await Elif()).GetFromJsonAsync<BolognaBilgisi>(Yol("3301104"));
        Assert.Equal(11, b!.ProgramCiktilari.Count);
        Assert.Equal(Enumerable.Range(1, 11), b.ProgramCiktilari.Select(p => p.SiraNo));
        Assert.True(b.Duzenleyebilir);
    }

    [Fact]
    [Trait("Kabul", "K3")]
    public async Task KatkiMatrisi_KaydedilirGuncellenirVeDogrulanir()
    {
        var elif = await Elif();
        var yol = Yol("3301104");

        var ilk = new BolognaKaydi(6, 3, 0, false,
        [
            new(null, "Kümeler, bağıntılar ve fonksiyonlar üzerinde işlem yapar.", new() { [1] = 5, [2] = 3 }),
            new(null, "Matematiksel ispat yöntemlerini uygular.", new() { [1] = 4, [7] = 2 }),
        ]);
        var yanit = await elif.PutAsJsonAsync(yol, ilk);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var b = (await yanit.Content.ReadFromJsonAsync<BolognaBilgisi>())!;
        Assert.Equal((6m, 3, 0), (b.Akts!.Value, b.TeorikSaat!.Value, b.UygulamaSaat!.Value));
        Assert.Equal(new Dictionary<int, int> { [1] = 5, [2] = 3 }, b.OgrenmeCiktilari[0].Katkilar);

        // Güncelleme: ilk çıktının PÇ2 katkısı kaldırılır, PÇ1 düşürülür; ikinci çıktı silinir; yeni çıktı eklenir
        var ikinci = new BolognaKaydi(6, 3, 0, true,
        [
            new(b.OgrenmeCiktilari[0].Id, b.OgrenmeCiktilari[0].Aciklama, new() { [1] = 2, [2] = 0 }),
            new(null, "Graf ve ağaç yapılarını problemlerin modellenmesinde kullanır.", new() { [2] = 4, [4] = 3 }),
        ]);
        b = (await (await elif.PutAsJsonAsync(yol, ikinci)).Content.ReadFromJsonAsync<BolognaBilgisi>())!;
        Assert.True(b.Secmeli);
        Assert.Equal(2, b.OgrenmeCiktilari.Count);
        Assert.Equal(new Dictionary<int, int> { [1] = 2 }, b.OgrenmeCiktilari[0].Katkilar);
        Assert.Equal(new Dictionary<int, int> { [2] = 4, [4] = 3 }, b.OgrenmeCiktilari[1].Katkilar);
        Assert.Equal(1, b.OgrenmeCiktilari.Count(c => c.Aciklama.StartsWith("Graf")));

        // Doğrulama
        var gecersizPc = await elif.PutAsJsonAsync(yol, ikinci with { OgrenmeCiktilari = [new(null, "Geçersiz program çıktısı", new() { [99] = 3 })] });
        Assert.Contains("PÇ99", await Mesaj(gecersizPc));
        var gecersizDuzey = await elif.PutAsJsonAsync(yol, ikinci with { OgrenmeCiktilari = [new(null, "Geçersiz düzey deneme", new() { [1] = 7 })] });
        Assert.Equal(HttpStatusCode.BadRequest, gecersizDuzey.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(yol, ikinci with { Akts = 70 })).StatusCode);

        // Dersin eğitmeni olmayan düzenleyemez; bölüm başkanı salt okunur görür
        Assert.Equal(HttpStatusCode.NotFound, (await (await Mehmet()).PutAsJsonAsync(yol, ikinci)).StatusCode);
        var baskanGorunumu = await (await Baskan()).GetFromJsonAsync<BolognaBilgisi>(yol);
        Assert.False(baskanGorunumu!.Duzenleyebilir);
        Assert.Equal(2, baskanGorunumu.OgrenmeCiktilari.Count);
    }

    [Fact]
    public async Task ExcelSablonu_IndirilirDoldurulurVeOnizlenir()
    {
        var mehmet = await Mehmet();
        var yol = Yol("3302205");
        await mehmet.PutAsJsonAsync(yol, new BolognaKaydi(5, 3, 2, false, [new(null, "Temel veri yapılarını açıklar.", new() { [1] = 3 })]));

        var sablon = await mehmet.GetAsync($"{yol}/excel");
        Assert.Equal(HttpStatusCode.OK, sablon.StatusCode);
        using var kitap = new XLWorkbook(new MemoryStream(await sablon.Content.ReadAsByteArrayAsync()));
        var sayfa = kitap.Worksheet("Öğrenme Çıktıları");
        Assert.Equal("PÇ1", sayfa.Cell(1, 3).GetString());
        Assert.Equal(3, sayfa.Cell(2, 3).GetValue<int>());

        // Dosyada: mevcut çıktıya PÇ2 katkısı, yeni çıktı, geçersiz değer
        sayfa.Cell(2, 4).Value = 5;
        sayfa.Cell(3, 2).Value = "Algoritmaların karmaşıklığını analiz eder.";
        sayfa.Cell(3, 3).Value = 4;
        sayfa.Cell(3, 4).Value = "çok";
        kitap.Worksheet("Ders Bilgileri").RowsUsed().Single(r => r.Cell(1).GetString() == "AKTS").Cell(2).Value = 6;
        using var akis = new MemoryStream();
        kitap.SaveAs(akis);

        var form = new MultipartFormDataContent();
        var dosya = new ByteArrayContent(akis.ToArray());
        dosya.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(dosya, "dosya", "bologna.xlsx");
        var yanit = await mehmet.PostAsync($"{yol}/excel", form);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var o = (await yanit.Content.ReadFromJsonAsync<BolognaExcelOnizleme>())!;
        Assert.Equal(6m, o.Kayit.Akts);
        Assert.Equal(2, o.Kayit.OgrenmeCiktilari.Count);
        Assert.NotNull(o.Kayit.OgrenmeCiktilari[0].Id); // açıklamadan mevcut çıktıyla eşleşti
        Assert.Equal(new Dictionary<int, int> { [1] = 3, [2] = 5 }, o.Kayit.OgrenmeCiktilari[0].Katkilar);
        Assert.Null(o.Kayit.OgrenmeCiktilari[1].Id);
        Assert.Equal(new Dictionary<int, int> { [1] = 4 }, o.Kayit.OgrenmeCiktilari[1].Katkilar);
        Assert.Contains(o.Uyarilar, u => u.Contains("PÇ2") && u.Contains("çok"));

        // Önizleme kaydetmez; öğretim elemanı onaylayınca kaydedilir
        Assert.Single((await mehmet.GetFromJsonAsync<BolognaBilgisi>(yol))!.OgrenmeCiktilari);
        Assert.Equal(HttpStatusCode.OK, (await mehmet.PutAsJsonAsync(yol, o.Kayit)).StatusCode);
        Assert.Equal(2, (await mehmet.GetFromJsonAsync<BolognaBilgisi>(yol))!.OgrenmeCiktilari.Count);
    }

    [Fact]
    [Trait("Kabul", "K3")]
    public async Task ProgramCiktilari_YalnizcaBolumBaskaniDuzenler_SilinenCiktininKatkilariGider()
    {
        var yol = $"/api/tanimlar/bolumler/{BolumId}/program-ciktilari";
        var mevcut = (await (await Admin()).GetFromJsonAsync<List<ProgramCiktisiBilgisi>>(yol))!;
        var kayit = mevcut.Select(p => new ProgramCiktisiKaydi(p.Id, p.Aciklama)).ToList();

        // Öğretim elemanı ve bilgi işlem düzenleyemez (bilgi işlem okur)
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Admin()).PutAsJsonAsync(yol, kayit)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Mehmet()).PutAsJsonAsync(yol, kayit)).StatusCode);

        // Bölüm başkanı yeni çıktı ekler ve sıralama korunur
        var baskan = await Baskan();
        var eklenmis = (await (await baskan.PutAsJsonAsync(yol, kayit.Append(new(null, "Deneme program çıktısı açıklaması")).ToList()))
            .Content.ReadFromJsonAsync<List<ProgramCiktisiBilgisi>>())!;
        Assert.Equal(mevcut.Count + 1, eklenmis.Count);
        var yeni = eklenmis.Last();
        Assert.Equal(mevcut.Count + 1, yeni.SiraNo);

        // Yeni çıktıya bir ders katkı verir, ardından bölüm başkanı çıktıyı siler: katkı da silinir
        var elif = await Elif();
        var dersYolu = Yol("3301751");
        await elif.PutAsJsonAsync(dersYolu, new BolognaKaydi(5, 2, 2, false, [new(null, "Deneme öğrenme çıktısı metni", new() { [yeni.SiraNo] = 4 })]));
        Assert.Equal(HttpStatusCode.OK, (await baskan.PutAsJsonAsync(yol, kayit)).StatusCode);
        Assert.Empty(uygulama.Veritabani().CiktiKatkilari.Where(k => k.ProgramCiktisiId == yeni.Id));
        Assert.Empty((await elif.GetFromJsonAsync<BolognaBilgisi>(dersYolu))!.OgrenmeCiktilari.Single().Katkilar);

        // Sıra değiştirme: ilk iki çıktının yeri değişir
        var ters = new List<ProgramCiktisiKaydi> { kayit[1], kayit[0] }.Concat(kayit.Skip(2)).ToList();
        var sirali = (await baskan.PutAsJsonAsync(yol, ters)).Content.ReadFromJsonAsync<List<ProgramCiktisiBilgisi>>();
        Assert.Equal(mevcut[1].Id, (await sirali)![0].Id);
        await baskan.PutAsJsonAsync(yol, kayit);
    }

    [Fact]
    public async Task ProgramCiktisiBasarisi_KatkiylaAgirlikliOrtalama_OlculmeyenHesabaKatilmaz()
    {
        // Ders: ÖÇ1 → PÇ3 (katkı 5), ÖÇ2 → PÇ3 (katkı 1) ve PÇ5 (katkı 3), ÖÇ3 → PÇ5 (katkı 2)
        var elif = await Elif();
        var yol = Yol("3301751");
        await elif.PutAsJsonAsync(yol, new BolognaKaydi(5, 2, 2, false,
        [
            new(null, "Birinci deneme öğrenme çıktısı", new() { [3] = 5 }),
            new(null, "İkinci deneme öğrenme çıktısı", new() { [3] = 1, [5] = 3 }),
            new(null, "Üçüncü deneme öğrenme çıktısı", new() { [5] = 2 }),
        ]));

        // ÖÇ1 %80, ÖÇ2 %20, ÖÇ3 ölçülmedi
        var pc = await Sds.Api.Degerlendirme.ProgramCiktisiHesabi.HesaplaAsync(uygulama.Veritabani(), DersId("3301751"),
            new Dictionary<int, decimal?> { [1] = 80, [2] = 20, [3] = null });
        Assert.Equal([3, 5], pc.Select(p => p.SiraNo));
        Assert.Equal(70m, pc[0].BasariOrani);       // (5·80 + 1·20) / 6
        Assert.False(pc[0].HedefAltinda);
        Assert.Equal(20m, pc[1].BasariOrani);       // ÖÇ3 ölçülmediği için yalnızca ÖÇ2
        Assert.True(pc[1].HedefAltinda);
        Assert.Null(pc[1].Katkilar.Single(k => k.OgrenmeCiktisiNo == 3).Basari);

        var metin = Sds.Api.Degerlendirme.ProgramCiktisiHesabi.Ozet(pc)!;
        Assert.Contains("en yüksek başarı PÇ3 (%70)", metin);
        Assert.Contains("PÇ5 %50 hedefinin altında", metin);
    }
}

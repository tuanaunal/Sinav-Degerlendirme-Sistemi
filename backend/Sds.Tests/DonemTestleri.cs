using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Sds.Api.Controllers;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Dönem notu kuralları: %40/%60 ağırlık, bütünleme finalin yerine geçer, final alt sınırı, girmeyenler ve yuvarlama.</summary>
public class DonemTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    // Öğrenci: vize, final, bütünleme (null: girmedi; listede olmayan sınav için ayrı bayrak)
    private static readonly (string No, decimal? Vize, decimal? Final, bool ButListesinde, decimal? But)[] Ogrenciler =
    [
        ("990000001", 80, 90, false, null),   // 86 → BA
        ("990000002", 100, 25, true, null),   // finalden 30 altı, büte girmedi → FF (ağırlıklı 55)
        ("990000003", 50, 40, true, 70),      // büt finalin yerine: 20 + 42 = 62 → CC
        ("990000004", 60, null, true, null),  // final ve büte girmedi → FF
        ("990000005", null, 90, false, null), // vizeye girmedi: 0 + 54 → DD
        ("990000006", 49, 50, false, null),   // 19,6 + 30 = 49,6 → 50'ye yuvarlanır → DD
        ("990000007", 70, 20, true, 35),      // büt düşük de olsa etkin sınav: 28 + 21 = 49 → FF
    ];

    private async Task<(HttpClient Elif, int DersId)> DersHazirla(string kod, bool butunlemeli = true, bool finalTamam = true)
    {
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var ders = new Ders { Kod = kod, Ad = "Dönem Test Dersi", AkademikYil = "2026-2027", Donem = Donem.Guz, Sinif = 4, BolumId = db.Bolumler.First().Id };
        ders.Egitmenler.Add(new DersEgitmen { KullaniciId = elifId });
        ders.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Test çıktısı" });
        db.Dersler.Add(ders);
        var ogrenciler = Ogrenciler.Select(o => db.Ogrenciler.FirstOrDefault(x => x.OgrenciNo == o.No) ?? new Ogrenci { OgrenciNo = o.No, AdSoyad = $"ÖĞRENCİ {o.No[^1]}" }).ToList();

        Sinav Sinav(SinavTuru tur, Func<(string No, decimal? Vize, decimal? Final, bool ButListesinde, decimal? But), (bool Listede, decimal? Puan)> puan, bool tamam = true)
        {
            var s = new Sinav { Ders = ders, Tur = tur, Format = SinavFormati.AcikUclu, SoruSayisi = 1, Durum = tamam ? SinavDurumu.Tamamlandi : SinavDurumu.Taslak, TamamlananAdim = tamam ? 5 : 3 };
            for (var i = 0; i < Ogrenciler.Length; i++)
            {
                var (listede, p) = puan(Ogrenciler[i]);
                if (!listede) continue;
                s.Sonuclar.Add(new SinavSonucu { Ogrenci = ogrenciler[i], Eslesme = p is null ? EslesmeDurumu.SinavaGirmedi : EslesmeDurumu.NotDosyasindan, HamPuan = p ?? 0 });
            }
            return s;
        }
        db.Sinavlar.Add(Sinav(SinavTuru.Vize, o => (true, o.Vize)));
        db.Sinavlar.Add(Sinav(SinavTuru.Final, o => (true, o.Final), finalTamam));
        if (butunlemeli) db.Sinavlar.Add(Sinav(SinavTuru.Butunleme, o => (o.ButListesinde, o.But)));
        await db.SaveChangesAsync();
        return (await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*"), ders.Id);
    }

    [Fact]
    public async Task DonemNotu_YonetmelikKurallarinaGoreHesaplanir()
    {
        var (elif, dersId) = await DersHazirla("9990001");
        var a = await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem");
        var s = a!.Ogrenciler.ToDictionary(x => x.OgrenciNo);

        Assert.Equal((86m, "BA", "Final"), (s["990000001"].Agirlikli, s["990000001"].Harf, s["990000001"].EtkinSinav));
        Assert.Equal((55m, "FF"), (s["990000002"].Agirlikli, s["990000002"].Harf));
        Assert.Contains("alt sınırın (30) altında", s["990000002"].Aciklama);
        Assert.Equal((62m, "CC", "Bütünleme"), (s["990000003"].Agirlikli, s["990000003"].Harf, s["990000003"].EtkinSinav));
        Assert.Equal(("FF", "Final ve bütünlemeye girmedi"), (s["990000004"].Harf, s["990000004"].Aciklama));
        Assert.Equal((54m, "DD", "Vizeye girmedi"), (s["990000005"].Agirlikli, s["990000005"].Harf, s["990000005"].Aciklama));
        Assert.Equal((49.6m, "DD", "Şartlı Geçer"), (s["990000006"].Agirlikli, s["990000006"].Harf, s["990000006"].Durum));
        Assert.Equal((49m, "FF", "Bütünleme"), (s["990000007"].Agirlikli, s["990000007"].Harf, s["990000007"].EtkinSinav));
        Assert.False(s["990000001"].ButunlemeListesinde);
        Assert.Null(s["990000004"].Butunleme);

        Assert.Equal((7, 2, 2, 3), (a.Ozet.Toplam, a.Ozet.Basarili, a.Ozet.SartliGecen, a.Ozet.Basarisiz));
        Assert.Equal(57.1m, a.Ozet.BasariOrani);
        Assert.Equal(7, a.HarfDagilimi.Sum(h => h.Sayi));
        Assert.Equal(7, a.PuanDagilimi.Sum(d => d.Sayi));
        Assert.Equal(["Ara Sınav (Vize)", "Final", "Bütünleme"], a.Sinavlar.Select(x => x.Sinav));
        Assert.Equal((40, 60, 30), (a.Genel.VizeAgirligi, a.Genel.FinalAgirligi, a.Genel.FinalAltSiniri));
        Assert.Equal(1, a.Ciktilar.Single().SiraNo);

        // Excel: 4 sayfa, öğrenci satırları ve harfler API ile aynı
        // Varsayılan rapor kimlikleri gizler; dersin eğitmeni kimlikli raporu indirebilir
        using (var gizli = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/excel"))))
        {
            Assert.Equal("Öğrenci 001", gizli.Worksheet("Öğrenci Puanları").Cell(9, 3).GetString());
            Assert.Contains("*", gizli.Worksheet("Öğrenci Puanları").Cell(9, 2).GetString());
        }
        var yanit = await elif.GetAsync($"/api/dersler/{dersId}/donem/excel?kimlik=acik");
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        Assert.Equal("9990001_2026-2027_Donem_Analiz_Raporu.xlsx", yanit.Content.Headers.ContentDisposition!.FileNameStar);
        using var wb = new XLWorkbook(await yanit.Content.ReadAsStreamAsync());
        Assert.Equal(["Kurs Özeti", "Öğrenci Puanları", "Sınav İstatistikleri", "Öğrenme Çıktıları"], wb.Worksheets.Select(w => w.Name));
        var wo = wb.Worksheet("Öğrenci Puanları");
        Assert.Equal(("AĞIRLIKLI ORT.", "HARF"), (wo.Cell(8, 8).GetString(), wo.Cell(8, 9).GetString()));
        Assert.Equal(15, wo.LastRowUsed()!.RowNumber());
        var harfler = Enumerable.Range(9, 7).ToDictionary(r => wo.Cell(r, 2).GetString(), r => wo.Cell(r, 9).GetString());
        Assert.All(a.Ogrenciler, o => Assert.Equal(o.Harf, harfler[o.OgrenciNo]));
        Assert.Equal("G", wo.Cell(12, 5).GetString());   // 4. öğrenci finale girmedi
        Assert.Equal("", wo.Cell(9, 6).GetString());     // 1. öğrenci bütünleme listesinde değil
        Assert.Equal("DÖNEM ANALİZ RAPORU", wb.Worksheet("Kurs Özeti").Cell(5, 2).GetString());
        var wsi = wb.Worksheet("Sınav İstatistikleri");
        Assert.Equal(["Ara Sınav (Vize)", "Final", "Bütünleme"], Enumerable.Range(9, 3).Select(r => wsi.Cell(r, 1).GetString()));
    }

    [Fact]
    public async Task ButunlemesizDonem_FinalEtkinSinavdir()
    {
        var (elif, dersId) = await DersHazirla("9990002", butunlemeli: false);
        var a = await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem");
        var s3 = a!.Ogrenciler.Single(x => x.OgrenciNo == "990000003");
        Assert.Equal((44m, "FF", "Final"), (s3.Agirlikli, s3.Harf, s3.EtkinSinav));
        Assert.Equal("Finale girmedi", a.Ogrenciler.Single(x => x.OgrenciNo == "990000004").Aciklama);
        Assert.Equal(2, a.Sinavlar.Count);
    }

    [Fact]
    public async Task FinalTamamlanmadan_DonemRaporuAcilmaz_BaskasiGoremez()
    {
        var (elif, dersId) = await DersHazirla("9990003", butunlemeli: false, finalTamam: false);
        var yanit = await elif.GetAsync($"/api/dersler/{dersId}/donem");
        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Contains("tamamlanması gerekir", await yanit.Content.ReadAsStringAsync());

        var (_, acikDers) = await DersHazirla("9990004");
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/api/dersler/{acikDers}/donem")).StatusCode);
    }

    [Fact]
    public async Task DersSilme_TumSinavVerileriniKaldirir_BaskasiSilemez()
    {
        var (elif, dersId) = await DersHazirla("9990005");
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.DeleteAsync($"/api/dersler/{dersId}")).StatusCode);

        var sinavIdleri = uygulama.Veritabani().Sinavlar.Where(s => s.DersId == dersId).Select(s => s.Id).ToList();
        Assert.Equal(3, sinavIdleri.Count);
        Assert.True((await elif.DeleteAsync($"/api/dersler/{dersId}")).IsSuccessStatusCode);
        Assert.False(uygulama.Veritabani().Dersler.Any(d => d.Id == dersId));
        Assert.True(uygulama.Veritabani().SinavSonuclari.Any(s => sinavIdleri.Contains(s.SinavId)));
        Assert.Equal(HttpStatusCode.NoContent, (await elif.DeleteAsync($"/api/cop-kutusu/dersler/{dersId}")).StatusCode);
        var db = uygulama.Veritabani();
        Assert.False(db.Dersler.IgnoreQueryFilters().Any(d => d.Id == dersId));
        Assert.False(db.SinavSonuclari.Any(s => sinavIdleri.Contains(s.SinavId)));
        Assert.False(db.OgrenmeCiktilari.Any(c => c.DersId == dersId));
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/api/dersler/{dersId}")).StatusCode);
    }

    [Fact]
    public async Task DegerlendirmePlani_BilesenlerinAgirlikliToplamiylaHesaplanir()
    {
        var (elif, dersId) = await DersHazirla("9990011");
        var yol = $"/api/dersler/{dersId}/degerlendirme-plani";

        // Doğrulama: toplam %100, tam bir final, en fazla bir vize
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(yol, new List<BilesenKaydi>
            { new(null, BilesenTuru.Vize, "Vize", 30), new(null, BilesenTuru.Final, "Final", 60) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(yol, new List<BilesenKaydi>
            { new(null, BilesenTuru.Final, "Final", 50), new(null, BilesenTuru.Final, "Final 2", 50) })).StatusCode);
        var mehmet = await uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.PutAsJsonAsync(yol, new List<BilesenKaydi>())).StatusCode);

        // Plan: Vize %30, Ödev 1 %20, Final %50
        var plan = (await (await elif.PutAsJsonAsync(yol, new List<BilesenKaydi>
        {
            new(null, BilesenTuru.Vize, "Vize", 30), new(null, BilesenTuru.Odev, "  Ödev   1 ", 20), new(null, BilesenTuru.Final, "Final", 50),
        })).Content.ReadFromJsonAsync<DegerlendirmePlani>())!;
        Assert.True(plan.OzelPlan);
        Assert.Equal(["Vize", "Ödev 1", "Final"], plan.Bilesenler.Select(b => b.Ad));
        var odev = plan.Bilesenler[1];
        Assert.False(odev.SinavBileseni);

        // Excel önizleme: yeni, hatalı ve boş satırlar; kaydetmez
        using (var kitap = new XLWorkbook())
        {
            var ws = kitap.AddWorksheet("Notlar");
            ws.Cell(1, 1).Value = "OGRENCINO"; ws.Cell(1, 2).Value = "ADSOYAD"; ws.Cell(1, 3).Value = "NOT";
            ws.Cell(2, 1).Value = "990000001"; ws.Cell(2, 3).Value = 100;
            ws.Cell(3, 1).Value = "990000003"; ws.Cell(3, 3).Value = 60;
            ws.Cell(4, 1).Value = "990000005"; ws.Cell(4, 3).Value = 150;
            ws.Cell(5, 1).Value = "990000006";
            using var akis = new MemoryStream();
            kitap.SaveAs(akis);
            var form = new MultipartFormDataContent { { new ByteArrayContent(akis.ToArray()), "dosya", "odev.xlsx" } };
            var o = (await (await elif.PostAsync($"{yol}/{odev.Id}/notlar/onizle", form)).Content.ReadFromJsonAsync<NotOnizleme>())!;
            Assert.Equal(["Yeni", "Yeni", "Hatali", "Ayni"], o.Satirlar.Select(x => x.Durum));
        }
        Assert.All((await elif.GetFromJsonAsync<BilesenNotlari>($"{yol}/{odev.Id}/notlar"))!.Ogrenciler, x => Assert.Null(x.Puan));

        // İlk not girişi değişiklik sayılmaz, gerekçe istemez
        Assert.Equal(HttpStatusCode.OK, (await elif.PutAsJsonAsync($"{yol}/{odev.Id}/notlar", new BilesenNotKaydi(
            [new("990000001", "", 100), new("990000003", "", 60), new("990000007", "", 80)]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/{odev.Id}/notlar",
            new BilesenNotKaydi([new("990000001", "", 101)], "Hatalı giriş düzeltmesi"))).StatusCode);
        // Mevcut notu değiştirmek gerekçe ister; değişiklik eski/yeni değerle geçmişe yazılır
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/{odev.Id}/notlar",
            new BilesenNotKaydi([new("990000003", "", 70)]))).StatusCode);
        var duzeltilmis = (await (await elif.PutAsJsonAsync($"{yol}/{odev.Id}/notlar",
            new BilesenNotKaydi([new("990000003", "", 70)], "Ödev geç teslim cezası kaldırıldı"))).Content.ReadFromJsonAsync<BilesenNotlari>())!;
        var dg = Assert.Single(duzeltilmis.Degisiklikler!);
        Assert.Equal(("990000003", 60m, 70m, "Ödev geç teslim cezası kaldırıldı"), (dg.OgrenciNo, dg.EskiPuan!.Value, dg.YeniPuan!.Value, dg.Gerekce));
        (await elif.PutAsJsonAsync($"{yol}/{odev.Id}/notlar", new BilesenNotKaydi([new("990000003", "", 60)], "Geri alındı: yanlış öğrenci"))).EnsureSuccessStatusCode();
        // Vize/final bileşenine not girilmez (notu sınavdan gelir)
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"{yol}/{plan.Bilesenler[0].Id}/notlar")).StatusCode);

        var a = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        var s = a.Ogrenciler.ToDictionary(x => x.OgrenciNo);
        Assert.Equal((89m, "AA"), (s["990000001"].Agirlikli, s["990000001"].Harf));       // 24 + 20 + 45
        Assert.Equal((62m, "Bütünleme"), (s["990000003"].Agirlikli, s["990000003"].EtkinSinav)); // 15 + 12 + 35 (büt)
        Assert.Equal(39.7m, s["990000006"].Agirlikli);                                    // 14,7 + 0 + 25
        Assert.Contains("Notu girilmemiş: Ödev 1", s["990000006"].Aciklama);
        Assert.Equal([("Vize", (decimal?)80), ("Ödev 1", 100), ("Final", 90)], s["990000001"].Bilesenler!.Select(b => (b.Ad, b.Puan)));
        Assert.True(a.Genel.OzelPlan);
        // Eski (grupsuz) plan: vize + ödev ara sınav grubunu (%50), final dönem sonu grubunu (%50) oluşturur
        Assert.Equal((50, 50), (a.Genel.VizeAgirligi, a.Genel.FinalAgirligi));

        using (var rapor = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/excel"))))
            Assert.Equal("ÖDEV 1 (%20)", rapor.Worksheet("Bileşen Notları").Cell(8, 5).GetString());

        // Plan kaldırılınca yönetmelik ağırlıklarına döner, ödev notları da silinir
        var bos = (await (await elif.PutAsJsonAsync(yol, new List<BilesenKaydi>())).Content.ReadFromJsonAsync<DegerlendirmePlani>())!;
        Assert.False(bos.OzelPlan);
        Assert.Empty(uygulama.Veritabani().BilesenNotlari.Where(n => n.BilesenId == odev.Id));
        a = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        Assert.Equal(86m, a.Ogrenciler.Single(x => x.OgrenciNo == "990000001").Agirlikli);
    }

    [Fact]
    public async Task GrupluPlan_GrupPuanlariVeBonusIleHesaplanir()
    {
        var (elif, dersId) = await DersHazirla("9990013");
        var yol = $"/api/dersler/{dersId}/degerlendirme-plani";
        BilesenKaydi Ara(BilesenTuru t, string ad, int w) => new(null, t, ad, w, DegerlendirmeGrubu.AraSinav);
        var final = new BilesenKaydi(null, BilesenTuru.Final, "Final", 100, DegerlendirmeGrubu.DonemSonu);
        var bonus = new BilesenKaydi(null, BilesenTuru.Bonus, "Bonus", 5, DegerlendirmeGrubu.Bonus);

        // Doğrulama: grup içi toplamlar %100, final dönem sonu grubunda, bonus en fazla 20 puan, grup ağırlığı zorunlu
        foreach (var hatali in new[]
        {
            new PlanKaydi(40, [Ara(BilesenTuru.Vize, "Vize", 70), Ara(BilesenTuru.Proje, "Proje", 20), final]),
            new PlanKaydi(40, [Ara(BilesenTuru.Vize, "Vize", 100), new(null, BilesenTuru.Final, "Final", 100, DegerlendirmeGrubu.AraSinav)]),
            new PlanKaydi(40, [Ara(BilesenTuru.Vize, "Vize", 100), final, bonus with { Agirlik = 25 }]),
            new PlanKaydi(null, [Ara(BilesenTuru.Vize, "Vize", 100), final]),
            new PlanKaydi(40, [Ara(BilesenTuru.Vize, "Vize", 100), final with { Grup = null }]),
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync(yol, hatali)).StatusCode);

        // Ara sınav grubu %40 (vize %70, proje %30), dönem sonu grubu %60 (final %100), en fazla +5 bonus
        var plan = (await (await elif.PutAsJsonAsync(yol, new PlanKaydi(40,
            [Ara(BilesenTuru.Vize, "Vize", 70), Ara(BilesenTuru.Proje, "Proje", 30), final, bonus]))).Content.ReadFromJsonAsync<DegerlendirmePlani>())!;
        Assert.True(plan.Gruplu);
        Assert.Equal((40, 60), (plan.AraGrupAgirligi, plan.DonemSonuGrupAgirligi));
        Assert.Equal([28m, 12m, 60m, 0m], plan.Bilesenler.Select(b => b.Etkin));
        var proje = plan.Bilesenler.Single(b => b.Ad == "Proje");
        var bon = plan.Bilesenler.Single(b => b.Ad == "Bonus");
        Assert.Equal(("Bonus", 5), (bon.Grup, (await elif.GetFromJsonAsync<BilesenNotlari>($"{yol}/{bon.Id}/notlar"))!.EnYuksekNot));

        (await elif.PutAsJsonAsync($"{yol}/{proje.Id}/notlar", new BilesenNotKaydi([new("990000001", "", 100)]))).EnsureSuccessStatusCode();
        // Bonus notu sınırı aşamaz
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/{bon.Id}/notlar", new BilesenNotKaydi([new("990000001", "", 6)]))).StatusCode);
        (await elif.PutAsJsonAsync($"{yol}/{bon.Id}/notlar", new BilesenNotKaydi([new("990000001", "", 5), new("990000003", "", 3)]))).EnsureSuccessStatusCode();
        // Bonus sınavı açılamaz
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/bilesen-{bon.Id}/dosyalar",
            new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } })).StatusCode);

        var a = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        var s = a.Ogrenciler.ToDictionary(x => x.OgrenciNo);
        // Ara grup: 80×0,7 + 100×0,3 = 86 → ×0,4 = 34,4; final 90 × 0,6 = 54; +5 bonus = 93,4
        Assert.Equal((86m, 90m, 5m, 93.4m), (s["990000001"].AraGrup!.Value, s["990000001"].DonemSonuGrup!.Value, s["990000001"].Bonus!.Value, s["990000001"].Agirlikli));
        // Büt finalin yerine: ara 35 × 0,4 = 14; büt 70 × 0,6 = 42; +3 bonus = 59
        Assert.Equal((70m, 59m), (s["990000003"].DonemSonuGrup!.Value, s["990000003"].Agirlikli));
        // Bonusu girilmeyen öğrenci eksik not sayılmaz; proje eksikliği yazılır
        Assert.Equal(0m, s["990000006"].Bonus);
        Assert.DoesNotContain("Bonus", s["990000006"].Aciklama ?? "");
        Assert.Contains("Proje", s["990000006"].Aciklama ?? "");
        Assert.Equal((40, 60), (a.Genel.VizeAgirligi, a.Genel.FinalAgirligi));
        Assert.Equal([("Vize", "AraSinav", 70m), ("Proje", "AraSinav", 30m), ("Final", "DonemSonu", 100m), ("Bonus", "Bonus", 0m)],
            a.Genel.Plan!.Select(b => (b.Ad, b.Grup, b.GrupIci)));

        using var rapor = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"/api/dersler/{dersId}/donem/excel")));
        var ws = rapor.Worksheet("Bileşen Notları");
        Assert.Equal(["VİZE (%28)", "PROJE (%12)", "FİNAL (%60)", "BONUS (EN FAZLA +5)", "ARA SINAV GRUBU (%40)"],
            Enumerable.Range(4, 5).Select(c => ws.Cell(8, c).GetString()));
    }

    [Fact]
    public async Task VizesizPlan_FinalTamamlaninDonemAcilir()
    {
        var (elif, dersId) = await DersHazirla("9990012", butunlemeli: false);
        await elif.PutAsJsonAsync($"/api/dersler/{dersId}/degerlendirme-plani", new List<BilesenKaydi>
            { new(null, BilesenTuru.Proje, "Proje", 40), new(null, BilesenTuru.Final, "Final", 60) });
        var a = (await elif.GetFromJsonAsync<DonemAnaliziYaniti>($"/api/dersler/{dersId}/donem"))!;
        // Vize planda olmadığı için hesaba girmez ve "vizeye girmedi" yazılmaz
        var s = a.Ogrenciler.Single(x => x.OgrenciNo == "990000005");
        Assert.Equal(54m, s.Agirlikli);   // proje notu yok (0) + 90 × %60
        Assert.DoesNotContain("Vizeye girmedi", s.Aciklama ?? "");
        Assert.True((await elif.GetFromJsonAsync<DersDetayi>($"/api/dersler/{dersId}"))!.DonemDegerlendirmeAcik);
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>
/// Yönerge: bölüm başkanı "Bologna'dan Dersleri Getir" ile dersleri ve öğrenme çıktılarını aktarır; kod, ad, yarıyıl, kredi/AKTS
/// bilgilerini kontrol eder. Bologna güncellemesinde eski ve yeni bilgiler karşılaştırılır, değişiklikler onayla uygulanır; Bologna
/// değişiklikleri eski kayıtları bozmaz.
/// </summary>
public class BolognaAktarimTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Yil = "2026-2027";

    private static byte[] Sablon(IEnumerable<object?[]> dersler, IEnumerable<object?[]> ciktilar)
    {
        using var wb = new XLWorkbook();
        var ds = wb.AddWorksheet(BolognaAktarimServisi.DersSayfasi);
        string[] b = ["Ders Kodu", "Ders Adı", "Yarıyıl", "Teorik", "Uygulama", "Kredi", "AKTS", "Tür (Zorunlu/Seçmeli)"];
        for (var i = 0; i < b.Length; i++) ds.Cell(1, i + 1).Value = b[i];
        var r = 2;
        foreach (var d in dersler) { for (var i = 0; i < d.Length; i++) ds.Cell(r, i + 1).Value = XLCellValue.FromObject(d[i]); r++; }
        var cs = wb.AddWorksheet(BolognaAktarimServisi.CiktiSayfasi);
        string[] cb = ["Ders Kodu", "ÖÇ No", "Öğrenme Çıktısı", "PÇ1", "PÇ2", "PÇ99"];
        for (var i = 0; i < cb.Length; i++) cs.Cell(1, i + 1).Value = cb[i];
        r = 2;
        foreach (var c in ciktilar) { for (var i = 0; i < c.Length; i++) cs.Cell(r, i + 1).Value = XLCellValue.FromObject(c[i]); r++; }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static MultipartFormDataContent Form(byte[] dosya, string yil, string donem, string? secilenler = null, string ad = "bologna.xlsx")
    {
        var c = new ByteArrayContent(dosya);
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var f = new MultipartFormDataContent { { c, "dosya", ad }, { new StringContent(yil), "akademikYil" }, { new StringContent(donem), "donem" } };
        if (secilenler is not null) f.Add(new StringContent(secilenler), "secilenler");
        return f;
    }

    [Fact]
    [Trait("Kabul", "K3")]
    public async Task BolognadanDersleriGetir_KarsilastirirOnaylaUygular_EskiKayitlarDegismez()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var dekanlik = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        int bolumId, oncekiId, mevcutId;
        using (var db = uygulama.Veritabani())
        {
            bolumId = db.Kullanicilar.Single(k => k.Eposta == BaslangicVerisi.DemoBolumBaskani).BolumId!.Value;
            var pc1 = db.ProgramCiktilari.Single(p => p.BolumId == bolumId && p.SiraNo == 1).Id;
            var diger = new Bolum { FakulteId = db.Bolumler.Single(b => b.Id == bolumId).FakulteId, Ad = "Bologna Test Bölümü" };
            db.AkademikDonemler.Add(new AkademikDonem { AkademikYil = "2018-2019", Donem = Donem.Bahar, Durum = DonemDurumu.Kapali });
            // Geçen yıl açılmış BLG101 (bu yıl yeni açılacak)
            var once = new Ders { Kod = "BLG101", Ad = "Programlamaya Giriş", AkademikYil = "2025-2026", Donem = Donem.Guz, Sinif = 1, BolumId = bolumId, Akts = 5, Yariyil = 1 };
            once.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Algoritma yazar." });
            // Bu yıl açık BLG201; ÖÇ2 bir sınav sorusuna bağlı
            var mevcut = new Ders { Kod = "BLG201", Ad = "Veri Yapıları", AkademikYil = Yil, Donem = Donem.Guz, Sinif = 2, BolumId = bolumId, Akts = 4, Kredi = 3, Yariyil = 3, TeorikSaat = 3 };
            var oc1 = new OgrenmeCiktisi { SiraNo = 1, Aciklama = "Liste yapılarını açıklar." };
            oc1.Katkilar.Add(new CiktiKatkisi { OgrenmeCiktisi = oc1, ProgramCiktisiId = pc1, Duzey = 2 });
            var oc2 = new OgrenmeCiktisi { SiraNo = 2, Aciklama = "Ağaç yapılarını kullanır." };
            mevcut.OgrenmeCiktilari.AddRange([oc1, oc2]);
            var sinav = new Sinav { Ders = mevcut, Tur = SinavTuru.Vize, Format = SinavFormati.AcikUclu, SoruSayisi = 1, MaksimumPuan = 100 };
            sinav.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi { OgrenmeCiktisi = oc2, SoruNo = 1, Duzey = CiktiDuzeyi.Birincil, Pay = 100 });
            var cakisan = new Ders { Kod = "BLG401", Ad = "Başka Bölümde", AkademikYil = Yil, Donem = Donem.Guz, Sinif = 4, Bolum = diger };
            db.Dersler.AddRange(once, mevcut, cakisan);
            db.Sinavlar.Add(sinav);
            await db.SaveChangesAsync();
            (oncekiId, mevcutId) = (once.Id, mevcut.Id);
        }

        var dosya = Sablon(
        [
            ["BLG101", "Programlamaya Giriş", 1, 3, 2, 4, 6, "Zorunlu"],
            ["BLG102", "Nesneye Yönelik Programlama", 2, 3, 2, 4, 6, "Zorunlu"],
            ["BLG201", "Veri Yapıları ve Algoritmalar", 3, 3, 0, 3, 6, "Zorunlu"],
            ["BLG301", "Hatalı Ders", "x", 3, 0, 3, 5, "Seçmeli"],
            ["BLG401", "Başka Bölümde", 7, 3, 0, 3, 5, "Seçmeli"],
        ],
        [
            ["BLG101", 1, "Algoritma tasarlar ve kodlar.", 5, 3, null],
            ["BLG101", 2, "Hata ayıklama araçlarını kullanır.", null, 4, null],
            ["BLG201", 1, "Liste ve yığın yapılarını açıklar.", 4, null, null],
            ["BLG999", 1, "Listede olmayan ders.", null, null, null],
        ]);

        // Yetki ve dönem kuralları
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.PostAsync("/api/birim/bologna/onizle", Form(dosya, Yil, "Guz"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await elif.PostAsync("/api/birim/bologna/onizle", Form(dosya, Yil, "Guz"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsync("/api/birim/bologna/onizle", Form(dosya, "2018-2019", "Bahar"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsync("/api/birim/bologna/onizle", Form(dosya, Yil, "Guz", ad: "liste.csv"))).StatusCode);

        // Önizleme: her ders mevcut kayıtla (yoksa önceki dönemle) karşılaştırılır
        var yanit = await baskan.PostAsync("/api/birim/bologna/onizle", Form(dosya, Yil, "Guz"));
        Assert.True(yanit.IsSuccessStatusCode, await yanit.Content.ReadAsStringAsync());
        var o = (await yanit.Content.ReadFromJsonAsync<AktarimOnizleme>())!;
        AktarimSatiri D(string kod) => o.Dersler.Single(x => x.Kod == kod);
        Assert.Equal(("Yeni", "2025-2026 Güz"), (D("BLG101").Durum, D("BLG101").OncekiDonem));
        Assert.Contains("AKTS: 5 → 6", D("BLG101").Degisiklikler);
        Assert.Contains(D("BLG101").Degisiklikler, x => x.StartsWith("ÖÇ1 açıklaması değişti"));
        Assert.Equal("BaskaDonem", D("BLG102").Durum);
        var deg = D("BLG201");
        Assert.Equal(("Degisen", mevcutId), (deg.Durum, deg.DersId!.Value));
        foreach (var f in new[] { "Ders adı: Veri Yapıları → Veri Yapıları ve Algoritmalar", "AKTS: 4 → 6", "Uygulama saati: — → 0", "ÖÇ1–PÇ1 katkısı: 2 → 4" })
            Assert.Contains(f, deg.Degisiklikler);
        Assert.Contains(deg.Degisiklikler, x => x.StartsWith("ÖÇ2 kaldırıldı"));
        Assert.Equal("Hatali", D("BLG301").Durum);
        Assert.Contains(D("BLG301").Hatalar, x => x.Contains("Yarıyıl"));
        Assert.Equal("Cakisma", D("BLG401").Durum);
        Assert.Contains(o.Uyarilar, x => x.Contains("PÇ99"));
        Assert.Contains(o.Uyarilar, x => x.Contains("BLG999"));
        using (var db = uygulama.Veritabani())
            Assert.False(db.Dersler.Any(d => d.Kod == "BLG101" && d.AkademikYil == Yil)); // önizleme kaydetmez

        // Onay: yalnızca seçilenler; başka döneme ait ders atlanır, sınavda kullanılan çıktı silinmez
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsync("/api/birim/bologna/uygula", Form(dosya, Yil, "Guz", ""))).StatusCode);
        var uygula = await baskan.PostAsync("/api/birim/bologna/uygula", Form(dosya, Yil, "Guz", "BLG101, BLG201, BLG102"));
        Assert.True(uygula.IsSuccessStatusCode, await uygula.Content.ReadAsStringAsync());
        var s = (await uygula.Content.ReadFromJsonAsync<AktarimSonucu>())!;
        Assert.Equal((1, 1, 1), (s.Acilan, s.Guncellenen, s.Atlanan));
        Assert.Contains(s.Uyarilar, x => x.Contains("BLG201 ÖÇ2") && x.Contains("silinmedi"));
        using (var db = uygulama.Veritabani())
        {
            var yeni = db.Dersler.Include(d => d.OgrenmeCiktilari).ThenInclude(c => c.Katkilar).Single(d => d.Kod == "BLG101" && d.AkademikYil == Yil);
            Assert.Equal((Donem.Guz, 1, 1, 4m, 6m, 3, 2, bolumId), (yeni.Donem, yeni.Sinif, yeni.Yariyil!.Value, yeni.Kredi!.Value, yeni.Akts!.Value, yeni.TeorikSaat!.Value, yeni.UygulamaSaat!.Value, yeni.BolumId));
            Assert.Equal(["Algoritma tasarlar ve kodlar.", "Hata ayıklama araçlarını kullanır."], yeni.OgrenmeCiktilari.OrderBy(c => c.SiraNo).Select(c => c.Aciklama).ToList());
            Assert.Equal(2, yeni.OgrenmeCiktilari.Single(c => c.SiraNo == 1).Katkilar.Count);
            Assert.False(db.Dersler.Any(d => d.Kod == "BLG102"));
            var m = db.Dersler.Include(d => d.OgrenmeCiktilari).ThenInclude(c => c.Katkilar).Single(d => d.Id == mevcutId);
            Assert.Equal(("Veri Yapıları ve Algoritmalar", 6m), (m.Ad, m.Akts!.Value));
            Assert.Equal("Liste ve yığın yapılarını açıklar.", m.OgrenmeCiktilari.Single(c => c.SiraNo == 1).Aciklama);
            Assert.Equal(4, m.OgrenmeCiktilari.Single(c => c.SiraNo == 1).Katkilar.Single().Duzey);
            Assert.Contains(m.OgrenmeCiktilari, c => c.SiraNo == 2); // sınavda kullanıldığı için kaldı
            // Geçen yılın kaydı değişmedi
            var eski = db.Dersler.Include(d => d.OgrenmeCiktilari).Single(d => d.Id == oncekiId);
            Assert.Equal((5m, "Algoritma yazar."), (eski.Akts!.Value, eski.OgrenmeCiktilari.Single().Aciklama));
            Assert.Contains(db.IslemKayitlari.AsNoTracking().Select(k => k.Islem).ToList(), i => i == "Bologna'dan dersler aktarıldı");
        }

        // Aynı dosyayla yeniden önizleme: BLG101 artık aynı
        var tekrar = (await (await baskan.PostAsync("/api/birim/bologna/onizle", Form(dosya, Yil, "Guz"))).Content.ReadFromJsonAsync<AktarimOnizleme>())!;
        Assert.Equal("Ayni", tekrar.Dersler.Single(x => x.Kod == "BLG101").Durum);

        // Şablon bölümün derslerinin en son bilgileriyle dolu gelir
        using (var wb = new XLWorkbook(new MemoryStream(await baskan.GetByteArrayAsync("/api/birim/bologna/sablon"))))
        {
            var ds = wb.Worksheet(BolognaAktarimServisi.DersSayfasi);
            var satir = ds.RowsUsed().Single(r => r.Cell(1).GetString() == "BLG101");
            Assert.Equal((1, 6), (satir.Cell(3).GetValue<int>(), satir.Cell(7).GetValue<int>()));
            Assert.Contains(wb.Worksheet(BolognaAktarimServisi.CiktiSayfasi).RowsUsed(), r => r.Cell(1).GetString() == "BLG101" && r.Cell(3).GetString() == "Hata ayıklama araçlarını kullanır.");
            Assert.DoesNotContain(ds.RowsUsed(), r => r.Cell(1).GetString() == "BLG401");
            // Öğretim Elemanı sütunu dersin son dönemdeki sorumlusuyla dolu gelir; okunurken ekip önerisine aktarılır
            Assert.Equal("Öğretim Elemanı", ds.Cell(1, 9).GetString());
            Assert.Equal("Dr. Öğr. Üyesi Elif Yıldırım", ds.RowsUsed().Single(r => r.Cell(1).GetString() == "3301104").Cell(9).GetString());
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;
            var okunan = BolognaAktarimServisi.Oku(ms, [1, 2]).Dersler;
            Assert.Equal("Dr. Öğr. Üyesi Elif Yıldırım", okunan.Single(d => d.Kod == "3301104").OgretimElemani);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await dekanlik.GetAsync("/api/birim/bologna/sablon")).StatusCode);
    }

    [Fact]
    [Trait("Kabul", "K3")]
    public async Task DersBolognaExcel_YariyilKrediOkunur_DegisiklikleriGosterir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        int dersId;
        using (var db = uygulama.Veritabani()) dersId = db.Dersler.Single(d => d.Kod == "3301104").Id;
        var yol = $"/api/dersler/{dersId}/bologna";
        var b = (await elif.GetFromJsonAsync<BolognaBilgisi>(yol))!;
        (await elif.PutAsJsonAsync(yol, new BolognaKaydi(5, 3, 0, false, [new(null, "Kümeler üzerinde işlem yapar.", new() { [1] = 3 })], 1, 3))).EnsureSuccessStatusCode();
        Assert.Equal((1, 3m), ((await elif.GetFromJsonAsync<BolognaBilgisi>(yol))!.Yariyil!.Value, (await elif.GetFromJsonAsync<BolognaBilgisi>(yol))!.Kredi!.Value));

        using var wb = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"{yol}/excel")));
        var bilgi = wb.Worksheet("Ders Bilgileri");
        bilgi.RowsUsed().Single(r => r.Cell(1).GetString() == "AKTS").Cell(2).Value = 6;
        bilgi.RowsUsed().Single(r => r.Cell(1).GetString() == "Yarıyıl").Cell(2).Value = 3;
        wb.Worksheet("Öğrenme Çıktıları").Cell(3, 2).Value = "İspat yöntemlerini uygular.";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        var c = new ByteArrayContent(ms.ToArray());
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var on = (await (await elif.PostAsync($"{yol}/excel", new MultipartFormDataContent { { c, "dosya", "b.xlsx" } })).Content.ReadFromJsonAsync<BolognaExcelOnizleme>())!;
        Assert.Equal((3, 6m), (on.Kayit.Yariyil!.Value, on.Kayit.Akts!.Value));
        Assert.Contains("AKTS: 5 → 6", on.Degisiklikler!);
        Assert.Contains("Yarıyıl: 1 → 3", on.Degisiklikler!);
        Assert.Contains(on.Degisiklikler!, x => x.StartsWith("ÖÇ2 eklendi"));
    }
}

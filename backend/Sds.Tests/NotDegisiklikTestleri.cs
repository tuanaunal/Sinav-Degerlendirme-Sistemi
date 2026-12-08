using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Yönerge: not değişikliklerinde eski/yeni değer, kullanıcı, tarih ve gerekçe saklanır; kayıtlar değiştirilemez.</summary>
public class NotDegisiklikTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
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

    [Fact]
    [Trait("Kabul", "K7")]
    public async Task SinavNotuDegisiklikleri_GerekceIster_EskiYeniDegerKullaniciVeGerekceyiSaklar()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var id = await NotDuzenlemeyeHazirla(elif);
        var yol = $"/api/sinavlar/{id}/notlar";
        var hedef = (await elif.GetFromJsonAsync<NotListesi>(yol))!.Satirlar.First(s => s.SinavaGirdi && s.HamPuan < 80);
        var ham = hedef.HamPuan;

        // Elle düzeltme: gerekçesiz veya çok kısa gerekçeyle reddedilir
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/{hedef.SonucId}/manuel", new ManuelPuanIstegi(90))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PutAsJsonAsync($"{yol}/{hedef.SonucId}/manuel", new ManuelPuanIstegi(90, " abc "))).StatusCode);
        Assert.Empty((await Gecmis(elif, id, hedef.OgrenciNo)));

        (await elif.PutAsJsonAsync($"{yol}/{hedef.SonucId}/manuel", new ManuelPuanIstegi(90, "İtiraz: 5. soru yeniden okundu"))).EnsureSuccessStatusCode();
        var g = await Gecmis(elif, id, hedef.OgrenciNo);
        var ilk = Assert.Single(g);
        Assert.Equal((NotDegisiklikTuru.ElleDuzeltme, ham, 90m), (Enum.Parse<NotDegisiklikTuru>(ilk.Tur), ilk.EskiPuan, ilk.YeniPuan));
        Assert.Equal("İtiraz: 5. soru yeniden okundu", ilk.Gerekce);
        Assert.Contains("Elif", ilk.KullaniciAdi);
        Assert.Equal("Ara Sınav (Vize)", ilk.Kapsam);
        Assert.True((DateTime.UtcNow - ilk.Tarih).TotalMinutes < 5);

        // Bonus: açıklama gerekçedir ve zorunludur
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsJsonAsync($"{yol}/bonus", new BonusIstegi([hedef.SonucId], 5, null))).StatusCode);
        var bonuslu = (await (await elif.PostAsJsonAsync($"{yol}/bonus", new BonusIstegi([hedef.SonucId], 5, "Derse katılım"))).Content.ReadFromJsonAsync<NotListesi>())!;
        var ekleme = bonuslu.Satirlar.Single(s => s.SonucId == hedef.SonucId).Eklemeler.Single(e => e.Tur == "Bonus");

        // Ekleme silme: gövdesiz istek reddedilir, gerekçeyle silinir
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.DeleteAsync($"{yol}/eklemeler/{ekleme.Id}")).StatusCode);
        var sil = new HttpRequestMessage(HttpMethod.Delete, $"{yol}/eklemeler/{ekleme.Id}") { Content = JsonContent.Create(new GerekceIstegi("Yanlış öğrenciye eklenmişti")) };
        (await elif.SendAsync(sil)).EnsureSuccessStatusCode();

        // Ham puana dönüş de gerekçe ister
        (await elif.PutAsJsonAsync($"{yol}/{hedef.SonucId}/manuel", new ManuelPuanIstegi(null, "İtiraz komisyonu ham puanı onayladı"))).EnsureSuccessStatusCode();

        g = await Gecmis(elif, id, hedef.OgrenciNo);
        Assert.Equal(
            [(NotDegisiklikTuru.HamPuanaDonus, 90m, ham), (NotDegisiklikTuru.EklemeSilindi, 95m, 90m), (NotDegisiklikTuru.BonusEklendi, 90m, 95m), (NotDegisiklikTuru.ElleDuzeltme, ham, 90m)],
            g.Select(x => (Enum.Parse<NotDegisiklikTuru>(x.Tur), x.EskiPuan!.Value, x.YeniPuan!.Value)));
        var satir = (await elif.GetFromJsonAsync<NotListesi>(yol))!.Satirlar.Single(s => s.SonucId == hedef.SonucId);
        Assert.Equal((4, ham), (satir.DegisiklikSayisi, satir.DuzeltilmisPuan!.Value));

        // İşlem kaydına da gerekçe yazılır
        Assert.Contains(uygulama.Veritabani().IslemKayitlari.AsNoTracking().Where(k => k.SinavId == id).Select(k => k.Ayrinti).ToList(),
            a => a != null && a.Contains("Gerekçe: Yanlış öğrenciye eklenmişti"));

        // Proje notu dosyası: gerekçe yazılmazsa dosya adı gerekçe olur; yalnızca notu değişen öğrenciler kaydedilir
        var proje = new MultipartFormDataContent { { Icerik("Proje_Notlari_3304701.xlsx"), "dosya", "Proje_Notlari_3304701.xlsx" } };
        var py = (await (await elif.PostAsync($"{yol}/proje", proje)).Content.ReadFromJsonAsync<ProjeYuklemeSonucu>())!;
        var tum = await Gecmis(elif, id, null);
        var projeKayitlari = tum.Where(x => x.Tur == nameof(NotDegisiklikTuru.ProjeNotu)).ToList();
        Assert.InRange(projeKayitlari.Count, 1, py.Eklenen);
        Assert.All(projeKayitlari, x => Assert.Contains("Proje_Notlari_3304701.xlsx", x.Gerekce));

        // Excel çıktısında değişiklik geçmişi sayfası
        using (var kitap = new XLWorkbook(new MemoryStream(await elif.GetByteArrayAsync($"{yol}/excel"))))
        {
            var ws = kitap.Worksheet("NotDegisiklikleri");
            Assert.Equal("GEREKCE", ws.Cell(1, 7).GetString());
            Assert.Equal(tum.Count + 1, ws.LastRowUsed()!.RowNumber());
        }

        // Kayıtlar değiştirilemez ve silinemez
        using (var db = uygulama.Veritabani())
        {
            var kayit = db.NotDegisiklikleri.First(d => d.SinavId == id);
            kayit.Gerekce = "değiştirildi";
            Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        }
        using (var db = uygulama.Veritabani())
        {
            db.NotDegisiklikleri.Remove(db.NotDegisiklikleri.First(d => d.SinavId == id));
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }
    }

    private static async Task<List<NotDegisiklikBilgisi>> Gecmis(HttpClient istemci, int sinavId, string? ogrenciNo) =>
        (await istemci.GetFromJsonAsync<List<NotDegisiklikBilgisi>>(
            $"/api/sinavlar/{sinavId}/notlar/degisiklikler" + (ogrenciNo is null ? "" : $"?ogrenciNo={ogrenciNo}")))!;

    private async Task<int> NotDuzenlemeyeHazirla(HttpClient istemci)
    {
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3304701" && d.AkademikYil == "2026-2027").Id;
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Icerik("Optik_3304701_Vize.txt"), "optik", "optik.txt");
        form.Add(Icerik("OBIS_Sinif_Listesi_3304701_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var sinav = (await (await istemci.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!;

        var anahtar = (await istemci.GetFromJsonAsync<CevapAnahtari>($"/api/sinavlar/{sinav.Id}/cevap-anahtari"))!;
        var kitapciklar = anahtar.OptikSecenekleri.Where(o => o.CevapAnahtariMi).OrderBy(o => o.Kitapcik)
            .Select(o => new KitapcikCevaplari(o.Kitapcik!.Value, o.Cevaplar.Select(c => c.ToString()).ToList())).ToList();
        (await istemci.PutAsJsonAsync($"/api/sinavlar/{sinav.Id}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [], kitapciklar)))
            .EnsureSuccessStatusCode();

        var d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{sinav.Id}/eslestirme"))!;
        foreach (var k in d.BekleyenKagitlar)
            if (k.OneriSonucId is { } oneri) await istemci.PostAsJsonAsync($"/api/sinavlar/{sinav.Id}/eslestirme/eslestir", new ElleEslestir(k.Id, oneri));
            else await istemci.PostAsync($"/api/sinavlar/{sinav.Id}/eslestirme/gozardi/{k.Id}", null);
        d = (await istemci.GetFromJsonAsync<EslestirmeDurumu>($"/api/sinavlar/{sinav.Id}/eslestirme"))!;
        foreach (var e in d.Eslesenler.Where(e => e.Kitapcik is null))
            await istemci.PostAsJsonAsync($"/api/sinavlar/{sinav.Id}/eslestirme/kitapcik", new KitapcikSec(e.SonucId, 'B'));
        (await istemci.PostAsync($"/api/sinavlar/{sinav.Id}/eslestirme/tamamla", null)).EnsureSuccessStatusCode();
        return sinav.Id;
    }
}

using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>Bologna sunucusu yerine sahte kaynak: verilen dersleri döndürür; Ulasilamaz iken erişim hatası verir.</summary>
public class SahteBolognaKaynagi : IBolognaKaynagi
{
    public string Adres => "https://bolognayeni.selcuk.edu.tr";
    public bool Ulasilamaz { get; set; }
    public List<BolognaDersVerisi> Dersler { get; } = [];
    public List<string> IstenenProgramlar { get; } = [];

    public Task<List<BolognaDersVerisi>> DersleriGetirAsync(string programKodu, Donem? donem, ICollection<int> pcSiralari, CancellationToken iptal = default)
    {
        IstenenProgramlar.Add(programKodu);
        if (Ulasilamaz) throw new BolognaErisimHatasi("Bologna sistemine ulaşılamadı. Biraz sonra tekrar deneyin veya Excel şablonuyla aktarın.");
        return Task.FromResult(Dersler.Where(d => donem is null || d.Yariyil is not { } y || BolognaAktarimServisi.YariyilDonemi(y) == donem).ToList());
    }
}

public class BolognaUygulamasi : TestUygulamasi
{
    public SahteBolognaKaynagi Kaynak { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<IBolognaKaynagi>();
            s.AddSingleton<IBolognaKaynagi>(Kaynak);
        });
    }
}

/// <summary>
/// Yönerge: "Bologna sisteminden ders ve öğrenme çıktılarının aktarılması" — "Bologna'dan Dersleri Getir" düğmesi dersleri Bologna
/// sisteminden canlı okur; Excel aktarımıyla aynı karşılaştırma ve onay akışından geçer.
/// </summary>
public class BolognaCanliTestleri(BolognaUygulamasi uygulama) : IClassFixture<BolognaUygulamasi>
{
    [Fact]
    [Trait("Kabul", "K3")]
    public async Task BolognadanCanliGetir_ProgramAdresiKaydedilir_OnizlenirOnaylaAktarilir()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        uygulama.Kaynak.Dersler.AddRange([
            new BolognaDersVerisi("3301753", "Mühendislikte Tasarım", 7, 1, 4, 0, 2, false,
                [new(1, "Bilgisayar mühendisliği alanında gerçekçi bir problemi tanımlar.", new() { [1] = 4, [3] = 3 }),
                 new(2, "Probleme yönelik özgün bir sistem tasarımı geliştirir.", new() { [3] = 4 })]),
            new BolognaDersVerisi("3301571", "Makine Öğrenmesi", 5, 3, 4, 3, 0, true, [new(1, "Temel makine öğrenmesi yöntemlerini uygular.", new() { [2] = 4 })]),
            new BolognaDersVerisi("3301258", "Ayrık Matematik", 2, 3, 6, 3, 0, false, []),   // bahar: güz aktarımında gelmez
        ]);

        // Program kodu yokken canlı aktarım yapılamaz; yalnızca bölüm başkanı kaydeder; başka sunucunun adresi reddedilir
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsJsonAsync("/api/birim/bologna/canli/onizle", new BolognaCanliIstek("2026-2027", "Guz"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await elif.PutAsJsonAsync("/api/birim/bologna/kaynak", new BolognaKaynakKaydi("teknoloji_fakultesi-bilgisayar_muhendisligi"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PutAsJsonAsync("/api/birim/bologna/kaynak", new BolognaKaynakKaydi("https://kotu.example.com/x/dersler"))).StatusCode);
        var kayit = await baskan.PutAsJsonAsync("/api/birim/bologna/kaynak",
            new BolognaKaynakKaydi("https://bolognayeni.selcuk.edu.tr/teknoloji_fakultesi-bilgisayar_muhendisligi/dersler"));
        Assert.True(kayit.IsSuccessStatusCode, await kayit.Content.ReadAsStringAsync());
        var bilgi = (await baskan.GetFromJsonAsync<BolognaKaynakBilgisi>("/api/birim/bologna/kaynak"))!;
        Assert.Equal("teknoloji_fakultesi-bilgisayar_muhendisligi", bilgi.ProgramKodu);

        // Canlı önizleme: yalnızca güz yarıyılları; hiçbir şey kaydedilmez
        var o = (await (await baskan.PostAsJsonAsync("/api/birim/bologna/canli/onizle", new BolognaCanliIstek("2026-2027", "Guz"))).Content.ReadFromJsonAsync<AktarimOnizleme>())!;
        Assert.Equal(["3301571", "3301753"], o.Dersler.Select(d => d.Kod).Order().ToList());
        Assert.All(o.Dersler, d => Assert.Equal("Yeni", d.Durum));
        Assert.Contains("teknoloji_fakultesi-bilgisayar_muhendisligi", uygulama.Kaynak.IstenenProgramlar);
        using (var db = uygulama.Veritabani())
            Assert.False(db.Dersler.Any(d => d.Kod == "3301753"));

        // Onay: seçilen ders açılır, ÖÇ ve PÇ katkıları gelir; işlem kaydı canlı aktarımı belirtir
        Assert.Equal(HttpStatusCode.BadRequest, (await baskan.PostAsJsonAsync("/api/birim/bologna/canli/uygula", new BolognaCanliIstek("2026-2027", "Guz"))).StatusCode);
        var uygula = await baskan.PostAsJsonAsync("/api/birim/bologna/canli/uygula", new BolognaCanliIstek("2026-2027", "Guz", Secilenler: ["3301753"]));
        Assert.True(uygula.IsSuccessStatusCode, await uygula.Content.ReadAsStringAsync());
        Assert.Equal(1, (await uygula.Content.ReadFromJsonAsync<AktarimSonucu>())!.Acilan);
        using (var db = uygulama.Veritabani())
        {
            var ders = db.Dersler.Include(d => d.OgrenmeCiktilari).ThenInclude(c => c.Katkilar).Single(d => d.Kod == "3301753" && d.AkademikYil == "2026-2027");
            Assert.Equal((4, 7, 4m), (ders.Sinif, ders.Yariyil!.Value, ders.Akts!.Value));
            Assert.Equal(2, ders.OgrenmeCiktilari.Count);
            Assert.Equal(2, ders.OgrenmeCiktilari.Single(c => c.SiraNo == 1).Katkilar.Count);
            Assert.False(db.Dersler.Any(d => d.Kod == "3301571"));
            Assert.Contains(db.IslemKayitlari.AsNoTracking().Where(k => k.Islem == "Bologna'dan dersler aktarıldı").Select(k => k.Ayrinti).ToList(),
                a => a != null && a.Contains("Bologna sisteminden (canlı"));
        }

        // Yeniden getirince aktarılan ders "Aynı"
        o = (await (await baskan.PostAsJsonAsync("/api/birim/bologna/canli/onizle", new BolognaCanliIstek("2026-2027", "Guz"))).Content.ReadFromJsonAsync<AktarimOnizleme>())!;
        Assert.Equal("Ayni", o.Dersler.Single(d => d.Kod == "3301753").Durum);

        // Bologna'ya ulaşılamazsa 502 ve Excel önerisi
        uygulama.Kaynak.Ulasilamaz = true;
        var hata = await baskan.PostAsJsonAsync("/api/birim/bologna/canli/onizle", new BolognaCanliIstek("2026-2027", "Guz"));
        Assert.Equal(HttpStatusCode.BadGateway, hata.StatusCode);
        Assert.Contains("Excel", await hata.Content.ReadAsStringAsync());
        uygulama.Kaynak.Ulasilamaz = false;
    }

    /// <summary>
    /// Bologna'daki öğretim elemanı sistemdeki hesapla eşleşir; ekibi olmayan derse onayla sorumlu olarak atanır, mevcut ekip
    /// değiştirilmez; bulunamayan ad önerilmez.
    /// </summary>
    [Fact]
    public async Task BolognaOgretimElemani_EslesirVeOnaylaSorumluAtanir()
    {
        var baskan = await uygulama.GirisYapmisIstemciAsync(BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        await baskan.PutAsJsonAsync("/api/birim/bologna/kaynak", new BolognaKaynakKaydi("teknoloji_fakultesi-bilgisayar_muhendisligi"));
        int elifId, mehmetId;
        using (var db = uygulama.Veritabani())
        {
            elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
            mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
        }
        uygulama.Kaynak.Dersler.Clear();
        uygulama.Kaynak.Dersler.AddRange([
            new BolognaDersVerisi("3301799", "Bitirme Çalışması", 7, 2, 6, 0, 4, false, [], "ELİF YILDIRIM"),
            new BolognaDersVerisi("3301597", "Görüntü İşleme", 5, 3, 5, 3, 0, true, [], "Prof. Dr. Bilinmeyen Kişi"),
        ]);

        async Task<AktarimOnizleme> Onizle() =>
            (await (await baskan.PostAsJsonAsync("/api/birim/bologna/canli/onizle", new BolognaCanliIstek("2026-2027", "Guz"))).Content.ReadFromJsonAsync<AktarimOnizleme>())!;
        var o = await Onizle();
        var bitirme = o.Dersler.Single(d => d.Kod == "3301799");
        Assert.Equal(("Atanacak", elifId, "Dr. Öğr. Üyesi Elif Yıldırım"), (bitirme.EkipDurumu, bitirme.OnerilenEgitmenId!.Value, bitirme.OnerilenEgitmen));
        var goruntu = o.Dersler.Single(d => d.Kod == "3301597");
        Assert.Equal(("Bulunamadi", (int?)null), (goruntu.EkipDurumu, goruntu.OnerilenEgitmenId));

        var sonuc = (await (await baskan.PostAsJsonAsync("/api/birim/bologna/canli/uygula",
            new BolognaCanliIstek("2026-2027", "Guz", Secilenler: ["3301799", "3301597"], EkipAta: true))).Content.ReadFromJsonAsync<AktarimSonucu>())!;
        Assert.Equal((2, 1), (sonuc.Acilan, sonuc.EkipAtanan));
        using (var db = uygulama.Veritabani())
        {
            var e = db.DersEgitmenleri.Where(x => x.Ders.Kod == "3301799" && x.Ders.AkademikYil == "2026-2027").ToList();
            Assert.Equal((elifId, EgitmenGorevi.Sorumlu), (Assert.Single(e).KullaniciId, e[0].Gorev));
            Assert.False(db.DersEgitmenleri.Any(x => x.Ders.Kod == "3301597"));
        }

        // Bilgileri aynı, ekibi olmayan ders: yalnızca sorumlu ataması için seçilebilir; ekibi olan dersin sorumlusu değişmez
        uygulama.Kaynak.Dersler[1] = uygulama.Kaynak.Dersler[1] with { OgretimElemani = "MEHMET KAYA" };
        uygulama.Kaynak.Dersler[0] = uygulama.Kaynak.Dersler[0] with { OgretimElemani = "Dr. Öğr. Üyesi Mehmet KAYA" };
        o = await Onizle();
        Assert.Equal(("Ayni", "Atanacak"), (o.Dersler.Single(d => d.Kod == "3301597").Durum, o.Dersler.Single(d => d.Kod == "3301597").EkipDurumu));
        bitirme = o.Dersler.Single(d => d.Kod == "3301799");
        Assert.Equal(("Farkli", "Dr. Öğr. Üyesi Elif Yıldırım"), (bitirme.EkipDurumu, bitirme.MevcutSorumlu));
        sonuc = (await (await baskan.PostAsJsonAsync("/api/birim/bologna/canli/uygula",
            new BolognaCanliIstek("2026-2027", "Guz", Secilenler: ["3301799", "3301597"], EkipAta: true))).Content.ReadFromJsonAsync<AktarimSonucu>())!;
        Assert.Equal(1, sonuc.EkipAtanan);
        using (var db = uygulama.Veritabani())
        {
            Assert.Equal(mehmetId, db.DersEgitmenleri.Single(x => x.Ders.Kod == "3301597").KullaniciId);
            Assert.Equal(elifId, db.DersEgitmenleri.Single(x => x.Ders.Kod == "3301799").KullaniciId);
        }
    }

    [Theory]
    [InlineData("Dr. Öğr. Üyesi Züleyha YILMAZ ACAR", "zuleyha yilmaz acar")]
    [InlineData("SELAHATTİN ALAN", "selahattin alan")]
    [InlineData("Prof.Dr. Şakir Taşdemir", "sakir tasdemir")]
    [InlineData("Öğr. Gör. Dr. İlker Özkan", "ilker ozkan")]
    public void EgitmenAdi_UnvansizVeTurkceKarakterdenBagimsizKarsilastirilir(string ad, string anahtar) =>
        Assert.Equal(anahtar, EgitmenEslestirici.Anahtar(ad));

    /// <summary>Bologna Bilgi Paketi sayfalarının yapısı (ders planı satırı ve ders ayrıntısı) doğru ayrıştırılır.</summary>
    [Fact]
    public void BolognaSayfalari_Ayristirilir()
    {
        const string liste = """
            <table><tr><th>Kod</th><th>Ders Adı</th></tr>
            <tr><td class="ps-3 course-code">3301352</td>
                <td class="fw-bold"><a href="javascript:void(0)" class="course-detail-trigger" data-hash="0940f793a7">İŞLETİM SİSTEMLERİ</a></td>
                <td>SELAHATTİN ALAN</td><td class="text-center">4</td><td><span>Normal Ders (Zorunlu)</span></td><td>TÜRKÇE</td></tr>
            <tr><td class="ps-3 course-code">3301568</td>
                <td><a class="course-detail-trigger" data-hash="fbbc6ea7">VERİ MADENCİLİĞİ</a></td>
                <td>MURAT KÖKLÜ</td><td>4</td><td>Seçmeli Ders</td><td>TÜRKÇE</td></tr></table>
            """;
        var satirlar = BolognaSayfasi.ListeAyristir(liste);
        Assert.Equal(2, satirlar.Count);
        Assert.Equal(("3301352", "0940f793a7", false), (satirlar[0].Kod, satirlar[0].Anahtar, satirlar[0].Secmeli));
        Assert.True(satirlar[1].Secmeli);

        const string detay = """
            <table><tr><th>Ders Adı</th><td>İŞLETİM SİSTEMLERİ</td></tr>
              <tr><th>Dönem</th><th>Dersin Kodu</th><th>Teorik Saati / Uygulama Saati</th><th>Dersin AKTS (ECTS)</th></tr>
              <tr><td>3</td><td>3301352</td><td>3 / 1</td><td>4</td></tr></table>
            <table><thead><tr><th>NO</th><th>DERS ÖĞRENİM ÇIKTILARI</th></tr></thead>
              <tr><td>1</td><td>İşletim sisteminin temel görevlerini tanımlar &amp; listeler.</td></tr>
              <tr><td>2</td><td>Dosya sistemlerini karşılaştırır.</td></tr></table>
            <table><tr><th></th><th>DÖÇ 1</th><th>DÖÇ 2</th></tr>
              <tr><td><span>P.Ç 1</span><i title="PÇ1 metni"></i></td><td><input type="checkbox" checked onclick="return false;"></td><td><input type="checkbox"></td></tr>
              <tr><td><span>P.Ç 2</span></td><td><input type="checkbox" checked></td><td><input type="checkbox" checked></td></tr>
              <tr><td><span>P.Ç 12</span></td><td><input type="checkbox" checked></td><td><input type="checkbox"></td></tr></table>
            """;
        var d = BolognaSayfasi.DetayAyristir(detay);
        Assert.Equal((3, 3, 1, 4m), (d.Yariyil!.Value, d.Teorik!.Value, d.Uygulama!.Value, d.Akts!.Value));
        Assert.Equal(["İşletim sisteminin temel görevlerini tanımlar & listeler.", "Dosya sistemlerini karşılaştırır."], d.Ciktilar);
        Assert.Equal([1, 2, 12], d.Iliskiler[0]);
        Assert.Equal([2], d.Iliskiler[1]);

        // Sistem verisi: başlık biçimi, kredi = T + U/2, ilk ilişki 4 diğerleri 3, bölümde olmayan PÇ (12) atlanır
        var v = BolognaSayfasi.DersVerisi(satirlar[0], d, [1, 2, 3]);
        Assert.Equal(("İşletim Sistemleri", 3.5m, 3), (v.Ad, v.Kredi!.Value, v.Yariyil!.Value));
        Assert.Equal(new Dictionary<int, int> { [1] = 4, [2] = 3 }, v.Ciktilar[0].Katkilar);
        Assert.Equal("Veri Haberleşmesi ve Ağlar", BolognaSayfasi.Baslik("VERi HABERLEŞMESi VE AĞLAR"));

        // Program adresi: yalnızca Bologna sunucusu; kod biçimi denetlenir
        const string kok = "https://bolognayeni.selcuk.edu.tr";
        Assert.Equal("teknoloji_fakultesi-bilgisayar_muhendisligi", BolognaSayfasi.ProgramKodunuCoz($"{kok}/teknoloji_fakultesi-bilgisayar_muhendisligi/dersler", kok));
        Assert.Equal("teknoloji_fakultesi-bilgisayar_muhendisligi", BolognaSayfasi.ProgramKodunuCoz("Teknoloji_Fakultesi-Bilgisayar_Muhendisligi", kok));
        Assert.Null(BolognaSayfasi.ProgramKodunuCoz("https://kotu.example.com/teknoloji/dersler", kok));
        Assert.Null(BolognaSayfasi.ProgramKodunuCoz("../../etc/passwd", kok));
    }
}

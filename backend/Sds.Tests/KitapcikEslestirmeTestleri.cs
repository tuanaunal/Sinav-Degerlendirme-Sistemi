using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Degerlendirme;

namespace Sds.Tests;

/// <summary>
/// Kitapçık eşleştirme: her kitapçığın soru dosyası yüklenir, yapay zekâ soruları ve şıkları A kitapçığıyla eşler, öğretim elemanı
/// düzeltir ve cevap anahtarıyla birlikte onaylar. Testlerde Deneme sağlayıcısı (metin karşılaştırması) kullanılır.
/// </summary>
public class KitapcikEslestirmeTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string AAnahtari = "CACADACABBACCACADEECCBBAE", BAnahtari = "CBAEACECCCCADBBADABACCAEA";
    private static readonly string Ornek = OrnekKlasoru();

    private static string OrnekKlasoru()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return Path.Combine(d!.FullName, "ornek-veriler");
    }

    private static List<int?> BdenAya() => File.ReadAllLines(Path.Combine(Ornek, "_dogrulama", "vize_cevap_anahtari.txt"))
        .Where(l => l.StartsWith('B') && l.Contains('→')).Select(l => (int?)int.Parse(l.Split('→')[1].Trim()[1..])).ToList();

    private static byte[] Oku(string ad) => File.ReadAllBytes(Path.Combine(Ornek, ad));

    private static MultipartFormDataContent Dosya(byte[] b, string ad, string alan = "dosya")
    {
        var c = new ByteArrayContent(b);
        c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { c, alan, ad } };
    }

    private static SoruOnerisi Soru(int no, string metin, params string[] siklar) =>
        new(no, metin, siklar.Select((s, i) => new SecenekOnerisi(((char)('A' + i)).ToString(), s)).ToList(), "", null, false, null);

    [Fact]
    public void MetinKarsilastirmasi_SorulariVeSiklariEsler_AyniKokluSorulariSiklarlaAyirir()
    {
        List<SoruOnerisi> a =
        [
            Soru(1, "Aşağıdakilerden hangisi doğrudur?", "Bir", "İki", "Üç", "Dört", "Beş"),
            Soru(2, "Aşağıdakilerden hangisi doğrudur?", "Kırmızı", "Mavi", "Sarı", "Yeşil", "Mor"),
            Soru(3, "x < 1 ise sonuç nedir?", "0", "1", "2", "3"),
            Soru(4, "Yalnızca A kitapçığında olan soru", "p", "q", "r", "s", "t"),
        ];
        List<SoruOnerisi> b =
        [
            Soru(1, "aşağıdakilerden  hangisi doğrudur?", "Mavi", "Kırmızı", "Sarı", "Yeşil", "Mor"),
            Soru(2, "x < 1 ise sonuç nedir?", "3", "1", "2", "0"),
            Soru(3, "Aşağıdakilerden hangisi doğrudur?", "Bir", "İki", "Üç", "Dört", "Beş"),
            Soru(4, "Bambaşka bir konu", "k", "l", "m", "n", "o"),
        ];
        var (s, uyarilar) = KitapcikEslestirici.Dogrula(KitapcikEslestirici.KuralTabanli(a, b), 4);
        Assert.Equal([2, 3, 1, null], s.Select(x => x.AnaSoruNo));
        // Dört şıklı soruda E kendisiyle tamamlanır; sırası değişmeyen şıklar null
        Assert.Equal(["BACDE", "DBCAE", null, null], s.Select(x => x.SikEslemesi));
        Assert.Equal([KitapcikEslestirici.Yuksek, KitapcikEslestirici.Yuksek, KitapcikEslestirici.Yuksek, KitapcikEslestirici.Dusuk], s.Select(x => x.Guven));
        Assert.Contains(uyarilar, u => u.Contains("1 sorunun") && u.Contains("(4)"));
    }

    [Fact]
    public void Dogrulama_GecersizEslesmeyiUydurmaz_FarkliSonucuBildirir()
    {
        const string json = """
            {"eslesmeler":[
              {"soruNo":1,"metin":"S","aSoruNo":2,"siklar":[{"sik":"A","aSik":"C"},{"sik":"B","aSik":"A"},{"sik":"C","aSik":"B"},{"sik":"D","aSik":"D"},{"sik":"E","aSik":"E"}],"guven":"yuksek","not":""},
              {"soruNo":2,"metin":"S","aSoruNo":2,"siklar":[],"guven":"yuksek","not":""},
              {"soruNo":3,"metin":"S","aSoruNo":9,"siklar":[],"guven":"yuksek","not":""},
              {"soruNo":4,"metin":"S","aSoruNo":1,"siklar":[{"sik":"A","aSik":"B"},{"sik":"B","aSik":"B"}],"guven":"yuksek","not":""},
              {"soruNo":"bozuk"}, {"soruNo":7,"aSoruNo":3}
            ],"uyarilar":["Sayfa eksik"]}
            """;
        var (s, uyarilar) = KitapcikEslestirici.Dogrula(json, 5);
        Assert.Equal([2, null, null, 1, null], s.Select(x => x.AnaSoruNo));
        Assert.Equal("CABDE", s[0].SikEslemesi);
        Assert.Contains("başka bir soruyla", s[1].Not);
        Assert.Contains("sınavda yok", s[2].Not);
        Assert.Contains("belirlenemedi", s[3].Not);
        Assert.All(s.Skip(1), x => Assert.Equal(KitapcikEslestirici.Dusuk, x.Guven));
        Assert.Contains("Sayfa eksik", uyarilar);
        Assert.Throws<Sds.Api.YapayZeka.YzHatasi>(() => KitapcikEslestirici.Dogrula("bu json değil", 5));

        // Metni birebir aynı soruda yapay zekâ farklı numara verdiyse öneri değişmez, düşük güvenle işaretlenir
        var denetlenen = KitapcikEslestirici.Denetle(s, [new(1, 3, null, KitapcikEslestirici.Yuksek, null, ""), new(4, 2, null, KitapcikEslestirici.Orta, null, "")]);
        Assert.Equal((2, KitapcikEslestirici.Dusuk), (denetlenen[0].AnaSoruNo!.Value, denetlenen[0].Guven));
        Assert.Contains("A3", denetlenen[0].Not);
        Assert.Equal(s[3], denetlenen[3]);
    }

    [Fact]
    [Trait("Kabul", "K4")]
    public async Task KitapcikDosyalariylaOneri_AnahtarlaBirlikteOnaylanir()
    {
        var elif = await uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027").Id;
        var form = Dosya(Oku("Optik_3301751_Vize.txt"), "optik.txt", "optik");
        form.Add(new StringContent("CoktanSecmeli"), "format");
        form.Add(new ByteArrayContent(Oku("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx")), "sinifListeleri", "liste.xlsx");
        var id = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!.Id;
        var yol = $"/api/sinavlar/{id}/soru-dosyasi";
        Task<HttpResponseMessage> Eslestir(char kitapcik = 'B', bool onay = true) =>
            elif.PostAsJsonAsync($"{yol}/kitapcik-eslestir", new KitapcikOneriIstegi(kitapcik, 25, onay));

        // Önce iki kitapçığın dosyası ve kişisel veri onayı gerekir; A kitapçığı kendisiyle eşleştirilmez
        Assert.Contains("B kitapçığının", await (await Eslestir()).Content.ReadAsStringAsync());
        (await elif.PostAsync($"{yol}?kitapcik=B", Dosya(Oku("Vize_Sorulari_3301751_B_Kitapcigi.docx"), "B.docx"))).EnsureSuccessStatusCode();
        Assert.Contains("A kitapçığının", await (await Eslestir()).Content.ReadAsStringAsync());
        (await elif.PostAsync(yol, Dosya(Oku("Vize_Sorulari_3301751.docx"), "A.docx"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await Eslestir(onay: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Eslestir('A')).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elif.PostAsync($"{yol}?kitapcik=F", Dosya(Oku("Vize_Sorulari_3301751.docx"), "F.docx"))).StatusCode);

        // Öneri: 25 sorunun tamamı doğru sırada; her üçüncü soruda iki şık yer değiştirmiş
        var oneri = (await (await Eslestir()).Content.ReadFromJsonAsync<KitapcikOnerisi>())!;
        Assert.Equal(BdenAya(), oneri.Sorular.Select(s => s.AnaSoruNo));
        Assert.All(oneri.Sorular, s => Assert.Equal((KitapcikEslestirici.Yuksek, s.SoruNo % 3 == 0), (s.Guven, s.SikEslemesi is not null)));
        // Dosyalar kitapçık başına ayrı saklanır; öneri B dosyasıyla birlikte döner, hiçbir şey kesinleşmez
        Assert.Equal("A.docx", (await elif.GetFromJsonAsync<SoruDosyasiBilgisi>(yol))!.DosyaAdi);
        var bDosyasi = (await elif.GetFromJsonAsync<SoruDosyasiBilgisi>($"{yol}?kitapcik=B"))!;
        Assert.Equal(("B.docx", oneri.CagriId), (bDosyasi.DosyaAdi, bDosyasi.Eslestirme!.CagriId));
        Assert.False(uygulama.Veritabani().KitapcikSorulari.Any(k => k.SinavId == id));

        Task<HttpResponseMessage> Kaydet(List<int?> sira, List<string?>? siklar = null, string b = BAnahtari, List<SoruPuani>? sorular = null) =>
            elif.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, sorular ?? [],
                [new('A', AAnahtari.Select(c => c.ToString()).ToList()), new('B', b.Select(c => c == '-' ? "" : c.ToString()).ToList())],
                Eslestirme: [new('B', sira, siklar)], EslestirmeCagrilari: [oneri.CagriId]));
        var sira = oneri.Sorular.Select(s => s.AnaSoruNo).ToList();
        var siklar = oneri.Sorular.Select(s => s.SikEslemesi).ToList();

        // Eksik eşleştirme saklanır ama tamamlanmış sayılmaz; tekrar eden numara ve uyuşmayan cevap reddedilir
        var eksik = sira.ToList();
        eksik[4] = null;
        (await Kaydet(eksik, siklar)).EnsureSuccessStatusCode();
        Assert.False((await elif.GetFromJsonAsync<KitapcikEslestirmeBilgisi>($"/api/sinavlar/{id}/kitapcik-eslestirme"))!.Kaydedildi);
        eksik[3] = eksik[0];
        Assert.Contains("birden fazla soruyla", await (await Kaydet(eksik, siklar)).Content.ReadAsStringAsync());
        Assert.Contains("uyuşmuyor", await (await Kaydet(sira, siklar, "D" + BAnahtari[1..])).Content.ReadAsStringAsync());

        // Öğretim elemanı 3. sorunun şıklarını düzeltir ve anahtarla birlikte onaylar; fark işlem kaydına yazılır
        siklar[2] = null;
        (await Kaydet(sira, siklar)).EnsureSuccessStatusCode();
        var kayit = (await elif.GetFromJsonAsync<KitapcikEslestirmeBilgisi>($"/api/sinavlar/{id}/kitapcik-eslestirme"))!;
        Assert.True(kayit.Kaydedildi);
        Assert.Equal(sira, kayit.Kitapciklar.Single().AnaSoruNolari);
        Assert.Equal(siklar, kayit.Kitapciklar.Single().SikEslemeleri!);
        Assert.Contains(uygulama.Veritabani().IslemKayitlari.AsNoTracking().Where(k => k.SinavId == id).Select(k => k.Ayrinti).ToList(),
            x => x != null && x.Contains($"B kitapçığı eşleştirmesi yapay zekâ önerisinden onaylandı (çağrı #{oneri.CagriId}") && x.Contains("1 soruda"));

        // A13 iptal edilince karşılığı B1'in cevabı boş bırakılabilir
        Assert.Equal(HttpStatusCode.BadRequest, (await Kaydet(sira, siklar, "-" + BAnahtari[1..])).StatusCode);
        (await Kaydet(sira, siklar, "-" + BAnahtari[1..], Enumerable.Range(1, 25).Select(no => new SoruPuani(no, 4, no == 13)).ToList())).EnsureSuccessStatusCode();

        // Eşleştirme göndermeyen eski kayıt mevcut eşleştirmeyi korur
        (await elif.PutAsJsonAsync($"/api/sinavlar/{id}/cevap-anahtari", new CevapAnahtariKaydi(25, 100, 2, true, false, [],
            [new('A', AAnahtari.Select(c => c.ToString()).ToList()), new('B', BAnahtari.Select(c => c.ToString()).ToList())]))).EnsureSuccessStatusCode();
        Assert.True((await elif.GetFromJsonAsync<KitapcikEslestirmeBilgisi>($"/api/sinavlar/{id}/kitapcik-eslestirme"))!.Kaydedildi);

        // A dosyası değişince B'nin önerisi geçersizleşir; kitapçık dosyaları ayrı silinir
        (await elif.PostAsync(yol, Dosya(Oku("Vize_Sorulari_3301751.docx"), "A2.docx"))).EnsureSuccessStatusCode();
        Assert.Null((await elif.GetFromJsonAsync<SoruDosyasiBilgisi>($"{yol}?kitapcik=B"))!.Eslestirme);
        Assert.Equal(HttpStatusCode.NoContent, (await elif.DeleteAsync($"{yol}?kitapcik=B")).StatusCode);
        Assert.Equal("A2.docx", (await elif.GetFromJsonAsync<SoruDosyasiBilgisi>(yol))!.DosyaAdi);
    }
}

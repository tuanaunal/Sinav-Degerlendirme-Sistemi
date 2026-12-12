using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Domain;

namespace Sds.Tests;

/// <summary>İşlem kayıtları (audit log): neyin kaydedildiği, neyin kaydedilmediği ve kayıtların değiştirilemezliği.</summary>
public class IslemKaydiTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private const string Liste = "/api/yonetim/islem-kayitlari";
    private static readonly string Ornek = Path.Combine(KokKlasor(), "ornek-veriler");

    private static string KokKlasor()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
        return d!.FullName;
    }

    private Task<HttpClient> Admin() => uygulama.GirisYapmisIstemciAsync("admin@selcuk.edu.tr", "admin10001*");
    private Task<HttpClient> Dekanlik() => uygulama.GirisYapmisIstemciAsync(Sds.Api.Data.BaslangicVerisi.DemoDekanlik, "dekanlik.teknoloji10002*");
    private Task<HttpClient> Baskan() => uygulama.GirisYapmisIstemciAsync(Sds.Api.Data.BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
    private Task<HttpClient> Elif() => uygulama.GirisYapmisIstemciAsync("elif.yildirim@selcuk.edu.tr", "elif.yildirim20417*");
    private Task<HttpClient> Mehmet() => uygulama.GirisYapmisIstemciAsync("mehmet.kaya@selcuk.edu.tr", "mehmet.kaya20533*");

    private List<IslemKaydi> Kayitlar() => uygulama.Veritabani().IslemKayitlari.AsNoTracking().OrderBy(k => k.Id).ToList();

    [Fact]
    public async Task Giris_BasariliVeBasarisizDenemelerKaydedilir_SifreYazilmaz()
    {
        var istemci = uygulama.CreateClient();
        await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("mehmet.kaya@selcuk.edu.tr", "YanlisSifre123"));
        await istemci.PostAsJsonAsync("/api/auth/giris", new GirisIstegi("olmayan@selcuk.edu.tr", "Deneme123"));
        await Mehmet();

        var kayitlar = Kayitlar();
        var hatali = kayitlar.Last(k => k.Islem == "Başarısız giriş denemesi" && k.Hedef == "mehmet.kaya@selcuk.edu.tr");
        Assert.Equal((false, "Hatalı şifre", "Dr. Öğr. Üyesi Mehmet Kaya"), (hatali.Basarili, hatali.Ayrinti, hatali.KullaniciAdi));
        var bilinmeyen = kayitlar.Last(k => k.Hedef == "olmayan@selcuk.edu.tr");
        Assert.Equal((false, (int?)null), (bilinmeyen.Basarili, bilinmeyen.KullaniciId));
        Assert.Contains(kayitlar, k => k.Islem == "Giriş yapıldı" && k.KullaniciAdi == "Dr. Öğr. Üyesi Mehmet Kaya" && k.Basarili);

        // Girilen şifreler hiçbir kayıtta geçmez
        Assert.DoesNotContain(kayitlar, k => $"{k.Hedef} {k.Ayrinti}".Contains("YanlisSifre123") || $"{k.Hedef} {k.Ayrinti}".Contains("Deneme123"));
    }

    [Fact]
    public async Task KullaniciIslemleri_AyrintiylaKaydedilir_GeciciSifreYazilmaz_HataliIstekKaydedilmez()
    {
        var baskan = await Baskan();
        var once = Kayitlar().Count;

        // Hatalı istek (geçersiz e-posta) kayıt üretmez
        await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar", new KullaniciKaydi("Dr.", "Kayit", "Deneme", "gecersiz", "51001"));
        Assert.Equal(once, Kayitlar().Count);

        var yanit = await baskan.PostAsJsonAsync("/api/yonetim/kullanicilar", new KullaniciKaydi("Dr.", "Kayit", "Deneme", "kayit.deneme@selcuk.edu.tr", "51001"));
        var eklendi = (await yanit.Content.ReadFromJsonAsync<KullaniciEklendi>())!;
        var kayit = Kayitlar().Last();
        Assert.Equal((IslemKategorisi.Kullanici, "Kullanıcı eklendi", "Dr. Kayit Deneme", "Prof. Dr. Ahmet Arslan"),
            (kayit.Kategori, kayit.Islem, kayit.Hedef, kayit.KullaniciAdi));
        Assert.Contains("Rol: Öğretim Elemanı", kayit.Ayrinti);
        Assert.DoesNotContain(Kayitlar(), k => (k.Ayrinti ?? "").Contains(eklendi.GeciciSifre));

        // Güncellemede yalnızca değişen alanlar "önce → sonra" yazılır
        await baskan.PutAsJsonAsync($"/api/yonetim/kullanicilar/{eklendi.Kullanici.Id}",
            new KullaniciGuncelleme("Dr.", "Kayit", "Deneme", "51002", false));
        var guncelleme = Kayitlar().Last();
        Assert.Equal("Kullanıcı güncellendi", guncelleme.Islem);
        Assert.Equal("Personel no: 51001 → 51002; Aktif: Evet → Hayır", guncelleme.Ayrinti);
        Assert.Equal(("Personel no: 51001; Aktif: Evet", "Personel no: 51002; Aktif: Hayır"), (guncelleme.Onceki, guncelleme.Yeni));
    }

    [Fact]
    public async Task SinavIslemleri_DersVeSinavlaKaydedilir_SilinenSinavinAdiKalir()
    {
        var elif = await Elif();
        var dersId = uygulama.Veritabani().Dersler.Single(d => d.Kod == "3301104" && d.AkademikYil == "2026-2027").Id;

        ByteArrayContent Dosya(string ad)
        {
            var c = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Ornek, ad)));
            c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return c;
        }
        var form = new MultipartFormDataContent { { new StringContent("CoktanSecmeli"), "format" } };
        form.Add(Dosya("Optik_3301751_Vize.txt"), "optik", "optik.txt");
        form.Add(Dosya("OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var sinav = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!;

        // Sınav işlemden sonra oluştuğu halde kayıtta ders ve sınav bilgisi var
        var yukleme = Kayitlar().Last(k => k.Islem == "Sınav dosyaları yüklendi");
        Assert.Equal((dersId, (int?)sinav.Id, "3301104 Ayrık Matematik / Ara Sınav (Vize)"), (yukleme.DersId!.Value, yukleme.SinavId, yukleme.Hedef));

        Assert.Equal(HttpStatusCode.OK, (await elif.DeleteAsync($"/api/sinavlar/{sinav.Id}")).StatusCode);
        var silme = Kayitlar().Last();
        Assert.Equal(("Sınav çöp kutusuna taşındı", "3301104 Ayrık Matematik / Ara Sınav (Vize)", (int?)sinav.Id), (silme.Islem, silme.Hedef, silme.SinavId));

        // Ders filtresiyle listelenir
        Assert.Empty((await (await Admin()).GetFromJsonAsync<IslemKaydiSayfasi>($"{Liste}?dersId={dersId}"))!.Kayitlar); // bilgi işlem ders kaydı görmez
        var sayfa = await (await Dekanlik()).GetFromJsonAsync<IslemKaydiSayfasi>($"{Liste}?dersId={dersId}");
        Assert.Equal(["Sınav çöp kutusuna taşındı", "Sınav dosyaları yüklendi"], sayfa!.Kayitlar.Take(2).Select(k => k.Islem));
    }

    [Fact]
    public async Task IslemGecmisi_HiyerarsiyeGoreGorulur_OncekiVeYeniDegerlerAyriTutulur()
    {
        const string Gecmis = "/api/islem-gecmisi";
        var elif = await Elif();
        var db = uygulama.Veritabani();
        var elifId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id;
        var mehmetId = db.Kullanicilar.Single(k => k.Eposta == "mehmet.kaya@selcuk.edu.tr").Id;
        var dersId = db.Dersler.Single(d => d.Kod == "3301104" && d.AkademikYil == "2026-2027").Id;
        const int digerDers = 987_654; // başka bölümün dersi: kapsamdaki derslerin hiçbiri değil

        // Sorumlu Elif, Mehmet'i yardımcı yapar: kayıt önceki ve yeni yardımcı listesini ayrı tutar
        Assert.Equal(HttpStatusCode.OK, (await elif.PutAsJsonAsync($"/api/dersler/{dersId}/yardimcilar", new YardimciAtama([mehmetId]))).StatusCode);
        var atama = Kayitlar().Last();
        Assert.Equal(("Ders yardımcıları değiştirildi", "Yardımcı yok", "Dr. Öğr. Üyesi Mehmet Kaya"), (atama.Islem, atama.Onceki, atama.Yeni));

        // Yardımcının dersteki işlemi, yardımcının oturum kaydı ve başka bölümdeki bir ders işlemi
        var yaz = uygulama.Veritabani();
        yaz.IslemKayitlari.AddRange(
            new IslemKaydi { KullaniciId = mehmetId, KullaniciAdi = "Dr. Öğr. Üyesi Mehmet Kaya", Kategori = IslemKategorisi.Not, Islem = "Hiyerarsi yardimci notu", DersId = dersId, IpAdresi = "10.0.0.7", Onceki = "40", Yeni = "45" },
            new IslemKaydi { KullaniciId = mehmetId, KullaniciAdi = "Dr. Öğr. Üyesi Mehmet Kaya", Kategori = IslemKategorisi.Oturum, Islem = "Hiyerarsi yardimci girisi", IpAdresi = "10.0.0.7" },
            new IslemKaydi { KullaniciId = null, KullaniciAdi = "Başka bölüm", Kategori = IslemKategorisi.Ders, Islem = "Hiyerarsi diger bolum", DersId = digerDers });
        await yaz.SaveChangesAsync();

        async Task<List<IslemKaydiSatiri>> Gor(HttpClient c) =>
            (await c.GetFromJsonAsync<IslemKaydiSayfasi>($"{Gecmis}?arama=Hiyerarsi"))!.Kayitlar;

        // Sorumlu: yardımcının dersteki işlemini görür (IP gizli), oturum kaydını ve başka bölümü görmez
        var elifGorur = await Gor(elif);
        var not = Assert.Single(elifGorur);
        Assert.Equal(("Hiyerarsi yardimci notu", (string?)null, "40", "45"), (not.Islem, not.IpAdresi, not.Onceki, not.Yeni));

        // Yardımcı: kendi işlemlerini (IP dahil) görür; sorumlunun yardımcı ataması gibi işlemleri görmez
        var mehmet = await Mehmet();
        var mehmetGorur = await Gor(mehmet);
        Assert.Equal(["Hiyerarsi yardimci girisi", "Hiyerarsi yardimci notu"], mehmetGorur.Select(k => k.Islem).Order());
        Assert.All(mehmetGorur, k => Assert.Equal("10.0.0.7", k.IpAdresi));
        var mehmetTumu = (await mehmet.GetFromJsonAsync<IslemKaydiSayfasi>($"{Gecmis}?dersId={dersId}"))!;
        Assert.DoesNotContain(mehmetTumu.Kayitlar, k => k.KullaniciId == elifId);

        // Bölüm başkanı: bölümün dersindeki işlemi görür, oturum kaydını ve başka bölümün dersini görmez
        var baskan = await uygulama.GirisYapmisIstemciAsync(Sds.Api.Data.BaslangicVerisi.DemoBolumBaskani, "ahmet.arslan20101*");
        var baskanSayfa = (await baskan.GetFromJsonAsync<IslemKaydiSayfasi>($"{Gecmis}?arama=Hiyerarsi"))!;
        Assert.Equal(["Hiyerarsi yardimci notu"], baskanSayfa.Kayitlar.Select(k => k.Islem));
        Assert.Contains("derslerindeki ve hesaplarındaki", baskanSayfa.Kapsam);
        Assert.Contains(atama.Id, (await baskan.GetFromJsonAsync<IslemKaydiSayfasi>($"{Gecmis}?dersId={dersId}&sadeceDegisiklik=true"))!.Kayitlar.Select(k => k.Id));

        // Yalnızca değişiklikler filtresi ve Excel
        var degisiklikler = (await elif.GetFromJsonAsync<IslemKaydiSayfasi>($"{Gecmis}?sadeceDegisiklik=true"))!.Kayitlar;
        Assert.NotEmpty(degisiklikler);
        Assert.All(degisiklikler, k => Assert.True(k.Onceki is not null || k.Yeni is not null));
        var excel = await elif.GetAsync($"{Gecmis}/excel");
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.Content.Headers.ContentType!.MediaType);

        // Admin hesabı (öğretim elemanı rolü yok) bu ekranı kullanmaz; Sistem Yönetimi'ndeki listeyi kullanır
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Admin()).GetAsync(Gecmis)).StatusCode);

        await elif.PutAsJsonAsync($"/api/dersler/{dersId}/yardimcilar", new YardimciAtama([]));
    }

    [Fact]
    public async Task Liste_YoneticiyeAcik_FiltrelerVeExcelCalisir()
    {
        await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new GirisIstegi("admin@selcuk.edu.tr", "yanlis"));
        var admin = await Admin();

        Assert.Equal(HttpStatusCode.Forbidden, (await (await Mehmet()).GetAsync(Liste)).StatusCode);

        var basarisiz = await admin.GetFromJsonAsync<IslemKaydiSayfasi>($"{Liste}?kategori=Oturum&basarisiz=true");
        Assert.NotEmpty(basarisiz!.Kayitlar);
        Assert.All(basarisiz.Kayitlar, k => Assert.Equal(("Oturum", false), (k.Kategori, k.Basarili)));

        var arama = await admin.GetFromJsonAsync<IslemKaydiSayfasi>($"{Liste}?arama=giriş yapıldı");
        Assert.All(arama!.Kayitlar, k => Assert.Equal("Giriş yapıldı", k.Islem));

        var excel = await admin.GetAsync($"{Liste}/excel?kategori=Oturum");
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Kayitlar_DegistirilemezVeSilinemez()
    {
        await Mehmet(); // en az bir kayıt oluşsun
        using var db = uygulama.Veritabani();
        var kayit = db.IslemKayitlari.First();

        kayit.Islem = "değiştirildi";
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.Entry(kayit).State = EntityState.Deleted;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData("25 soru, 25 cevap önerildi; model gemini-3.6-flash, çağrı #3", "25 soru, 25 cevap önerildi")]
    [InlineData("Anahtar yapay zekâ önerisinden aktarıldı (çağrı #1, model gemini-3.6-flash); 0 soru değiştirildi", "Anahtar otomatik öneriden aktarıldı; 0 soru değiştirildi")]
    [InlineData("Cevap anahtarı yapay zekâ ile ayrıştırıldı", "Cevap anahtarı otomatik olarak ayrıştırıldı")]
    [InlineData("kaydeden: sorumlu; yapay zekâ taslağından (gemini-3.6-flash, çağrı #4)", "kaydeden: sorumlu; otomatik taslaktan")]
    [InlineData("Vize %40, Final %60", "Vize %40, Final %60")]
    [InlineData(null, null)]
    public void BelgeMetni_YapayZekaVeModelBilgisiniCikarir(string? kayit, string? belge) =>
        Assert.Equal(belge, IslemKayitlariController.BelgeMetni(kayit));

    [Fact]
    public async Task IndirilenKayitlarda_ModelAdiGecmez_EkrandaDurur()
    {
        var elif = await Elif();
        using (var db = uygulama.Veritabani())
        {
            db.IslemKayitlari.Add(new IslemKaydi { KullaniciId = db.Kullanicilar.Single(k => k.Eposta == "elif.yildirim@selcuk.edu.tr").Id, KullaniciAdi = "Elif",
                Kategori = IslemKategorisi.Sinav, Islem = "Belge denemesi yapay zekâ ile", Ayrinti = "3 öneri; model gemini-test, çağrı #9" });
            await db.SaveChangesAsync();
        }
        var ekran = await elif.GetStringAsync("/api/islem-gecmisi?arama=Belge%20denemesi");
        Assert.Contains("gemini-test", ekran);
        foreach (var yol in new[] { "excel?", "rapor?bicim=excel&", "rapor?bicim=word&" })
        {
            using var zip = new System.IO.Compression.ZipArchive(await elif.GetStreamAsync($"/api/islem-gecmisi/{yol}arama=Belge%20denemesi"));
            var metin = string.Concat(zip.Entries.Where(e => e.Name.EndsWith(".xml")).Select(e => new StreamReader(e.Open()).ReadToEnd()));
            Assert.Contains("3 öneri", metin);
            Assert.DoesNotContain("gemini", metin);
            Assert.DoesNotContain("yapay zekâ", metin);
        }
    }
}

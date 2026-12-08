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
        var admin = await Admin();
        var once = Kayitlar().Count;

        // Hatalı istek (geçersiz e-posta) kayıt üretmez
        await admin.PostAsJsonAsync("/api/yonetim/kullanicilar", new KullaniciKaydi("Dr.", "Kayit", "Deneme", "gecersiz", "51001", false));
        Assert.Equal(once, Kayitlar().Count);

        var yanit = await admin.PostAsJsonAsync("/api/yonetim/kullanicilar", new KullaniciKaydi("Dr.", "Kayit", "Deneme", "kayit.deneme@selcuk.edu.tr", "51001", false));
        var eklendi = (await yanit.Content.ReadFromJsonAsync<KullaniciEklendi>())!;
        var kayit = Kayitlar().Last();
        Assert.Equal((IslemKategorisi.Kullanici, "Kullanıcı eklendi", "Dr. Kayit Deneme", "Sistem Yöneticisi"),
            (kayit.Kategori, kayit.Islem, kayit.Hedef, kayit.KullaniciAdi));
        Assert.Contains("Rol: Öğretim Elemanı", kayit.Ayrinti);
        Assert.DoesNotContain(Kayitlar(), k => (k.Ayrinti ?? "").Contains(eklendi.GeciciSifre));

        // Güncellemede yalnızca değişen alanlar "önce → sonra" yazılır
        await admin.PutAsJsonAsync($"/api/yonetim/kullanicilar/{eklendi.Kullanici.Id}",
            new KullaniciGuncelleme("Dr.", "Kayit", "Deneme", "51002", false, false));
        var guncelleme = Kayitlar().Last();
        Assert.Equal("Kullanıcı güncellendi", guncelleme.Islem);
        Assert.Equal("Personel no: 51001 → 51002; Aktif: Evet → Hayır", guncelleme.Ayrinti);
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
        form.Add(Dosya("Optik_3304701_Vize.txt"), "optik", "optik.txt");
        form.Add(Dosya("OBIS_Sinif_Listesi_3304701_2026-2027_Guz.xlsx"), "sinifListeleri", "liste.xlsx");
        var sinav = (await (await elif.PostAsync($"/api/dersler/{dersId}/sinavlar/vize/dosyalar", form)).Content.ReadFromJsonAsync<SinavBilgisi>())!;

        // Sınav işlemden sonra oluştuğu halde kayıtta ders ve sınav bilgisi var
        var yukleme = Kayitlar().Last(k => k.Islem == "Sınav dosyaları yüklendi");
        Assert.Equal((dersId, (int?)sinav.Id, "3301104 Ayrık Matematik / Ara Sınav (Vize)"), (yukleme.DersId!.Value, yukleme.SinavId, yukleme.Hedef));

        Assert.Equal(HttpStatusCode.OK, (await elif.DeleteAsync($"/api/sinavlar/{sinav.Id}")).StatusCode);
        var silme = Kayitlar().Last();
        Assert.Equal(("Sınav çöp kutusuna taşındı", "3301104 Ayrık Matematik / Ara Sınav (Vize)", (int?)sinav.Id), (silme.Islem, silme.Hedef, silme.SinavId));

        // Ders filtresiyle listelenir
        var sayfa = await (await Admin()).GetFromJsonAsync<IslemKaydiSayfasi>($"{Liste}?dersId={dersId}");
        Assert.Equal(["Sınav çöp kutusuna taşındı", "Sınav dosyaları yüklendi"], sayfa!.Kayitlar.Take(2).Select(k => k.Islem));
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
}

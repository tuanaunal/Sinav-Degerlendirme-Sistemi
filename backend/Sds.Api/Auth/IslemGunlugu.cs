using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>İşlemin hangi kayda ait olduğu: rota değerlerinden çözülür.</summary>
public enum IslemHedefi
{
    Yok,
    /// <summary>Rotadaki "id" bir sınavdır</summary>
    Sinav,
    /// <summary>Rotadaki "id" veya "dersId" bir derstir</summary>
    Ders,
    /// <summary>Rotada "dersId" ve sınav türü ("tur") vardır; sınav işlemden sonra oluşabilir</summary>
    DersSinavi,
}

/// <summary>
/// Bu uç nokta başarıyla tamamlanınca işlem kaydı yazılır. Ayrıntı ve hedef adı, işlemin içinden
/// <see cref="IslemGunluguUzantilari.IslemAyrintisi"/> ve <see cref="IslemGunluguUzantilari.IslemHedefAdi"/> ile verilebilir.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class IslemAttribute(IslemKategorisi kategori, string islem, IslemHedefi hedef = IslemHedefi.Yok) : Attribute
{
    public IslemKategorisi Kategori { get; } = kategori;
    public string Islem { get; } = islem;
    public IslemHedefi Hedef { get; } = hedef;
}

public static class IslemGunluguUzantilari
{
    private const string AyrintiAnahtari = "islem.ayrinti";
    private const string HedefAnahtari = "islem.hedef";
    private const string IslemAnahtari = "islem.ad";
    private const string DersAnahtari = "islem.ders";
    private const string OncekiAnahtari = "islem.onceki";
    private const string YeniAnahtari = "islem.yeni";

    /// <summary>İşlemin kendisinin oluşturduğu dersi kayda bağlar (ör. yeni ders: işlemden önce ders numarası yoktur).</summary>
    public static void IslemDersi(this HttpContext c, int dersId) => c.Items[DersAnahtari] = dersId;
    public static int? DersAl(this HttpContext c) => c.Items[DersAnahtari] as int?;

    /// <summary>Kayda eklenecek ayrıntı (ör. "45 → 60").</summary>
    public static void IslemAyrintisi(this HttpContext c, string? ayrinti) => c.Items[AyrintiAnahtari] = ayrinti;
    /// <summary>Mevcut ayrıntıya "; " ile ekler.</summary>
    public static void IslemAyrintisiEkle(this HttpContext c, string ek) =>
        c.Items[AyrintiAnahtari] = c.Items[AyrintiAnahtari] is string s && s.Length > 0 ? $"{s}; {ek}" : ek;
    /// <summary>Hedefin adı (ör. eklenen kullanıcının adı); verilmezse ders/sınav adından üretilir.</summary>
    public static void IslemHedefAdi(this HttpContext c, string? hedef) => c.Items[HedefAnahtari] = hedef;
    /// <summary>İşlem adını bu istek için değiştirir (ör. "Eşleşme kaldırıldı" yerine "Eşleşme geri alındı").</summary>
    public static void IslemAdi(this HttpContext c, string islem) => c.Items[IslemAnahtari] = islem;

    /// <summary>
    /// Değişikliğin önceki ve yeni değerleri; kayıtta ayrı alanlarda tutulur ve ekranda yan yana gösterilir.
    /// İkisi aynıysa (değişiklik yoksa) yazılmaz.
    /// </summary>
    public static void IslemDegisimi(this HttpContext c, string? onceki, string? yeni)
    {
        if (onceki == yeni) return;
        c.Items[OncekiAnahtari] = onceki;
        c.Items[YeniAnahtari] = yeni;
    }

    internal static string? Al(this HttpContext c, string anahtar) => c.Items.TryGetValue(anahtar, out var v) ? v as string : null;
    internal static string? Ayrinti(this HttpContext c) => c.Al(AyrintiAnahtari);
    internal static string? HedefAdi(this HttpContext c) => c.Al(HedefAnahtari);
    internal static string? IslemAdiAl(this HttpContext c) => c.Al(IslemAnahtari);
    internal static (string? Onceki, string? Yeni) Degisim(this HttpContext c) => (c.Al(OncekiAnahtari), c.Al(YeniAnahtari));
}

/// <summary>İşlem kaydını yazan servis. Filtre ve giriş gibi özel durumlar bunu kullanır.</summary>
public class IslemGunlugu(SdsDbContext db, IHttpContextAccessor erisim)
{
    public async Task YazAsync(IslemKategorisi kategori, string islem, string? hedef = null, string? ayrinti = null,
        int? dersId = null, int? sinavId = null, bool basarili = true, Kullanici? kullanici = null, string? onceki = null, string? yeni = null)
    {
        var http = erisim.HttpContext;
        if (kullanici is null && http?.User.Identity?.IsAuthenticated == true)
            kullanici = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == http.User.KullaniciId());

        // Belge ekranda önizlendiğinde de kayıt yazılır; indirmeden ayırt edilir
        if (http?.Request.Method == HttpMethods.Get && http.Request.Query["onizleme"] == "true") islem = islem.Replace("indirildi", "önizlendi");

        db.IslemKayitlari.Add(new IslemKaydi
        {
            KullaniciId = kullanici?.Id,
            KullaniciAdi = kullanici?.TamAd ?? "(oturum açılmamış)",
            Kategori = kategori,
            Islem = Kisalt(islem, 200)!,
            Hedef = Kisalt(hedef, 300),
            Ayrinti = Kisalt(ayrinti, 2000),
            Onceki = Kisalt(onceki, 2000),
            Yeni = Kisalt(yeni, 2000),
            DersId = dersId,
            SinavId = sinavId,
            Basarili = basarili,
            IpAdresi = http?.Connection.RemoteIpAddress?.ToString(),
        });
        await db.SaveChangesAsync();
    }

    private static string? Kisalt(string? s, int n) => s is null || s.Length <= n ? s : s[..(n - 1)] + "…";
}

/// <summary>
/// [Islem] ile işaretli uç noktalar başarıyla (2xx) tamamlanınca kaydı yazar. Ders/sınav bilgisi işlemden ÖNCE çözülür,
/// böylece silinen dersin veya sınavın adı da kayda geçer.
/// </summary>
public class IslemKaydiFiltresi(SdsDbContext db, IslemGunlugu gunluk) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext baglam, ActionExecutionDelegate devam)
    {
        var etiket = (baglam.ActionDescriptor as ControllerActionDescriptor)?.MethodInfo
            .GetCustomAttributes(typeof(IslemAttribute), false).FirstOrDefault() as IslemAttribute;
        if (etiket is null)
        {
            await devam();
            return;
        }

        var (dersId, sinavId, hedef) = await HedefiCoz(baglam, etiket.Hedef);
        var sonuc = await devam();

        var durum = sonuc.HttpContext.Response.StatusCode;
        if (sonuc.Exception is not null && !sonuc.ExceptionHandled) return;
        if (sonuc.Result is Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult { StatusCode: { } kod }) durum = kod;
        if (durum >= 400) return;

        if (etiket.Hedef == IslemHedefi.DersSinavi && sinavId is null)
            (dersId, sinavId, hedef) = await HedefiCoz(baglam, etiket.Hedef);
        dersId ??= baglam.HttpContext.DersAl();

        var http = baglam.HttpContext;
        var (onceki, yeni) = http.Degisim();
        await gunluk.YazAsync(etiket.Kategori, http.IslemAdiAl() ?? etiket.Islem, http.HedefAdi() ?? hedef, http.Ayrinti(), dersId, sinavId,
            onceki: onceki, yeni: yeni);
    }

    private async Task<(int? DersId, int? SinavId, string? Hedef)> HedefiCoz(ActionExecutingContext b, IslemHedefi hedef)
    {
        int? Deger(string ad) => b.RouteData.Values.TryGetValue(ad, out var v) && int.TryParse(v?.ToString(), out var i) ? i : null;

        switch (hedef)
        {
            case IslemHedefi.Sinav when Deger("id") is { } sid:
                var s = await db.Sinavlar.AsNoTracking().Include(x => x.Ders).FirstOrDefaultAsync(x => x.Id == sid);
                return s is null ? (null, sid, null) : (s.DersId, s.Id, $"{s.Ders.Kod} {s.Ders.Ad} / {SinavAnahtari.Ad(s)}");
            case IslemHedefi.Ders when (Deger("dersId") ?? Deger("id")) is { } did:
                var d = await db.Dersler.AsNoTracking().FirstOrDefaultAsync(x => x.Id == did);
                return d is null ? (did, null, null) : (d.Id, null, $"{d.Kod} {d.Ad} ({d.AkademikYil})");
            case IslemHedefi.DersSinavi when Deger("dersId") is { } dsid:
                var ders = await db.Dersler.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dsid);
                var turMetni = b.RouteData.Values.TryGetValue("tur", out var t) ? t?.ToString() : null;
                if (ders is null || SinavAnahtari.Coz(turMetni) is not { } anahtar) return (dsid, null, null);
                var sinav = anahtar.BilesenId is { } bid
                    ? await db.Sinavlar.AsNoTracking().FirstOrDefaultAsync(x => x.DersId == dsid && x.BilesenId == bid)
                    : await db.Sinavlar.AsNoTracking().FirstOrDefaultAsync(x => x.DersId == dsid && x.Tur == anahtar.Tur && x.BilesenId == null);
                var sinavAdi = sinav is not null ? SinavAnahtari.Ad(sinav)
                    : anahtar.BilesenId is { } b2 ? (await db.DegerlendirmeBilesenleri.AsNoTracking().Where(x => x.Id == b2).Select(x => x.Ad).FirstOrDefaultAsync()) ?? "Bileşen sınavı"
                    : SinavAnahtari.Ad(anahtar.Tur);
                return (ders.Id, sinav?.Id, $"{ders.Kod} {ders.Ad} / {sinavAdi}");
            default:
                return (null, null, null);
        }
    }
}

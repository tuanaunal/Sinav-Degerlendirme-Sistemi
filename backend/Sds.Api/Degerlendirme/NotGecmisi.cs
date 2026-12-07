using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Not değişikliği geçmişine kayıt yazan yardımcı. Kayıtlar çağıranın SaveChanges'i ile birlikte kaydedilir.</summary>
public class NotGecmisi
{
    public const int GerekceEnAz = 5;
    public const int GerekceEnCok = 500;

    private readonly SdsDbContext db;
    private readonly int? kullaniciId;
    private readonly string kullaniciAdi;
    private readonly int dersId;
    private readonly int? sinavId;
    private readonly int? bilesenId;
    private readonly string kapsam;
    private readonly string gerekce;

    private NotGecmisi(SdsDbContext db, int? kullaniciId, string kullaniciAdi, int dersId, int? sinavId, int? bilesenId, string kapsam, string gerekce)
    {
        this.db = db;
        this.kullaniciId = kullaniciId;
        this.kullaniciAdi = kullaniciAdi;
        this.dersId = dersId;
        this.sinavId = sinavId;
        this.bilesenId = bilesenId;
        this.kapsam = kapsam;
        this.gerekce = gerekce;
    }

    /// <summary>Gerekçe boşsa veya çok kısa/uzunsa hata mesajı; geçerliyse null.</summary>
    public static string? GerekceHatasi(string? gerekce)
    {
        var g = gerekce?.Trim() ?? "";
        if (g.Length < GerekceEnAz) return $"Not değişikliği için gerekçe yazın (en az {GerekceEnAz} karakter).";
        if (g.Length > GerekceEnCok) return $"Gerekçe en fazla {GerekceEnCok} karakter olabilir.";
        return null;
    }

    public static async Task<NotGecmisi> SinavIcinAsync(SdsDbContext db, ClaimsPrincipal kullanici, Sinav sinav, string gerekce) =>
        await OlusturAsync(db, kullanici, sinav.DersId, sinav.Id, null, SinavTuruAdi(sinav.Tur), gerekce);

    public static async Task<NotGecmisi> BilesenIcinAsync(SdsDbContext db, ClaimsPrincipal kullanici, DegerlendirmeBileseni bilesen, string gerekce) =>
        await OlusturAsync(db, kullanici, bilesen.DersId, null, bilesen.Id, bilesen.Ad, gerekce);

    private static async Task<NotGecmisi> OlusturAsync(SdsDbContext db, ClaimsPrincipal kullanici, int dersId, int? sinavId, int? bilesenId, string kapsam, string gerekce)
    {
        var id = kullanici.KullaniciId();
        var ad = await db.Kullanicilar.AsNoTracking().Where(k => k.Id == id).Select(k => new { k.Unvan, k.Ad, k.Soyad }).FirstOrDefaultAsync();
        var tamAd = ad is null ? "(bilinmiyor)" : string.Join(' ', new[] { ad.Unvan, ad.Ad, ad.Soyad }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return new NotGecmisi(db, ad is null ? null : id, tamAd, dersId, sinavId, bilesenId, kapsam, gerekce.Trim());
    }

    /// <summary>Not gerçekten değiştiyse geçmişe ekler (eski ve yeni aynıysa yazmaz).</summary>
    public void Ekle(Ogrenci ogrenci, NotDegisiklikTuru tur, decimal? eski, decimal? yeni) => Ekle(ogrenci, tur, eski, yeni, null);

    /// <summary>Kapsama ek bilgiyle (ör. "S3") geçmişe ekler.</summary>
    public void Ekle(Ogrenci ogrenci, NotDegisiklikTuru tur, decimal? eski, decimal? yeni, string? kapsamEki)
    {
        if (eski == yeni) return;
        var k = kapsamEki is null ? kapsam : $"{kapsam} {kapsamEki}";
        if (k.Length > 60) k = k[..60];
        db.NotDegisiklikleri.Add(new NotDegisikligi
        {
            DersId = dersId,
            SinavId = sinavId,
            BilesenId = bilesenId,
            Kapsam = k,
            OgrenciId = ogrenci.Id,
            OgrenciNo = ogrenci.OgrenciNo,
            AdSoyad = ogrenci.AdSoyad,
            Tur = tur,
            EskiPuan = eski,
            YeniPuan = yeni,
            Gerekce = gerekce,
            KullaniciId = kullaniciId,
            KullaniciAdi = kullaniciAdi,
        });
    }

    public static string SinavTuruAdi(SinavTuru tur) => tur switch
    {
        SinavTuru.Vize => "Vize",
        SinavTuru.Final => "Final",
        _ => "Bütünleme",
    };
}

namespace Sds.Api.Auth;

public class JwtAyarlari
{
    public string Anahtar { get; set; } = "";
    public string Yayinci { get; set; } = "Sds.Api";
    public string Hedef { get; set; } = "Sds.Frontend";
    public int SureDakika { get; set; } = 480;
}

/// <summary>JWT içine yazılan özel claim adları ve yetki politikaları.</summary>
public static class Yetki
{
    public const string ClaimYonetici = "yonetici";
    public const string ClaimSifreDegistirmeli = "sifre_degistirmeli";

    /// <summary>Giriş yapmış ve şifresini değiştirmiş kullanıcı (varsayılan politika)</summary>
    public const string Aktif = "Aktif";
    /// <summary>Sadece giriş yapmış olmak yeterli (şifre değiştirme ekranı için)</summary>
    public const string GirisYapmis = "GirisYapmis";
    /// <summary>Admin veya yönetici yetkisi verilmiş öğretim üyesi</summary>
    public const string Yonetici = "Yonetici";
    /// <summary>Ders veren öğretim elemanı (bölüm başkanı da ders verir): ders açar, sınav girer</summary>
    public const string OgretimUyesi = "OgretimUyesi";
    /// <summary>Sınav sonuçlarını görebilenler: öğretim elemanı, bölüm başkanı, dekanlık (erişim ayrıca derse göre denetlenir)</summary>
    public const string Okuyucu = "Okuyucu";
    /// <summary>Birim panosu: bölüm başkanı ve dekanlık</summary>
    public const string Birim = "Birim";
    /// <summary>Hesap ve şifre yönetimi: yönetici (tüm hesaplar), dekanlık (kendi fakültesi) veya bölüm başkanı (kendi bölümü)</summary>
    public const string HesapYonetimi = "HesapYonetimi";
    /// <summary>
    /// Dekanlık Yönetimi: yönetici veya dekanlık. Dönemler, bölümler, bölüm başkanı ataması, optik form ve notlandırma kuralları,
    /// işlem ve hata kayıtları (dekanlık yalnızca kendi fakültesinde, bkz. <see cref="YonetimKapsami"/>).
    /// </summary>
    public const string DekanlikYonetimi = "DekanlikYonetimi";
}

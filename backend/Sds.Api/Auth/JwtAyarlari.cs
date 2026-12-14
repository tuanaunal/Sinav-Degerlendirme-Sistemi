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
    public const string ClaimSifreDegistirmeli = "sifre_degistirmeli";

    /// <summary>Giriş yapmış ve şifresini değiştirmiş kullanıcı (varsayılan politika)</summary>
    public const string Aktif = "Aktif";
    /// <summary>Sadece giriş yapmış olmak yeterli (şifre değiştirme ekranı için)</summary>
    public const string GirisYapmis = "GirisYapmis";
    /// <summary>Bilgi işlem (Admin rolü): fakülteler, dekanlık hesapları, yapay zekâ bağlantısı, yedekleme</summary>
    public const string Yonetici = "Yonetici";
    /// <summary>Ders veren öğretim elemanı (bölüm başkanı da ders verir): ders açar, sınav girer</summary>
    public const string OgretimUyesi = "OgretimUyesi";
    /// <summary>Sınav sonuçlarını görebilenler: öğretim elemanı, bölüm başkanı, dekanlık (erişim ayrıca derse göre denetlenir)</summary>
    public const string Okuyucu = "Okuyucu";
    /// <summary>Birim panosu: bölüm başkanı ve dekanlık</summary>
    public const string Birim = "Birim";
    /// <summary>Hesap ve şifre yönetimi: herkes yalnızca bir alt kademenin hesaplarını yönetir (bkz. <see cref="HesapKapsami"/>)</summary>
    public const string HesapYonetimi = "HesapYonetimi";
    /// <summary>
    /// Dekanlık Yönetimi: dönemler, bölümler, bölüm başkanı ataması, KVKK araçları. Yalnızca
    /// dekanlık, kendi fakültesinde (bkz. <see cref="YonetimKapsami"/>); bilgi işlem fakültenin iç işleyişine karışmaz.
    /// </summary>
    public const string DekanlikYonetimi = "DekanlikYonetimi";
    /// <summary>Bölüm ayarları: notlandırma kuralları ve optik form şablonları. Yalnızca bölüm başkanı, kendi bölümünde (bkz. <see cref="BolumKapsami"/>)</summary>
    public const string BolumYonetimi = "BolumYonetimi";
    /// <summary>İşlem ve hata kayıtları: bilgi işlem (hesap ve sistem kayıtları) ve dekanlık (fakültesinin kayıtları)</summary>
    public const string KayitOkuma = "KayitOkuma";
}

namespace Sds.Api.Domain;

/// <summary>
/// Sistemde kimin, ne zaman, neyi değiştirdiğinin değiştirilemez kaydı (audit log). Kayıtlar yalnızca eklenir;
/// uygulama ve veritabanı (tetikleyici) güncellemeyi ve silmeyi reddeder. Ders veya sınav silinse de kayıt kalır,
/// bu yüzden hedefin adı da metin olarak saklanır.
/// </summary>
public class IslemKaydi
{
    public long Id { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    /// <summary>İşlemi yapan; başarısız girişte e-posta kayıtlıysa o kullanıcı, değilse boş</summary>
    public int? KullaniciId { get; set; }
    /// <summary>İşlem anındaki ad (kullanıcı sonradan değişse de kayıt aynı kalır)</summary>
    public string KullaniciAdi { get; set; } = "";
    public IslemKategorisi Kategori { get; set; }
    /// <summary>Örn. "Cevap anahtarı kaydedildi"</summary>
    public string Islem { get; set; } = "";
    /// <summary>Örn. "3301751 Bilgisayar Mühendisliği Uygulamaları / Vize" veya "Dr. Öğr. Üyesi Ayşe Demir"</summary>
    public string? Hedef { get; set; }
    public int? DersId { get; set; }
    public int? SinavId { get; set; }
    /// <summary>Önceki → sonraki değerler veya ek bilgi</summary>
    public string? Ayrinti { get; set; }
    /// <summary>Değişiklik kaydında değerin önceki hâli (ör. "45", "Vize %40, Final %60"); değişiklik değilse boş</summary>
    public string? Onceki { get; set; }
    /// <summary>Değişiklik kaydında değerin yeni hâli</summary>
    public string? Yeni { get; set; }
    public bool Basarili { get; set; } = true;
    public string? IpAdresi { get; set; }
}

public enum IslemKategorisi
{
    Oturum = 1,
    Kullanici = 2,
    Kurum = 3,
    Ayar = 4,
    Ders = 5,
    Sinav = 6,
    Not = 7,
    /// <summary>Yedekleme, geri yükleme, kişisel veri (KVKK) işlemleri</summary>
    Sistem = 8,
}

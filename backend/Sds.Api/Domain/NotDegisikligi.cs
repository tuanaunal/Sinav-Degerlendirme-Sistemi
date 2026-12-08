namespace Sds.Api.Domain;

/// <summary>
/// Bir öğrencinin notunda yapılan değişikliğin kalıcı kaydı. Yönerge: "Her değişiklikte eski/yeni değer, kullanıcı, tarih ve
/// gerekçe saklanır." Kayıtlar yalnızca eklenir; uygulama ve veritabanı (tetikleyici) güncelleme ve silmeyi reddeder.
/// Sınav veya bileşen sonradan silinse de geçmiş kaybolmasın diye yabancı anahtar yerine kimlikler ve anlık adlar tutulur.
/// </summary>
public class NotDegisikligi
{
    public long Id { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public int DersId { get; set; }
    /// <summary>Sınav notu değişikliğinde sınav; bileşen notu değişikliğinde boş</summary>
    public int? SinavId { get; set; }
    /// <summary>Sınav dışı bileşen (ödev, proje…) notu değişikliğinde bileşen; sınav notunda boş</summary>
    public int? BilesenId { get; set; }
    /// <summary>Örn. "Vize" veya "Ödev 1"</summary>
    public string Kapsam { get; set; } = "";
    public int OgrenciId { get; set; }
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public NotDegisiklikTuru Tur { get; set; }
    /// <summary>Değişiklikten önceki not (sınavda düzeltilmiş sınav puanı); not yoksa boş</summary>
    public decimal? EskiPuan { get; set; }
    /// <summary>Değişiklikten sonraki not; not silindiyse boş</summary>
    public decimal? YeniPuan { get; set; }
    public string Gerekce { get; set; } = "";
    public int? KullaniciId { get; set; }
    /// <summary>Değişiklik anındaki ad (kullanıcı sonradan değişse de kayıt aynı kalır)</summary>
    public string KullaniciAdi { get; set; } = "";
}

public enum NotDegisiklikTuru
{
    ElleDuzeltme = 1,
    HamPuanaDonus = 2,
    BonusEklendi = 3,
    EklemeSilindi = 4,
    ProjeNotu = 5,
    BilesenNotu = 6,
    /// <summary>Açık uçlu / klasik bir sorunun puanı not düzenleme ekranında düzeltildi</summary>
    SoruPuani = 7,
    /// <summary>Not dosyası notlar girildikten sonra yeniden yüklendi ve sorunun puanı değişti</summary>
    NotDosyasi = 8,
    /// <summary>Notlar hesaplandıktan sonra cevap anahtarı (cevap, puan, iptal, birden fazla doğru) değişti ve ham puan değişti</summary>
    CevapAnahtari = 9,
    /// <summary>Notlar hesaplandıktan sonra optik eşleştirmesi veya kitapçığı değişti ve ham puan / sınava girme durumu değişti</summary>
    Eslestirme = 10,
}

namespace Sds.Api.Domain;

/// <summary>Önerinin konusu.</summary>
public enum OneriTuru
{
    Konu = 1,
    Soru = 2,
    Cikti = 3,
    Genel = 4,
}

/// <summary>Öğretim elemanının öneri hakkındaki kararı.</summary>
public enum OneriDurumu
{
    Bekliyor = 1,
    Kabul = 2,
    Duzenlendi = 3,
    Reddedildi = 4,
}

/// <summary>
/// Sınav için iyileştirme önerisi. Yönerge: yapay zekâ başarı verilerine dayanarak öneri üretir; her öneri ilgili soru, oran ve
/// çıktıyla gerekçelendirilir; öğretim elemanı öneriyi kabul eder, düzenler veya kendi değerlendirmesini yazar. Yapay zekâ
/// önerilerindeki sayılar gerçek analizle karşılaştırılır (Tutarli, TutarlilikNotu).
/// </summary>
public class IyilestirmeOnerisi
{
    public int Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public int Sira { get; set; }
    public OneriTuru Tur { get; set; }
    public string Baslik { get; set; } = "";
    /// <summary>Yapay zekânın (veya öğretim elemanının) yazdığı metin</summary>
    public string Metin { get; set; } = "";
    /// <summary>Gerekçe sayıları (JSON): [{"tur":"sikOrani","soruNo":17,"sik":"B","deger":78.3}]</summary>
    public string DayanaklarJson { get; set; } = "[]";
    /// <summary>Öğretim elemanının kendi yazdığı öneri mi (yapay zekâ değil)</summary>
    public bool OgretimElemaniYazdi { get; set; }
    /// <summary>Üreten yapay zekâ çağrısı (öğretim elemanının önerisinde boş)</summary>
    public long? YzCagriId { get; set; }
    public string? Model { get; set; }
    /// <summary>Önerideki sayılar gerçek analizle tutarlı mı</summary>
    public bool Tutarli { get; set; } = true;
    public string? TutarlilikNotu { get; set; }
    public OneriDurumu Durum { get; set; } = OneriDurumu.Bekliyor;
    /// <summary>Düzenlenerek kabul edildiyse öğretim elemanının son metni</summary>
    public string? DuzenlenmisMetin { get; set; }
    public string? KararVeren { get; set; }
    public DateTime? KararTarihi { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
}

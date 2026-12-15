namespace Sds.Api.Domain;

/// <summary>
/// Notlandırma kurallarının bir sürümü: sınav ağırlıkları, final alt sınırı ve harf notu aralıkları. Yönerge: "Merkezi kural
/// değişiklikleri yürürlük tarihi ve dönem belirtilerek sürümlenir; kesinleşmiş geçmiş sonuçlar kendiliğinden değişmez."
/// Bir ders, kendi döneminde yürürlükte olan (yürürlük dönemi dersin döneminden sonra olmayan en yeni) sürümle değerlendirilir.
/// Sürümler değiştirilmez; kural değişikliği yeni sürüm oluşturarak yapılır.
/// </summary>
public class KuralSurumu
{
    public int Id { get; set; }
    public int SurumNo { get; set; }
    /// <summary>
    /// Kuralın geçerli olduğu fakülte; boşsa ortak (tüm fakülteler). Bölüm sürümünde bölümün fakültesidir; bölümü boş fakülte sürümleri,
    /// kuralları dekanlığın belirlediği dönemden kalan kayıtlardır ve bölümün kendi sürümü yoksa geçerlidir.
    /// </summary>
    public int? FakulteId { get; set; }
    public Fakulte? Fakulte { get; set; }
    /// <summary>Kuralı tanımlayan bölüm. Bölümün dersleri kendi sürümüyle, yoksa fakültenin, o da yoksa ortak sürümle değerlendirilir.</summary>
    public int? BolumId { get; set; }
    public Bolum? Bolum { get; set; }
    /// <summary>Yürürlük tarihi (gün); akademik yıl ve dönem bu tarihten türetilir</summary>
    public DateTime YururlukTarihi { get; set; }
    /// <summary>Örn. "2027-2028"</summary>
    public string YururlukAkademikYil { get; set; } = "";
    public Donem YururlukDonem { get; set; }
    /// <summary>Yarıyıl içi (vize) katkısı, %</summary>
    public int VizeAgirligi { get; set; } = 40;
    /// <summary>Final katkısı, %. Bütünleme finalin yerine geçer ve aynı ağırlığı taşır.</summary>
    public int FinalAgirligi { get; set; } = 60;
    /// <summary>Final veya bütünlemeden alınması gereken en düşük puan; altında kalan FF alır.</summary>
    public int FinalAltSiniri { get; set; } = 30;
    /// <summary>Öğrenme çıktısının başarılı sayılması için gereken en düşük başarı oranı (%)</summary>
    public int CiktiBasariEsigi { get; set; } = 50;
    /// <summary>Program çıktısının hedefe ulaşmış sayılması için gereken en düşük başarı oranı (%)</summary>
    public int ProgramCiktisiEsigi { get; set; } = 50;
    /// <summary>Bir çıktının başarısının yorumlanabilmesi için sınava giren en az öğrenci sayısı; altında "Yetersiz veri"</summary>
    public int CiktiMinimumOgrenci { get; set; } = 5;
    /// <summary>Değişikliğin gerekçesi / dayanağı (ör. senato kararı)</summary>
    public string Aciklama { get; set; } = "";
    public int? OlusturanId { get; set; }
    public string OlusturanAdi { get; set; } = "";
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public List<HarfNotuAraligi> Harfler { get; set; } = [];

    public string SemaAdi => string.Join(" – ", Harfler.OrderBy(h => h.Sira).Select(h => h.Harf));
}

/// <summary>Mutlak değerlendirme sistemindeki harf notu aralıkları (bir kural sürümüne aittir).</summary>
public class HarfNotuAraligi
{
    public int Id { get; set; }
    public int KuralSurumuId { get; set; }
    public KuralSurumu KuralSurumu { get; set; } = null!;
    public string Harf { get; set; } = "";
    public decimal Katsayi { get; set; }
    public int AltSinir { get; set; }
    public int UstSinir { get; set; }
    /// <summary>Başarılı / Şartlı geçer / Başarısız</summary>
    public string Durum { get; set; } = "";
    /// <summary>Harf notunun yönetmelikteki anlamı (ör. "Mükemmel", "Derste Başarısız")</summary>
    public string Aciklama { get; set; } = "";
    public int Sira { get; set; }
}

/// <summary>
/// Adlandırılmış optik form düzeni. Kurumda farklı optik formlar kullanılabildiği için birden çok şablon tanımlanır;
/// öğretim üyesi optik dosyayı yüklerken hangi şablonla okunacağını seçer. Biri varsayılandır.
/// </summary>
public class OptikSablon
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public string? Aciklama { get; set; }
    /// <summary>Kapsamındaki varsayılan şablon (ortak şablonlarda tüm sistemin, bölüm şablonlarında o bölümün varsayılanı)</summary>
    public bool Varsayilan { get; set; }
    /// <summary>Şablonun ait olduğu fakülte; boşsa ortak şablon (tüm fakülteler kullanır). Bölüm şablonunda bölümün fakültesidir.</summary>
    public int? FakulteId { get; set; }
    public Fakulte? Fakulte { get; set; }
    /// <summary>Şablonu tanımlayan bölüm; yalnızca o bölümün derslerinde seçilebilir</summary>
    public int? BolumId { get; set; }
    public Bolum? Bolum { get; set; }
    public DateTime GuncellemeTarihi { get; set; } = DateTime.UtcNow;
    public List<OptikFormAlani> Alanlar { get; set; } = [];
}

/// <summary>
/// Optik okuyucu dosyasındaki bir alanın başlangıç ve bitiş indeksleri (0 tabanlı, bitiş dahil).
/// Ekranda ve API'de konumlar 1'den başlayarak gösterilir.
/// </summary>
public class OptikFormAlani
{
    public int Id { get; set; }
    public int OptikSablonId { get; set; }
    public OptikSablon OptikSablon { get; set; } = null!;
    public OptikAlan Alan { get; set; }
    public int Baslangic { get; set; }
    /// <summary>null: satırın sonuna kadar okunur (yalnızca Cevaplar alanında)</summary>
    public int? Bitis { get; set; }
}

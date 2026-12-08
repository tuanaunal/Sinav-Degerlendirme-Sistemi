namespace Sds.Api.Domain;

/// <summary>
/// Cevap anahtarının bir sürümü. Yönerge (güvenlik ve veri bütünlüğü): "Cevap anahtarları sürümlenir." Anahtar her değiştiğinde
/// tamamı (soru puanları, iptaller, kitapçık cevapları) JSON olarak saklanır; kayıtlar değiştirilmez.
/// </summary>
public class CevapAnahtariSurumu
{
    public long Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public int SurumNo { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public int? KaydedenId { get; set; }
    public string KaydedenAdi { get; set; } = "";
    /// <summary>Notlar hesaplandıktan sonraki değişikliklerde öğretim elemanının yazdığı gerekçe</summary>
    public string? Gerekce { get; set; }
    /// <summary>Önceki sürüme göre değişenler (ör. "S10 iptal edildi; S3 (A): C → D")</summary>
    public string Ozet { get; set; } = "";
    public string AnahtarJson { get; set; } = "";
}

/// <summary>
/// Optik form şablonunun bir sürümü. Yönerge: "Optik şablonlar sürümlenir." Şablonun alan konumları her değiştiğinde yeni sürüm
/// eklenir; sınav okunduğu sürümün numarasını saklar. Şablon silinse de sürümler adıyla kalır.
/// </summary>
public class OptikSablonSurumu
{
    public long Id { get; set; }
    public int? SablonId { get; set; }
    public OptikSablon? Sablon { get; set; }
    public string SablonAdi { get; set; } = "";
    public int SurumNo { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public string DegistirenAdi { get; set; } = "";
    /// <summary>Alan konumları JSON: [{"alan":"OgrenciNo","baslangic":0,"bitis":8}, …]</summary>
    public string AlanlarJson { get; set; } = "";
    /// <summary>Okunabilir alan özeti (ör. "No 1–9 · Tür 10 · …")</summary>
    public string Ozet { get; set; } = "";
}

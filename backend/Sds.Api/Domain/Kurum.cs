namespace Sds.Api.Domain;

/// <summary>Fakülte (ör. Teknoloji Fakültesi). Raporlar ve yetkiler fakülte → bölüm → ders hiyerarşisine göre ayrılır.</summary>
public class Fakulte
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public List<Bolum> Bolumler { get; set; } = [];
}

/// <summary>Fakülteye bağlı bölüm. Her ders ve her öğretim elemanı bir bölüme aittir.</summary>
public class Bolum
{
    public int Id { get; set; }
    public int FakulteId { get; set; }
    public Fakulte Fakulte { get; set; } = null!;
    public string Ad { get; set; } = "";
    /// <summary>Bologna Bilgi Paketi'ndeki program kodu (ör. teknoloji_fakultesi-bilgisayar_muhendisligi); canlı aktarım için.</summary>
    public string? BolognaProgramKodu { get; set; }
    public List<Ders> Dersler { get; set; } = [];
}

/// <summary>
/// Yöneticinin tanımladığı akademik dönem (ör. 2026-2027 Güz). Dersler yalnızca tanımlı dönemlerde açılabilir;
/// "güncel" dönem panoda ve yeni ders formunda önceden seçili gelir. Yıl ve dönem sonradan değiştirilemez.
/// </summary>
public class AkademikDonem
{
    public int Id { get; set; }
    /// <summary>Örn. "2026-2027"</summary>
    public string AkademikYil { get; set; } = "";
    public Donem Donem { get; set; }
    public bool Guncel { get; set; }
    /// <summary>Açık → Kapalı (yeni ders açılmaz, düzeltmeler gerekçeyle yapılır) → Arşiv (tamamen salt okunur, geri açılmaz)</summary>
    public DonemDurumu Durum { get; set; } = DonemDurumu.Acik;
    public DateTime? DurumTarihi { get; set; }
    public string? DurumuDegistiren { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public List<Ders> Dersler { get; set; } = [];
}

/// <summary>
/// Dönemin yaşam döngüsü. Yönerge: yönetici dönemleri "açar, kapatır, arşivler"; arşivdeki dönemler yeni ayarlardan etkilenmez.
/// </summary>
public enum DonemDurumu
{
    /// <summary>Ders açılır, sınav girilir, notlar düzenlenir.</summary>
    Acik = 1,
    /// <summary>Dönem sona erdi: yeni ders açılmaz; mevcut derslerde düzeltme (gerekçeli) yapılabilir. Yeniden açılabilir.</summary>
    Kapali = 2,
    /// <summary>Salt okunur: dersin hiçbir kaydı değiştirilemez; raporlar ve analizler okunur. Geri açılmaz.</summary>
    Arsiv = 3,
}

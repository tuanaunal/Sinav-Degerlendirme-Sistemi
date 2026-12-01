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
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public List<Ders> Dersler { get; set; } = [];
}

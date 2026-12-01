namespace Sds.Api.Domain;

/// <summary>Değerlendirme planındaki bileşen türü. Vize ve final notu sınav girişinden gelir; diğerlerinin notu ayrıca girilir.</summary>
public enum BilesenTuru
{
    Vize = 1,
    Final = 2,
    KisaSinav = 3,
    Odev = 4,
    Proje = 5,
    Laboratuvar = 6,
    Uygulama = 7,
    Sunum = 8,
}

/// <summary>
/// Dersin değerlendirme planındaki bir bileşen (ör. "Ödev 1", %10). Ağırlıkların toplamı %100'dür; planda tam bir final
/// ve en fazla bir vize bulunur. Bütünleme bileşen değildir, finalin yerine geçer. Planı olmayan ders yönetmelikteki
/// vize/final ağırlıklarıyla değerlendirilir.
/// </summary>
public class DegerlendirmeBileseni
{
    public int Id { get; set; }
    public int DersId { get; set; }
    public Ders Ders { get; set; } = null!;
    public BilesenTuru Tur { get; set; }
    public string Ad { get; set; } = "";
    /// <summary>Dönem notuna katkı yüzdesi (1-100)</summary>
    public int Agirlik { get; set; }
    public int SiraNo { get; set; }
    public List<BilesenNotu> Notlar { get; set; } = [];

    /// <summary>Notu sınav girişinden mi gelir (vize, final)?</summary>
    public bool SinavBileseni => Tur is BilesenTuru.Vize or BilesenTuru.Final;
}

/// <summary>Sınav dışı bileşende öğrencinin 100 üzerinden notu. Kayıt yoksa not girilmemiştir (dönem notunda 0 sayılır).</summary>
public class BilesenNotu
{
    public int BilesenId { get; set; }
    public DegerlendirmeBileseni Bilesen { get; set; } = null!;
    public int OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;
    public decimal Puan { get; set; }
}

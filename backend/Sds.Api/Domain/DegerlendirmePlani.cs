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
    /// <summary>Ek puan: dönem notuna en fazla bileşen ağırlığı kadar puan eklenir, not 100'ü geçemez</summary>
    Bonus = 9,
}

/// <summary>
/// Değerlendirme grubu. Dönem notu = Ara Sınav Grubu puanı × grup ağırlığı + Dönem Sonu Grubu puanı × grup ağırlığı (+ bonus).
/// Grup puanı, gruptaki bileşenlerin grup içi ağırlıklarıyla ağırlıklı ortalamasıdır (ör. ara sınav grubu: sınav %70, proje %20,
/// kısa sınav %10; grup dönem notuna %40 yansır). Bütünleme dönem sonu grubundaki finalin yerine geçer.
/// Belirtilmemiş: grup ayrımı olmadan kaydedilmiş eski plan; final dönem sonu, diğerleri ara sınav grubunda sayılır.
/// </summary>
public enum DegerlendirmeGrubu
{
    Belirtilmemis = 0,
    AraSinav = 1,
    DonemSonu = 2,
    Bonus = 3,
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
    /// <summary>
    /// Grup içi ağırlık yüzdesi (1-100; gruptaki bileşenlerin toplamı 100). Bonus bileşeninde dönem notuna eklenebilecek en
    /// yüksek puandır. Eski (grupsuz) planlarda doğrudan dönem notuna katkı yüzdesidir; hesap bunu grup içinde oranlayarak korur.
    /// </summary>
    public int Agirlik { get; set; }
    public DegerlendirmeGrubu Grup { get; set; }
    public int SiraNo { get; set; }
    public List<BilesenNotu> Notlar { get; set; } = [];

    /// <summary>Notu sınav girişinden mi gelir (vize, final)?</summary>
    public bool SinavBileseni => Tur is BilesenTuru.Vize or BilesenTuru.Final;

    /// <summary>Bileşenin grubu (eski planlarda türden çıkarılır)</summary>
    public DegerlendirmeGrubu EtkinGrup => Grup != DegerlendirmeGrubu.Belirtilmemis ? Grup
        : Tur == BilesenTuru.Final ? DegerlendirmeGrubu.DonemSonu : Tur == BilesenTuru.Bonus ? DegerlendirmeGrubu.Bonus : DegerlendirmeGrubu.AraSinav;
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

namespace Sds.Api.Domain;

/// <summary>Önlemin hedefi: bir öğrenme çıktısı, bir program çıktısı veya genel.</summary>
public enum OnlemHedefi
{
    OgrenmeCiktisi = 1,
    ProgramCiktisi = 2,
    Genel = 3,
}

public enum OnlemDurumu
{
    Planlandi = 1,
    Uygulandi = 2,
    Degerlendirildi = 3,
}

/// <summary>Öğretim elemanının önlemin etkisi hakkındaki değerlendirmesi.</summary>
public enum OnlemEtkisi
{
    Etkili = 1,
    KismenEtkili = 2,
    Etkisiz = 3,
}

/// <summary>
/// Sürekli iyileştirme kaydı (MÜDEK): bir dönemde görülen soruna karşı kararlaştırılan önlem ve sonraki dönemdeki etkisi.
/// Yönerge: "Kararlaştırılan önlemler ve sonraki dönemlerdeki etkileri kaydedilir; mimari ileride program çıktısı eşleştirmesine
/// uygun olmalıdır." Önlem ders koduna bağlıdır; sonraki başarı, uygulama dönemindeki aynı kodlu dersin dönem analizinden okunur.
/// </summary>
public class Onlem
{
    public int Id { get; set; }
    /// <summary>Sorunun görüldüğü ders (dönem kaydı)</summary>
    public int KaynakDersId { get; set; }
    public Ders KaynakDers { get; set; } = null!;
    public string DersKodu { get; set; } = "";
    /// <summary>Önleme dönüştürülen iyileştirme önerisi (varsa)</summary>
    public int? KaynakOneriId { get; set; }
    public OnlemHedefi HedefTuru { get; set; }
    /// <summary>Hedef öğrenme / program çıktısının sıra numarası (genel önlemde boş)</summary>
    public int? HedefNo { get; set; }
    /// <summary>Kaynak dönemdeki hedef çıktı açıklaması (tanım değişirse karşılaştırmak için)</summary>
    public string? HedefAciklamasi { get; set; }
    public string Sorun { get; set; } = "";
    public string Aciklama { get; set; } = "";
    public string? Sorumlu { get; set; }
    /// <summary>Önlemin uygulanacağı dönem</summary>
    public string UygulamaAkademikYil { get; set; } = "";
    public Donem UygulamaDonemi { get; set; }
    /// <summary>Önlem alınırken hedefin başarısı (%); kaynak dönem analizinden otomatik veya elle</summary>
    public decimal? OncekiBasari { get; set; }
    public bool OncekiBasariElle { get; set; }
    public OnlemDurumu Durum { get; set; } = OnlemDurumu.Planlandi;
    public OnlemEtkisi? Etki { get; set; }
    public string? DegerlendirmeNotu { get; set; }
    public string OlusturanAdi { get; set; } = "";
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public DateTime GuncellemeTarihi { get; set; } = DateTime.UtcNow;
}

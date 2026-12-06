namespace Sds.Api.Domain;

public enum BankaSoruTuru
{
    CoktanSecmeli = 1,
    AcikUclu = 2,
}

/// <summary>
/// Soru bankasındaki bir soru. Yönerge: "Tekrar kullanılan soruların geçmiş başarısı soru bankasında izlenir; erişim ve gizlilik
/// kurallarına uyulur." Soru ders koduna bağlıdır; hangi sınavda kaçıncı soru olarak kullanıldığı <see cref="SoruKullanimi"/> ile
/// tutulur. Geçmiş başarı saklanmaz, her kullanımın sınav analizinden hesaplanır. Metni yalnızca dersin öğretim elemanları görür.
/// </summary>
public class BankaSorusu
{
    public int Id { get; set; }
    public string DersKodu { get; set; } = "";
    public int BolumId { get; set; }
    public BankaSoruTuru Tur { get; set; }
    public string Metin { get; set; } = "";
    /// <summary>Metnin normalleştirilmiş özeti (aynı sorunun yeniden kullanımını bulmak için)</summary>
    public string Parmakizi { get; set; } = "";
    /// <summary>Seçenekler JSON olarak: [{"harf":"A","metin":"..."}]</summary>
    public string? SeceneklerJson { get; set; }
    public string? DogruCevap { get; set; }
    public string? Konu { get; set; }
    public string? Notlar { get; set; }
    public string OlusturanAdi { get; set; } = "";
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public DateTime GuncellemeTarihi { get; set; } = DateTime.UtcNow;
    public List<SoruKullanimi> Kullanimlar { get; set; } = [];
}

/// <summary>Bankadaki sorunun bir sınavdaki kullanımı (A kitapçığı soru numarasıyla).</summary>
public class SoruKullanimi
{
    public int Id { get; set; }
    public int BankaSorusuId { get; set; }
    public BankaSorusu BankaSorusu { get; set; } = null!;
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public int SoruNo { get; set; }
    public DateTime EklemeTarihi { get; set; } = DateTime.UtcNow;
}

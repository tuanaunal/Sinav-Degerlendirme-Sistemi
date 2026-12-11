namespace Sds.Api.Domain;

public class Ders
{
    public int Id { get; set; }
    /// <summary>Örn. "3301258"</summary>
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    /// <summary>Örn. "2026-2027"</summary>
    public string AkademikYil { get; set; } = "";
    public Donem Donem { get; set; }
    public OgretimTuru OgretimTuru { get; set; } = OgretimTuru.NormalOgretim;
    /// <summary>1-4</summary>
    public int Sinif { get; set; }
    public int BolumId { get; set; }
    public Bolum Bolum { get; set; } = null!;
    // Bologna ders bilgileri
    public decimal? Akts { get; set; }
    /// <summary>Bologna: dersin programdaki yarıyılı (1-8; tek yarıyıllar güz, çiftler bahar)</summary>
    public int? Yariyil { get; set; }
    /// <summary>Bologna: ulusal (yerel) kredi</summary>
    public decimal? Kredi { get; set; }
    public int? TeorikSaat { get; set; }
    public int? UygulamaSaat { get; set; }
    public bool Secmeli { get; set; }
    /// <summary>AkademikYil + Donem, tanımlı bir akademik döneme bağlıdır (yabancı anahtar).</summary>
    public AkademikDonem AkademikDonem { get; set; } = null!;
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    /// <summary>Çöp kutusu: silinen ders bu tarihten itibaren gizlenir, süre dolana kadar geri alınabilir</summary>
    public DateTime? SilinmeTarihi { get; set; }
    public string? SilenAdi { get; set; }
    /// <summary>
    /// Değerlendirme planında Ara Sınav Grubunun dönem notuna katkı yüzdesi (Dönem Sonu Grubu = 100 - bu). Boşsa yönetmelikteki
    /// vize ağırlığı (plan yoksa) veya eski plandaki ara bileşenlerin toplamı kullanılır.
    /// </summary>
    public int? AraGrupAgirligi { get; set; }
    /// <summary>Dönem değerlendirme raporunun bölüm başkanlığına gönderim durumu</summary>
    public RaporDurumu DonemRaporDurumu { get; set; } = RaporDurumu.Taslak;
    public DateTime? DonemRaporDurumTarihi { get; set; }

    public List<DersEgitmen> Egitmenler { get; set; } = [];
    public List<OgrenmeCiktisi> OgrenmeCiktilari { get; set; } = [];
    public List<Sinav> Sinavlar { get; set; } = [];
    /// <summary>Değerlendirme planı; boşsa yönetmelikteki vize/final ağırlıkları kullanılır.</summary>
    public List<DegerlendirmeBileseni> Bilesenler { get; set; } = [];
}

/// <summary>
/// Dersin eğitmeni. Her dersin bir sorumlu öğretim elemanı olur; yardımcılar (ör. araştırma görevlisi) sınav girişinin
/// tüm adımlarını yapar, dersi/sınavı silme, değerlendirme metni ve yardımcı yönetimi sorumluya aittir.
/// </summary>
public class DersEgitmen
{
    public int DersId { get; set; }
    public Ders Ders { get; set; } = null!;
    public int KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;
    public EgitmenGorevi Gorev { get; set; } = EgitmenGorevi.Sorumlu;
}

public class OgrenmeCiktisi
{
    public int Id { get; set; }
    public int DersId { get; set; }
    public Ders Ders { get; set; } = null!;
    public int SiraNo { get; set; }
    public string Aciklama { get; set; } = "";
    /// <summary>Bologna: bu öğrenme çıktısının program çıktılarına katkı düzeyleri</summary>
    public List<CiktiKatkisi> Katkilar { get; set; } = [];
}

/// <summary>OBİS sınıf listesinden gelen öğrenci. Öğrenci numarası tüm sınavlar arasında ortak anahtardır.</summary>
public class Ogrenci
{
    public int Id { get; set; }
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    /// <summary>KVKK: kimliği anonimleştirildiyse tarihi (numara ve ad geri getirilemez; notlar istatistik için kalır)</summary>
    public DateTime? AnonimlestirmeTarihi { get; set; }
}

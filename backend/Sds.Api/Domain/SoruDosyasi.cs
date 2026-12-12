namespace Sds.Api.Domain;

/// <summary>
/// Sınavın bir kitapçığının soru dosyası (PDF veya Word). Yapay zekâ bu dosyadan cevap anahtarı önerisi çıkarır; son öneri burada saklanır.
/// Öneri, öğretim elemanı cevap anahtarını kaydedene kadar kesinleşmez.
/// </summary>
public class SoruDosyasi
{
    public int Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    /// <summary>Dosyanın kitapçığı ('A', 'B'…); kitapçık başına bir dosya</summary>
    public char Kitapcik { get; set; } = 'A';
    public string DosyaAdi { get; set; } = "";
    public string MimeTuru { get; set; } = "";
    public byte[] Icerik { get; set; } = [];
    public DateTime YuklemeTarihi { get; set; } = DateTime.UtcNow;
    public string YukleyenAdi { get; set; } = "";
    /// <summary>Son yapay zekâ önerisi (JSON): A kitapçığında AnahtarOnerisi, diğerlerinde A ile eşleştirme (KitapcikOnerisi)</summary>
    public string? OneriJson { get; set; }
    public long? OneriCagriId { get; set; }
}

/// <summary>
/// Onaylanmış soru metni ve seçenekleri (A kitapçığı numarasıyla). Cevap anahtarı yapay zekâ önerisinden kaydedildiğinde
/// yazılır; soru–öğrenme çıktısı eşleştirmesi ve raporlar için kullanılır.
/// </summary>
public class SoruMetni
{
    public int Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public int SoruNo { get; set; }
    public string Metin { get; set; } = "";
    /// <summary>Seçenekler JSON olarak: [{"harf":"A","metin":"..."}]</summary>
    public string? SeceneklerJson { get; set; }
}

namespace Sds.Api.Domain;

/// <summary>Yapay zekâ sağlayıcısı. Deneme, API anahtarı gerektirmeyen ve kural tabanlı yerel sonuç üreten sağlayıcıdır (yapay zekâ değildir).</summary>
public enum YzSaglayiciTuru
{
    Deneme = 1,
    Gemini = 2,
    Claude = 3,
}

/// <summary>
/// Yapay zekâ ayarları (tek kayıt). Ekrandan girilen API anahtarları yalnızca şifreli saklanır; girilmemişse sunucu
/// ayarındakiler (Yz:Gemini:ApiKey ve Yz:Claude:ApiKey) kullanılır.
/// </summary>
public class YzAyari
{
    public int Id { get; set; }
    /// <summary>Kapalıysa yapay zekâ özellikleri çağrı yapmaz; her şey elle yürütülür.</summary>
    public bool Etkin { get; set; } = true;
    public YzSaglayiciTuru Saglayici { get; set; } = YzSaglayiciTuru.Deneme;
    public string GeminiModeli { get; set; } = VarsayilanGeminiModeli;
    public string ClaudeModeli { get; set; } = VarsayilanClaudeModeli;
    /// <summary>Şifreli Gemini anahtarı (bkz. YzAnahtarlari); ekrandan girilmediyse boş</summary>
    public string? GeminiAnahtari { get; set; }
    /// <summary>Şifreli Claude anahtarı; ekrandan girilmediyse boş</summary>
    public string? ClaudeAnahtari { get; set; }
    public DateTime GuncellemeTarihi { get; set; } = DateTime.UtcNow;

    public const string VarsayilanGeminiModeli = "gemini-3.5-flash";
    public const string VarsayilanClaudeModeli = "claude-opus-5-5";
}

/// <summary>
/// Bir yapay zekâ çağrısının değiştirilemez kaydı. Yönerge: "Kullanılan model ve sürümü kaydedilir; yapay zekâya gönderilen
/// veriler kimliksizleştirilir." Gönderilen ve alınan metinler kimliksizleştirilmiş hâlleriyle saklanır.
/// </summary>
public class YzCagrisi
{
    public long Id { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public int? KullaniciId { get; set; }
    public string KullaniciAdi { get; set; } = "";
    /// <summary>Örn. "Bağlantı testi", "Cevap anahtarı ayrıştırma", "Soru–çıktı eşleştirme"</summary>
    public string Amac { get; set; } = "";
    public YzSaglayiciTuru Saglayici { get; set; }
    /// <summary>Ayarlarda seçili model</summary>
    public string IstenenModel { get; set; } = "";
    /// <summary>Yanıtı gerçekten üreten model ve sürümü (sağlayıcının bildirdiği)</summary>
    public string? YanitModeli { get; set; }
    public int? DersId { get; set; }
    public int? SinavId { get; set; }
    /// <summary>Gönderilmeden önce maskelenen kişisel veri sayısı</summary>
    public int MaskelenenSayisi { get; set; }
    /// <summary>Gönderilen (kimliksizleştirilmiş) istem; en fazla 8000 karakter</summary>
    public string GonderilenMetin { get; set; } = "";
    /// <summary>Alınan (kimliksizleştirilmiş) yanıt; en fazla 8000 karakter</summary>
    public string? YanitMetni { get; set; }
    public int? GirdiTokeni { get; set; }
    public int? CiktiTokeni { get; set; }
    public int SureMs { get; set; }
    public bool Basarili { get; set; }
    public string? Hata { get; set; }
}

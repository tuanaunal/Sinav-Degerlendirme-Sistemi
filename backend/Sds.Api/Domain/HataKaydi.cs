namespace Sds.Api.Domain;

/// <summary>
/// Hata kaydı: bir istek işlenirken beklenmeyen bir hata (yakalanmamış istisna) oluştuğunda yazılır. Yönerge: Dekanlık Yönetimi
/// "işlem ve hata kayıtlarını yönetir". Kullanıcıya hata kodu (H + kayıt numarası) gösterilir; yönetici bu kodla kaydı bulur.
/// Şifre, token veya istek gövdesi kaydedilmez.
/// </summary>
public class HataKaydi
{
    public long Id { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    /// <summary>GET, POST, PUT, DELETE</summary>
    public string Yontem { get; set; } = "";
    /// <summary>İstek yolu (sorgu metni olmadan)</summary>
    public string Yol { get; set; } = "";
    public int DurumKodu { get; set; } = 500;
    public int? KullaniciId { get; set; }
    public string KullaniciAdi { get; set; } = "";
    /// <summary>İstisnanın tür adı, ör. "InvalidOperationException"</summary>
    public string HataTuru { get; set; } = "";
    public string Mesaj { get; set; } = "";
    /// <summary>Yığın izi ve iç hatalar (teknik ayrıntı)</summary>
    public string? Ayrinti { get; set; }
    /// <summary>İsteğin iz kimliği (sunucu günlüğüyle eşleştirmek için)</summary>
    public string? IzKimligi { get; set; }
}

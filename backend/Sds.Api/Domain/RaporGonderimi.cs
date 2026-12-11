namespace Sds.Api.Domain;

/// <summary>
/// Öğretim elemanının hazırladığı raporun bölüm başkanlığına gönderim durumu. Rapor oluşturulduğu anda bölüm başkanlığına açılmaz:
/// öğretim elemanı inceleyip "Bölüm Başkanlığına Gönder" der; bölüm başkanı onaylar veya gerekçeyle revizyon ister.
/// </summary>
public enum RaporDurumu
{
    /// <summary>Hazırlanıyor; yalnızca dersin ekibi görür</summary>
    Taslak = 0,
    /// <summary>Bölüm başkanlığına gönderildi; bölüm başkanı ve dekanlık görür, ekip değişiklik için geri çekmelidir</summary>
    Gonderildi = 1,
    /// <summary>Bölüm başkanı gerekçeyle düzeltme istedi; ekip düzeltip yeniden gönderir</summary>
    RevizyonIstendi = 2,
    /// <summary>Bölüm başkanı onayladı; resmî değerlendirme raporudur</summary>
    Onaylandi = 3,
}

/// <summary>Rapor durum geçmişi: kim, ne zaman, hangi duruma geçirdi ve notu. Sınav raporu için SinavId dolu, dönem raporu için boştur.</summary>
public class RaporHareketi
{
    public long Id { get; set; }
    public int DersId { get; set; }
    public Ders Ders { get; set; } = null!;
    public int? SinavId { get; set; }
    public RaporDurumu Durum { get; set; }
    public string? Not { get; set; }
    public int? KullaniciId { get; set; }
    public string KullaniciAdi { get; set; } = "";
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
}

public static class RaporDurumlari
{
    /// <summary>Bölüm başkanlığı ve dekanlığın görebildiği durumlar</summary>
    public static bool BirimeAcik(RaporDurumu d) => d is RaporDurumu.Gonderildi or RaporDurumu.Onaylandi;

    /// <summary>Raporu etkileyen değişikliklerin yapılamadığı durumlar</summary>
    public static bool Kilitli(RaporDurumu d) => d is RaporDurumu.Gonderildi or RaporDurumu.Onaylandi;

    public static string Ad(RaporDurumu d) => d switch
    {
        RaporDurumu.Taslak => "Taslak",
        RaporDurumu.Gonderildi => "Bölüm başkanlığına gönderildi",
        RaporDurumu.RevizyonIstendi => "Revizyon istendi",
        RaporDurumu.Onaylandi => "Onaylandı",
        _ => d.ToString(),
    };
}

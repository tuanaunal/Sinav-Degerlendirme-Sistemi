using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Sınavın adres anahtarı ve görünen adı. Vize, final ve bütünleme "vize", "final", "butunleme" ile; değerlendirme planındaki diğer
/// bileşenlerin (kısa sınav, ödev, proje, uygulama…) sınavları "bilesen-{bileşen no}" ile adreslenir. Yönerge (sınav süreci):
/// "Sınav türü ve bileşeni (ara sınav, final, bütünleme, proje, ödev, uygulama, kısa sınav) seçilir."
/// </summary>
public static class SinavAnahtari
{
    public const string BilesenOnEki = "bilesen-";

    /// <summary>Adres anahtarını çözer; geçersizse null.</summary>
    public static (SinavTuru Tur, int? BilesenId)? Coz(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol)) return null;
        if (yol.StartsWith(BilesenOnEki, StringComparison.OrdinalIgnoreCase))
            return int.TryParse(yol[BilesenOnEki.Length..], out var id) && id > 0 ? (SinavTuru.Bilesen, id) : null;
        return Enum.TryParse<SinavTuru>(yol, true, out var tur) && tur != SinavTuru.Bilesen && Enum.IsDefined(tur) ? (tur, null) : null;
    }

    public static string Yol(Sinav s) => s.Tur == SinavTuru.Bilesen ? $"{BilesenOnEki}{s.BilesenId}" : s.Tur.ToString().ToLowerInvariant();

    /// <summary>Ekranda ve raporlarda görünen ad: "Vize", "Final", "Bütünleme" veya bileşenin adı (ör. "Kısa Sınav 1").</summary>
    public static string Ad(Sinav s) => s.Tur == SinavTuru.Bilesen ? s.BilesenAdi ?? "Bileşen sınavı" : Ad(s.Tur);

    /// <summary>Yönergedeki adıyla ara sınav; kısa ad (Vize) dosya adlarında kullanılır.</summary>
    public const string VizeAdi = "Ara Sınav (Vize)";

    /// <summary>Dosya adına uygun kısa ad: "Ara Sınav (Vize)" → "Vize", diğerlerinde harf/rakam dışı karakterler "_" olur.</summary>
    public static string DosyaAdi(string ad) => ad == VizeAdi ? "Vize" : new string(ad.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    public static string Ad(SinavTuru t) => t switch
    {
        SinavTuru.Vize => VizeAdi,
        SinavTuru.Final => "Final",
        SinavTuru.Butunleme => "Bütünleme",
        _ => "Bileşen sınavı",
    };
}

using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Sınavın yapıldığı gün: öğretim elemanı girer, sistemdeki kayıt tarihinden ayrıdır ve bütün raporlarda yer alır.
/// </summary>
public static class SinavTarihi
{
    /// <summary>Tarih geçersizse gösterilecek mesaj: ileri bir gün veya dersin akademik yılının dışında olamaz.</summary>
    public static string? Hata(string akademikYil, DateOnly tarih, DateOnly bugun)
    {
        if (tarih > bugun) return "Sınav tarihi bugünden ileri bir gün olamaz.";
        // Akademik yıl 1 Eylül - 31 Ağustos; erken başlayan ve yaza sarkan sınavlar için birer ay pay bırakılır
        if (akademikYil.Length >= 4 && int.TryParse(akademikYil[..4], out var yil)
            && (tarih < new DateOnly(yil, 8, 1) || tarih > new DateOnly(yil + 1, 9, 30)))
            return $"Sınav tarihi {akademikYil} akademik yılının içinde olmalıdır.";
        return null;
    }
}

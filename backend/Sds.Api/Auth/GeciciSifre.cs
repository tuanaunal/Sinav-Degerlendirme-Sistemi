using System.Security.Cryptography;

namespace Sds.Api.Auth;

/// <summary>
/// Yeni hesaplar ve onaylanan şifre sıfırlama talepleri için tek kullanımlık geçici şifre.
/// Kriptografik rastgele üretilir, tahmin edilemez; yöneticiye yalnızca bir kez gösterilir ve kullanıcı
/// ilk girişte kendi şifresini belirlemek zorundadır. Karışabilecek karakterler (0/O, 1/l/I) kullanılmaz.
/// </summary>
public static class GeciciSifre
{
    public const int Uzunluk = 10;
    private const string Buyuk = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Kucuk = "abcdefghijkmnpqrstuvwxyz";
    private const string Rakam = "23456789";
    private const string Tumu = Buyuk + Kucuk + Rakam;

    public static string Uret()
    {
        // Şifre kuralını (harf ve rakam) her zaman sağlaması için her gruptan en az bir karakter
        var karakterler = new List<char> { Sec(Buyuk), Sec(Kucuk), Sec(Rakam) };
        while (karakterler.Count < Uzunluk) karakterler.Add(Sec(Tumu));
        return new string([.. karakterler.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue))]);
    }

    private static char Sec(string kume) => kume[RandomNumberGenerator.GetInt32(kume.Length)];
}

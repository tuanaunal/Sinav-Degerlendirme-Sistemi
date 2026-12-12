using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.YapayZeka;

/// <summary>Anahtarın nereden geldiği: yönetim ekranından girilen (şifreli saklanan) veya sunucu ayarı.</summary>
public enum YzAnahtarKaynagi { Yok, Ekran, Sunucu }

/// <summary>Anahtarın durumu; anahtarın kendisini içermez. Okunamiyor: kayıt var ama bu sunucuda çözülemiyor (yeniden girilmeli).</summary>
public record YzAnahtarDurumu(YzAnahtarKaynagi Kaynak, string? SonDort, bool Okunamiyor);

/// <summary>
/// Yapay zekâ API anahtarları. Yönetim ekranından girilen anahtar AES-256-GCM ile şifrelenip veritabanına yazılır; şifreleme
/// anahtarı veritabanında değil sunucu ayarındadır (Jwt:Anahtar'dan türetilir), bu yüzden veritabanı yedeği tek başına anahtarı
/// açığa çıkarmaz. Ekrandan girilen anahtar yoksa sunucu ayarındaki (Yz:Gemini:ApiKey, Yz:Claude:ApiKey) kullanılır.
/// </summary>
public class YzAnahtarlari(IConfiguration yapilandirma, IServiceScopeFactory kapsamlar)
{
    private const string Surum = "v1:";
    private const int NonceBoyu = 12, EtiketBoyu = 16;

    public static string SunucuAyari(YzSaglayiciTuru tur) => $"Yz:{tur}:ApiKey";

    /// <summary>Kullanılacak anahtar; yoksa null. Yalnızca sağlayıcılar kullanır, hiçbir yanıta veya kayda yazılmaz.</summary>
    public string? Oku(YzSaglayiciTuru tur) => Coz(tur, Kayitli(tur)) ?? Sunucudaki(tur);

    public YzAnahtarDurumu Durum(YzSaglayiciTuru tur)
    {
        var kayitli = Kayitli(tur);
        var ekran = Coz(tur, kayitli);
        var anahtar = ekran ?? Sunucudaki(tur);
        return new(ekran is not null ? YzAnahtarKaynagi.Ekran : anahtar is not null ? YzAnahtarKaynagi.Sunucu : YzAnahtarKaynagi.Yok,
            anahtar is { Length: >= 12 } ? anahtar[^4..] : null, kayitli is not null && ekran is null);
    }

    public string Sifrele(YzSaglayiciTuru tur, string anahtar)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceBoyu);
        var acik = Encoding.UTF8.GetBytes(anahtar);
        var sifreli = new byte[acik.Length];
        var etiket = new byte[EtiketBoyu];
        using var aes = new AesGcm(SifrelemeAnahtari(), EtiketBoyu);
        aes.Encrypt(nonce, acik, sifreli, etiket, Encoding.UTF8.GetBytes(tur.ToString()));
        return Surum + Convert.ToBase64String([.. nonce, .. etiket, .. sifreli]);
    }

    private string? Coz(YzSaglayiciTuru tur, string? kayit)
    {
        if (kayit is null || !kayit.StartsWith(Surum)) return null;
        try
        {
            var veri = Convert.FromBase64String(kayit[Surum.Length..]);
            if (veri.Length <= NonceBoyu + EtiketBoyu) return null;
            var acik = new byte[veri.Length - NonceBoyu - EtiketBoyu];
            using var aes = new AesGcm(SifrelemeAnahtari(), EtiketBoyu);
            aes.Decrypt(veri.AsSpan(0, NonceBoyu), veri.AsSpan(NonceBoyu + EtiketBoyu), veri.AsSpan(NonceBoyu, EtiketBoyu), acik,
                Encoding.UTF8.GetBytes(tur.ToString()));
            return Encoding.UTF8.GetString(acik);
        }
        // Sunucunun gizli ayarı değiştiyse veya yedek başka sunucuya yüklendiyse kayıt çözülemez
        catch (Exception e) when (e is CryptographicException or FormatException) { return null; }
    }

    /// <summary>Oturum imzasından ayrı bir anahtar (HKDF, kendine özgü amaç etiketiyle).</summary>
    private byte[] SifrelemeAnahtari() => HKDF.DeriveKey(HashAlgorithmName.SHA256,
        Encoding.UTF8.GetBytes(yapilandirma["Jwt:Anahtar"] ?? throw new InvalidOperationException("Jwt:Anahtar tanımlı değil.")),
        32, info: "SDS yapay zeka anahtari v1"u8.ToArray());

    private string? Sunucudaki(YzSaglayiciTuru tur) =>
        yapilandirma[SunucuAyari(tur)] is { } a && !string.IsNullOrWhiteSpace(a) ? a.Trim() : null;

    private string? Kayitli(YzSaglayiciTuru tur)
    {
        using var kapsam = kapsamlar.CreateScope();
        var ayarlar = kapsam.ServiceProvider.GetRequiredService<SdsDbContext>().YzAyarlari.AsNoTracking();
        return tur switch
        {
            YzSaglayiciTuru.Gemini => ayarlar.Select(a => a.GeminiAnahtari).FirstOrDefault(),
            YzSaglayiciTuru.Claude => ayarlar.Select(a => a.ClaudeAnahtari).FirstOrDefault(),
            _ => null,
        };
    }
}

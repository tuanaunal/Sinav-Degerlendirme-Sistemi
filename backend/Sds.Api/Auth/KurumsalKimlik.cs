using System.DirectoryServices.Protocols;
using System.Net;
using System.Text;

namespace Sds.Api.Auth;

/// <summary>
/// Kurumsal kimlik doğrulama ayarları ("KurumsalKimlik" bölümü). Yönerge: "Kurumsal kimlik doğrulama tercih edilir." Etkin değilse
/// sistem kendi hesaplarıyla çalışır (şifreler BCrypt özetiyle tutulur). Bağlantı bilgileri üniversite bilgi işlem dairesinden alınır.
/// </summary>
public class KurumsalKimlikAyarlari
{
    public bool Etkin { get; set; }
    /// <summary>LDAP sunucusu, ör. "ldap.selcuk.edu.tr"</summary>
    public string Sunucu { get; set; } = "";
    public int Port { get; set; } = 636;
    /// <summary>LDAPS (TLS) kullanılsın mı; şifre ağda açık gitmesin diye varsayılan açıktır</summary>
    public bool Ssl { get; set; } = true;
    /// <summary>
    /// Bağlanma (bind) adı kalıbı: {eposta} tam e-posta, {kullanici} e-postanın @ öncesi. Ör. "{eposta}" (Active Directory UPN) veya
    /// "uid={kullanici},ou=people,dc=selcuk,dc=edu,dc=tr".
    /// </summary>
    public string BaglanmaKalibi { get; set; } = "{eposta}";
    /// <summary>Yalnızca bu alan adındaki e-postalar kurumsal olarak doğrulanır (ör. "selcuk.edu.tr")</summary>
    public string AlanAdi { get; set; } = "selcuk.edu.tr";
    public int ZamanAsimiSaniye { get; set; } = 10;
}

public enum KurumsalSonuc
{
    Basarili = 1,
    Gecersiz = 2,
    /// <summary>Sunucuya ulaşılamadı veya yapılandırma hatalı</summary>
    Ulasilamadi = 3,
}

/// <summary>Kurumsal kimlik sağlayıcısı: kullanıcının şifresini kurumun dizin servisinde doğrular.</summary>
public interface IKurumsalKimlik
{
    bool Etkin { get; }
    /// <summary>Bu e-posta kurumsal olarak doğrulanır mı (etkin ve alan adı uyuyorsa)</summary>
    bool Kapsar(string eposta);
    Task<KurumsalSonuc> DogrulaAsync(string eposta, string sifre, CancellationToken iptal = default);
}

/// <summary>LDAP bağlanma (bind) ile şifre doğrulama. Şifre sistemde saklanmaz, yalnızca dizin sunucusuna iletilir.</summary>
public class LdapKimlikDogrulayici(KurumsalKimlikAyarlari ayar, ILogger<LdapKimlikDogrulayici> gunluk) : IKurumsalKimlik
{
    public bool Etkin => ayar.Etkin && !string.IsNullOrWhiteSpace(ayar.Sunucu);

    public bool Kapsar(string eposta) => Etkin && eposta.EndsWith("@" + ayar.AlanAdi.Trim().ToLowerInvariant(), StringComparison.OrdinalIgnoreCase);

    public Task<KurumsalSonuc> DogrulaAsync(string eposta, string sifre, CancellationToken iptal = default)
    {
        // Boş şifre bazı sunucularda "anonim bağlanma" sayılıp başarılı döner; bu yüzden en baştan reddedilir
        if (string.IsNullOrEmpty(sifre) || !Kapsar(eposta)) return Task.FromResult(KurumsalSonuc.Gecersiz);
        return Task.Run(() =>
        {
            try
            {
                using var baglanti = new LdapConnection(new LdapDirectoryIdentifier(ayar.Sunucu, ayar.Port))
                {
                    AuthType = AuthType.Basic,
                    Timeout = TimeSpan.FromSeconds(ayar.ZamanAsimiSaniye),
                };
                baglanti.SessionOptions.ProtocolVersion = 3;
                baglanti.SessionOptions.SecureSocketLayer = ayar.Ssl;
                baglanti.Bind(new NetworkCredential(BaglanmaAdi(ayar.BaglanmaKalibi, eposta), sifre));
                return KurumsalSonuc.Basarili;
            }
            catch (LdapException e) when (e.ErrorCode == 49) // geçersiz kimlik bilgisi
            {
                return KurumsalSonuc.Gecersiz;
            }
            catch (Exception e)
            {
                gunluk.LogError(e, "Kurumsal kimlik sunucusuna ({Sunucu}:{Port}) ulaşılamadı", ayar.Sunucu, ayar.Port);
                return KurumsalSonuc.Ulasilamadi;
            }
        }, iptal);
    }

    /// <summary>Kalıptaki yer tutucuları doldurur; DN içine giren değer RFC 4514'e göre kaçışlanır (DN enjeksiyonuna karşı).</summary>
    public static string BaglanmaAdi(string kalip, string eposta)
    {
        var kullanici = eposta.Split('@')[0];
        var dnKalibi = kalip.Contains('=');
        return kalip.Replace("{eposta}", dnKalibi ? DnKacis(eposta) : eposta).Replace("{kullanici}", dnKalibi ? DnKacis(kullanici) : kullanici);
    }

    public static string DnKacis(string deger)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < deger.Length; i++)
        {
            var c = deger[i];
            if (c is ',' or '+' or '"' or '\\' or '<' or '>' or ';' or '=' || (i == 0 && c is '#' or ' ') || (i == deger.Length - 1 && c == ' '))
                sb.Append('\\');
            if (c == '\0') { sb.Append("\\00"); continue; }
            sb.Append(c);
        }
        return sb.ToString();
    }
}

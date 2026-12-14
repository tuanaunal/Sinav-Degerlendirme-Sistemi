using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Npgsql;

namespace Sds.Api.Altyapi;

/// <summary>Bir yedek dosyası. Tur: Elle, Otomatik, GeriYuklemeOncesi veya Yuklenen.</summary>
public record YedekDosyasi(string Ad, string Tur, long Boyut, DateTime Tarih);

/// <summary>Yedeğin geçici veritabanına açılarak doğrulanması: tablo satır sayıları ve yedekteki son veritabanı sürümü (migration).</summary>
public record DogrulamaSonucu(bool Basarili, string? SonSurum, Dictionary<string, long> Tablolar, string? Hata);

/// <summary>Yedeğin içindeki bir bilgi türü: herkesin anlayacağı adı, açıklaması ve kayıt sayısı. Kişisel veri içermez.</summary>
public record YedekIcerigi(string Ad, string Aciklama, long Sayi)
{
    /// <summary>Doğrulamada sayılan tablolar ve ekranda, raporda yazılan adları (bu sırayla).</summary>
    public static readonly (string Tablo, string Ad, string Aciklama)[] Tanimlar =
    [
        ("Kullanicilar", "Kullanıcı hesapları", "Bilgi işlem, dekanlık, bölüm başkanı ve öğretim elemanı hesapları"),
        ("AkademikDonemler", "Akademik dönemler", "Tanımlı yıl ve dönemler"),
        ("Dersler", "Dersler", "Bütün dönemlerde açılan dersler"),
        ("OgrenmeCiktilari", "Öğrenme çıktıları", "Derslerin öğrenme çıktısı tanımları"),
        ("Ogrenciler", "Öğrenciler", "Sınıf listelerinden gelen öğrenciler"),
        ("Sinavlar", "Sınavlar", "Vize, final ve bütünleme girişleri"),
        ("SinavSonuclari", "Sınav sonuçları", "Öğrencilerin sınav sonucu kayıtları"),
        ("BilesenNotlari", "Ödev ve proje notları", "Değerlendirme planındaki diğer notlar"),
        ("NotDegisiklikleri", "Not değişiklikleri", "Gerekçesiyle saklanan not düzeltmeleri"),
        ("BankaSorulari", "Soru bankası soruları", "Derslerin soru bankasındaki sorular"),
        ("IslemKayitlari", "İşlem kayıtları", "Kimin ne zaman ne yaptığı"),
    ];

    public static List<YedekIcerigi> Olustur(IReadOnlyDictionary<string, long> tablolar) =>
        Tanimlar.Where(t => tablolar.ContainsKey(t.Tablo)).Select(t => new YedekIcerigi(t.Ad, t.Aciklama, tablolar[t.Tablo])).ToList();

    /// <summary>Yedekte hiç ders yoksa uyarı: boş kurulumdan alınmış bir yedeğe yanlışlıkla dönülmesin.</summary>
    public static string? Uyari(IReadOnlyDictionary<string, long> tablolar) => tablolar.TryGetValue("Dersler", out var n) && n == 0
        ? "Bu yedekte hiç ders yok; boş bir kurulumdan alınmış olabilir. Geri yüklerseniz mevcut dersler ve notlar kaybolur." : null;
}

/// <summary>Veritabanı yedekleme sağlayıcısı (PostgreSQL için pg_dump / pg_restore; testlerde sahte sağlayıcı).</summary>
public interface IYedekSaglayici
{
    /// <summary>Araçlar bulunamadıysa açıklama; kullanılabilirse null.</summary>
    string? KullanilamamaNedeni { get; }
    Task AlAsync(string hedefDosya, CancellationToken iptal = default);
    /// <summary>Dosyanın geçerli bir yedek olup olmadığını (içindekiler listesi okunabiliyor mu) denetler.</summary>
    Task<bool> GecerliMiAsync(string dosya, CancellationToken iptal = default);
    /// <summary>Yedeği geçici bir veritabanına açar, sayar ve geçici veritabanını siler. Canlı veriye dokunmaz.</summary>
    Task<DogrulamaSonucu> DogrulaAsync(string dosya, CancellationToken iptal = default);
    /// <summary>Canlı veritabanını yedekteki hâline döndürür (tek işlemde; hata olursa hiçbir değişiklik kalmaz).</summary>
    Task GeriYukleAsync(string dosya, CancellationToken iptal = default);
}

/// <summary>
/// Yedek klasörü ve dosya adlandırma. Ad biçimi: sds_{tur}_{yyyyMMdd_HHmmss}.dump. Yedekler veritabanının dışında, dosya olarak
/// tutulur; böylece geri yüklemeden sonra da listede kalırlar.
/// </summary>
public partial class YedekDeposu(IConfiguration ayar)
{
    public static readonly string[] Turler = ["elle", "otomatik", "oncesi", "yuklenen"];

    public string Klasor
    {
        get
        {
            var k = ayar["Yedekleme:Klasor"];
            if (string.IsNullOrWhiteSpace(k)) k = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "sds-yedekler");
            Directory.CreateDirectory(k);
            return k;
        }
    }

    public int OtomatikSaat => ayar.GetValue("Yedekleme:OtomatikSaat", 3);
    public int SaklanacakOtomatik => ayar.GetValue("Yedekleme:SaklanacakOtomatikSayisi", 14);
    public bool OtomatikAcik => ayar.GetValue("Yedekleme:OtomatikAcik", true);

    [GeneratedRegex(@"^sds_(elle|otomatik|oncesi|yuklenen)_(\d{8}_\d{6})\.dump$")]
    private static partial Regex AdKalibi();

    /// <summary>Aynı saniyede ikinci yedek alınırsa zaman bir saniye ileri kaydırılır (ad çakışmasın).</summary>
    public string YeniAd(string tur)
    {
        var t = DateTime.Now;
        string Ad() => $"sds_{tur}_{t:yyyyMMdd_HHmmss}.dump";
        while (File.Exists(Path.Combine(Klasor, Ad()))) t = t.AddSeconds(1);
        return Ad();
    }

    /// <summary>Yalnızca kalıba uyan ve klasörde bulunan dosyanın tam yolu (yol geçişine karşı).</summary>
    public string? Yol(string ad)
    {
        if (!AdKalibi().IsMatch(ad)) return null;
        var yol = Path.Combine(Klasor, ad);
        return File.Exists(yol) ? yol : null;
    }

    public static string TurAdi(string tur) => tur switch
    {
        "elle" => "Elle", "otomatik" => "Otomatik", "oncesi" => "GeriYuklemeOncesi", _ => "Yuklenen",
    };

    public List<YedekDosyasi> Listele() => Directory.EnumerateFiles(Klasor, "sds_*.dump")
        .Select(y => (Yol: y, Eslesme: AdKalibi().Match(Path.GetFileName(y))))
        .Where(x => x.Eslesme.Success)
        .Select(x => new YedekDosyasi(Path.GetFileName(x.Yol), TurAdi(x.Eslesme.Groups[1].Value), new FileInfo(x.Yol).Length,
            DateTime.ParseExact(x.Eslesme.Groups[2].Value, "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)))
        .OrderByDescending(x => x.Tarih).ToList();

    /// <summary>Saklama sayısını aşan en eski otomatik yedekleri siler.</summary>
    public void OtomatikleriBudama()
    {
        foreach (var y in Listele().Where(x => x.Tur == "Otomatik").Skip(SaklanacakOtomatik))
            File.Delete(Path.Combine(Klasor, y.Ad));
    }
}

/// <summary>PostgreSQL yedekleme: pg_dump (özel biçim, -Fc) ve pg_restore. Bağlantı bilgisi uygulamanın bağlantı dizesinden alınır.</summary>
public class PgYedekSaglayici(IConfiguration ayar, ILogger<PgYedekSaglayici> log) : IYedekSaglayici
{
    private NpgsqlConnectionStringBuilder Baglanti => new(CanliYayin.VeritabaniBaglantisi(ayar) ?? "");

    private string? Arac(string ad)
    {
        var dosya = OperatingSystem.IsWindows() ? ad + ".exe" : ad;
        var adaylar = new List<string>();
        if (ayar["Yedekleme:PgBinKlasoru"] is { Length: > 0 } k) adaylar.Add(k);
        adaylar.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        if (OperatingSystem.IsWindows())
        {
            var kok = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL");
            if (Directory.Exists(kok)) adaylar.AddRange(Directory.GetDirectories(kok).OrderDescending().Select(d => Path.Combine(d, "bin")));
        }
        return adaylar.Select(a => Path.Combine(a, dosya)).FirstOrDefault(File.Exists);
    }

    public string? KullanilamamaNedeni => Arac("pg_dump") is null || Arac("pg_restore") is null
        ? "pg_dump / pg_restore bulunamadı. PostgreSQL istemci araçlarını kurun veya Yedekleme:PgBinKlasoru ayarını verin."
        : null;

    private async Task<(int Kod, string Hata)> CalistirAsync(string arac, IEnumerable<string> argumanlar, CancellationToken iptal)
    {
        var yol = Arac(arac) ?? throw new InvalidOperationException(KullanilamamaNedeni);
        var b = Baglanti;
        var bilgi = new ProcessStartInfo(yol) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var a in new[] { "-h", b.Host ?? "localhost", "-p", b.Port.ToString(CultureInfo.InvariantCulture), "-U", b.Username ?? "postgres" }.Concat(argumanlar))
            bilgi.ArgumentList.Add(a);
        bilgi.Environment["PGPASSWORD"] = b.Password ?? "";
        using var p = Process.Start(bilgi)!;
        var hataGorevi = p.StandardError.ReadToEndAsync(iptal);
        _ = p.StandardOutput.ReadToEndAsync(iptal);
        await p.WaitForExitAsync(iptal);
        var hata = await hataGorevi;
        if (p.ExitCode != 0) log.LogWarning("{Arac} hata kodu {Kod}: {Hata}", arac, p.ExitCode, hata);
        return (p.ExitCode, hata.Trim());
    }

    public async Task AlAsync(string hedefDosya, CancellationToken iptal = default)
    {
        var (kod, hata) = await CalistirAsync("pg_dump", ["-d", Baglanti.Database!, "-Fc", "-f", hedefDosya], iptal);
        if (kod != 0)
        {
            if (File.Exists(hedefDosya)) File.Delete(hedefDosya);
            throw new InvalidOperationException($"Yedek alınamadı: {hata}");
        }
    }

    public async Task<bool> GecerliMiAsync(string dosya, CancellationToken iptal = default)
    {
        var yol = Arac("pg_restore") ?? throw new InvalidOperationException(KullanilamamaNedeni);
        var bilgi = new ProcessStartInfo(yol) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        bilgi.ArgumentList.Add("--list");
        bilgi.ArgumentList.Add(dosya);
        using var p = Process.Start(bilgi)!;
        var cikti = await p.StandardOutput.ReadToEndAsync(iptal);
        await p.StandardError.ReadToEndAsync(iptal);
        await p.WaitForExitAsync(iptal);
        return p.ExitCode == 0 && cikti.Contains("__EFMigrationsHistory");
    }

    private async Task KomutAsync(string veritabani, string sql, CancellationToken iptal)
    {
        var b = Baglanti;
        b.Database = veritabani;
        b.Pooling = false;
        await using var c = new NpgsqlConnection(b.ConnectionString);
        await c.OpenAsync(iptal);
        await using var k = new NpgsqlCommand(sql, c);
        await k.ExecuteNonQueryAsync(iptal);
    }

    public async Task<DogrulamaSonucu> DogrulaAsync(string dosya, CancellationToken iptal = default)
    {
        var gecici = $"sds_dogrulama_{Guid.NewGuid():N}"[..30];
        try
        {
            await KomutAsync("postgres", $"CREATE DATABASE \"{gecici}\" TEMPLATE template0 ENCODING 'UTF8'", iptal);
            var (kod, hata) = await CalistirAsync("pg_restore", ["--no-owner", "--no-privileges", "--exit-on-error", "-d", gecici, dosya], iptal);
            if (kod != 0) return new DogrulamaSonucu(false, null, [], $"Yedek açılamadı: {hata}");

            var b = Baglanti;
            b.Database = gecici;
            b.Pooling = false;
            await using var c = new NpgsqlConnection(b.ConnectionString);
            await c.OpenAsync(iptal);
            var tablolar = new Dictionary<string, long>();
            foreach (var (t, _, _) in YedekIcerigi.Tanimlar)
            {
                await using var k = new NpgsqlCommand($"SELECT to_regclass('public.\"{t}\"') IS NOT NULL", c);
                if (await k.ExecuteScalarAsync(iptal) is not true) continue;
                await using var say = new NpgsqlCommand($"SELECT count(*) FROM \"{t}\"", c);
                tablolar[t] = (long)(await say.ExecuteScalarAsync(iptal))!;
            }
            await using var s = new NpgsqlCommand("SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\" DESC LIMIT 1", c);
            var surum = (string?)await s.ExecuteScalarAsync(iptal);
            return new DogrulamaSonucu(true, surum, tablolar, null);
        }
        catch (Exception e) when (e is NpgsqlException or InvalidOperationException)
        {
            return new DogrulamaSonucu(false, null, [], e.Message);
        }
        finally
        {
            try { await KomutAsync("postgres", $"DROP DATABASE IF EXISTS \"{gecici}\" WITH (FORCE)", CancellationToken.None); }
            catch (Exception e) { log.LogWarning(e, "Geçici doğrulama veritabanı silinemedi: {Ad}", gecici); }
        }
    }

    public async Task GeriYukleAsync(string dosya, CancellationToken iptal = default)
    {
        NpgsqlConnection.ClearAllPools();
        var (kod, hata) = await CalistirAsync("pg_restore",
            ["--clean", "--if-exists", "--no-owner", "--no-privileges", "--single-transaction", "--exit-on-error", "-d", Baglanti.Database!, dosya], iptal);
        NpgsqlConnection.ClearAllPools();
        if (kod != 0) throw new InvalidOperationException($"Geri yükleme başarısız oldu, veritabanında değişiklik yapılmadı: {hata}");
    }
}

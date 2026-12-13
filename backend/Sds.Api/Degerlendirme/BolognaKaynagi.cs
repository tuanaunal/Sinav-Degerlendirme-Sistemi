using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Bologna sistemine ulaşılamadığında veya sayfa beklenen biçimde değilse; mesaj kullanıcıya gösterilir.</summary>
public class BolognaErisimHatasi(string mesaj, Exception? ic = null) : Exception(mesaj, ic);

/// <summary>Bologna sisteminden bir programın derslerini getirir (canlı aktarım). Testlerde sahte kaynakla değiştirilir.</summary>
public interface IBolognaKaynagi
{
    /// <summary>Bologna sunucusunun kök adresi (yalnızca bu sunucuya istek atılır).</summary>
    string Adres { get; }
    /// <summary>Programın dersleri; donem verilirse yalnızca o döneme ait yarıyıllar (güz: tek, bahar: çift).</summary>
    Task<List<BolognaDersVerisi>> DersleriGetirAsync(string programKodu, Donem? donem, ICollection<int> pcSiralari, CancellationToken iptal = default);
}

/// <summary>Bologna sistemi ayarları: kök adres ("Bologna:Adres").</summary>
public class BolognaAyarlari
{
    public string Adres { get; set; } = "https://bolognayeni.selcuk.edu.tr";
}

/// <summary>
/// Selçuk Üniversitesi Bologna Bilgi Paketi (bolognayeni.selcuk.edu.tr). Programın ders planı sayfasından ders kodu, adı, AKTS,
/// türü ve ayrıntı anahtarı; her dersin ayrıntısından yarıyıl, teorik/uygulama saati, öğrenme çıktıları ve ÖÇ–PÇ ilişki matrisi
/// okunur. Yönerge: "Bologna sisteminden ders ve öğrenme çıktılarının aktarılması". Okunan veri önizlenir; bölüm başkanı onaylamadan
/// hiçbir kayıt değişmez. İstekler yalnızca ayarlardaki Bologna sunucusuna gider; sonuç 10 dakika önbellekte tutulur.
/// </summary>
public class SelcukBolognaKaynagi(HttpClient http, IMemoryCache onbellek, BolognaAyarlari ayar, ILogger<SelcukBolognaKaynagi> gunluk) : IBolognaKaynagi
{
    public string Adres => ayar.Adres.TrimEnd('/');

    public async Task<List<BolognaDersVerisi>> DersleriGetirAsync(string programKodu, Donem? donem, ICollection<int> pcSiralari, CancellationToken iptal = default)
    {
        if (!BolognaSayfasi.ProgramKoduGecerli(programKodu)) throw new BolognaErisimHatasi("Bologna program kodu geçersiz.");
        var anahtar = $"bologna:{programKodu}:{donem}:{string.Join(",", pcSiralari.Order())}";
        if (onbellek.TryGetValue(anahtar, out List<BolognaDersVerisi>? hazir) && hazir is not null) return hazir;

        var liste = BolognaSayfasi.ListeAyristir(await GetirAsync($"{Adres}/{programKodu}/dersler", iptal));
        if (liste.Count == 0) throw new BolognaErisimHatasi($"Bologna'da \"{programKodu}\" programının ders planı bulunamadı. Program kodunu kontrol edin.");
        if (donem is { } d) liste = liste.Where(s => BolognaSayfasi.KoddanYariyil(s.Kod) is not { } y || BolognaAktarimServisi.YariyilDonemi(y) == d).ToList();

        var sinir = new SemaphoreSlim(6);
        var gorevler = liste.Select(async s =>
        {
            await sinir.WaitAsync(iptal);
            try { return BolognaSayfasi.DersVerisi(s, BolognaSayfasi.DetayAyristir(await GetirAsync($"{Adres}/ajax/ajax_course_details.php?hash={s.Anahtar}", iptal)), pcSiralari); }
            finally { sinir.Release(); }
        });
        var dersler = (await Task.WhenAll(gorevler)).ToList();
        if (donem is { } dn) dersler = dersler.Where(x => x.Yariyil is not { } y || BolognaAktarimServisi.YariyilDonemi(y) == dn).ToList();
        onbellek.Set(anahtar, dersler, TimeSpan.FromMinutes(10));
        gunluk.LogInformation("Bologna'dan {Sayi} ders okundu ({Program}, {Donem})", dersler.Count, programKodu, donem);
        return dersler;
    }

    private async Task<string> GetirAsync(string url, CancellationToken iptal)
    {
        try
        {
            using var yanit = await http.GetAsync(url, iptal);
            if (yanit.StatusCode == HttpStatusCode.NotFound) return "";
            yanit.EnsureSuccessStatusCode();
            return await yanit.Content.ReadAsStringAsync(iptal);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !iptal.IsCancellationRequested)
        {
            // Sunucunun güvenlik sertifikası doğrulanamıyorsa bağlantı bilerek kurulmaz; neden ayrıca yazılır
            if (e.InnerException is System.Security.Authentication.AuthenticationException)
                throw new BolognaErisimHatasi("Üniversitenin Bologna sitesinin güvenlik sertifikası geçersiz veya süresi dolmuş. Bu yüzden site şu an güvenle okunamıyor; " +
                                              "sertifika yenilenince düğme kendiliğinden çalışır. Beklemeden ilerlemek için aşağıdaki hazır listeyi veya Excel şablonunu kullanın.", e);
            throw new BolognaErisimHatasi("Bologna sistemine ulaşılamadı. Biraz sonra tekrar deneyin veya aşağıdaki hazır listeyi ya da Excel şablonunu kullanın.", e);
        }
    }
}

/// <summary>
/// Bologna Bilgi Paketi'nin sistemle gelen Excel kopyası. Siteye ulaşılamadığında bölüm başkanı canlı okuma yerine bunu kullanır;
/// tarihi ekranda yazılır, yalnızca ait olduğu programda sunulur ve aynı karşılaştırma/onay akışından geçer.
/// </summary>
public static class BolognaHazirListe
{
    public static string? Tarih(string? programKodu) => programKodu == Data.BaslangicVerisi.VarsayilanBolognaKodu ? "2026-12-09" : null;

    public static byte[] Icerik()
    {
        using var akis = typeof(BolognaHazirListe).Assembly.GetManifestResourceStream("bologna-hazir-liste.xlsx")!;
        using var ms = new MemoryStream();
        akis.CopyTo(ms);
        return ms.ToArray();
    }
}

/// <summary>Ders planındaki bir satır: ders kodu, adı, AKTS, türü ve ayrıntı anahtarı.</summary>
public record BolognaListeSatiri(string Kod, string Ad, string Koordinator, decimal? Akts, bool Secmeli, string Anahtar);

/// <summary>Ders ayrıntısı: yarıyıl, saatler, AKTS, öğrenme çıktıları ve her ÖÇ'nin ilişkili olduğu PÇ numaraları.</summary>
public record BolognaDetay(int? Yariyil, int? Teorik, int? Uygulama, decimal? Akts, List<string> Ciktilar, List<List<int>> Iliskiler);

/// <summary>Bologna Bilgi Paketi sayfalarının ayrıştırılması (sunucudan bağımsız; testlerde örnek HTML ile denenir).</summary>
public static partial class BolognaSayfasi
{
    private static readonly CultureInfo Tr = new("tr-TR");

    [GeneratedRegex(@"^[a-z0-9_\-]{3,120}$")]
    private static partial Regex ProgramKoduRegex();
    public static bool ProgramKoduGecerli(string? kod) => kod is not null && ProgramKoduRegex().IsMatch(kod);

    /// <summary>"https://bolognayeni.selcuk.edu.tr/teknoloji_fakultesi-bilgisayar_muhendisligi/dersler" veya yalnızca program kodu → program kodu.</summary>
    public static string? ProgramKodunuCoz(string? girdi, string bolognaAdresi)
    {
        var s = (girdi ?? "").Trim();
        if (s.Length == 0) return null;
        if (Uri.TryCreate(s, UriKind.Absolute, out var u))
        {
            if (!Uri.TryCreate(bolognaAdresi, UriKind.Absolute, out var kok) || !string.Equals(u.Host, kok.Host, StringComparison.OrdinalIgnoreCase)) return null;
            s = u.AbsolutePath.Trim('/').Split('/')[0];
        }
        s = s.ToLowerInvariant();
        return ProgramKoduGecerli(s) ? s : null;
    }

    private static string Temiz(string s) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(s, "<[^>]+>", " ")), @"\s+", " ").Trim();

    private static IEnumerable<string> Satirlar(string html) => Regex.Matches(html, @"<tr[^>]*>(.*?)</tr>", RegexOptions.Singleline).Select(m => m.Groups[1].Value);
    private static List<string> Hucreler(string satir) => Regex.Matches(satir, @"<t[dh][^>]*>(.*?)</t[dh]>", RegexOptions.Singleline).Select(m => m.Groups[1].Value).ToList();

    public static List<BolognaListeSatiri> ListeAyristir(string html)
    {
        var sonuc = new List<BolognaListeSatiri>();
        foreach (var tr in Satirlar(html))
        {
            var kod = Regex.Match(tr, @"course-code""?[^>]*>\s*([0-9A-Za-z]+)\s*<");
            var anahtar = Regex.Match(tr, @"data-hash=""([0-9a-fA-F]+)""");
            if (!kod.Success || !anahtar.Success) continue;
            var h = Hucreler(tr).Select(Temiz).ToList();
            if (h.Count < 5) continue;
            sonuc.Add(new BolognaListeSatiri(kod.Groups[1].Value.ToUpperInvariant(), h[1], h[2], Sayi(h[3]), h[4].Contains("Seçmeli", StringComparison.OrdinalIgnoreCase), anahtar.Groups[1].Value));
        }
        return sonuc;
    }

    public static BolognaDetay DetayAyristir(string html)
    {
        var tablolar = Regex.Matches(html, @"<table[^>]*>(.*?)</table>", RegexOptions.Singleline).Select(m => m.Groups[1].Value).ToList();
        string Bul(string anahtar, string? haric = null) =>
            tablolar.FirstOrDefault(t => t.Contains(anahtar, StringComparison.OrdinalIgnoreCase) && (haric is null || !t.Contains(haric))) ?? "";

        int? yariyil = null, teorik = null, uygulama = null;
        decimal? akts = null;
        var genel = Satirlar(Bul("Dersin Kodu")).Select(s => Hucreler(s).Select(Temiz).ToList()).ToList();
        var degerler = genel.FirstOrDefault(r => r.Count >= 4 && Regex.IsMatch(r[2], @"^\d+\s*/\s*\d+$"));
        if (degerler is not null)
        {
            yariyil = int.TryParse(degerler[0], out var y) ? y : null;
            var tu = degerler[2].Split('/');
            teorik = int.Parse(tu[0].Trim()); uygulama = int.Parse(tu[1].Trim());
            akts = Sayi(degerler[3]);
        }

        var ciktilar = Satirlar(Bul("Öğrenim Çıktıları", "P.Ç")).Select(s => Hucreler(s).Select(Temiz).ToList())
            .Where(r => r.Count >= 2 && r[1].Length > 0 && int.TryParse(r[0], out _)).Select(r => r[1]).ToList();
        if (ciktilar.Count == 0)
            ciktilar = Satirlar(Bul("ÖĞRENİM ÇIKTILARI", "P.Ç")).Select(s => Hucreler(s).Select(Temiz).ToList())
                .Where(r => r.Count >= 2 && r[1].Length > 0 && int.TryParse(r[0], out _)).Select(r => r[1]).ToList();

        // Matris: satırlar PÇ, sütunlar ÖÇ; işaretli onay kutusu ilişkiyi gösterir
        var iliskiler = Enumerable.Range(0, ciktilar.Count).Select(_ => new List<int>()).ToList();
        foreach (var tr in Satirlar(Bul("P.Ç 1")))
        {
            var pc = Regex.Match(tr, @"P\.Ç\s*(\d+)");
            if (!pc.Success) continue;
            var hucreler = Hucreler(tr).Skip(1).ToList();
            for (var i = 0; i < hucreler.Count && i < iliskiler.Count; i++)
                if (Regex.IsMatch(hucreler[i], @"<input[^>]*\bchecked\b")) iliskiler[i].Add(int.Parse(pc.Groups[1].Value));
        }
        return new BolognaDetay(yariyil, teorik, uygulama, akts, ciktilar, iliskiler);
    }

    /// <summary>Selçuk ders kodu düzeni: 3301 + yarıyıl + sıra (ör. 3301751 → 7. yarıyıl).</summary>
    public static int? KoddanYariyil(string kod) => kod.Length == 7 && char.IsDigit(kod[4]) && kod[4] is >= '1' and <= '8' ? kod[4] - '0' : null;

    /// <summary>
    /// Bologna satırı ve ayrıntısından sistemdeki ders verisi. Ders adı Bologna'daki büyük harften Türkçe başlık biçimine çevrilir;
    /// ulusal kredi = teorik + uygulama / 2; matriste ilişki düzeyi olmadığı için her ÖÇ'nin ilk ilişkili PÇ'si 4 (yüksek), diğerleri
    /// 3 (orta) sayılır. Bölümde tanımlı olmayan PÇ numaraları atlanır.
    /// </summary>
    public static BolognaDersVerisi DersVerisi(BolognaListeSatiri s, BolognaDetay d, ICollection<int> pcSiralari)
    {
        var ciktilar = d.Ciktilar.Select((a, i) =>
        {
            var pcler = (i < d.Iliskiler.Count ? d.Iliskiler[i] : []).Where(pcSiralari.Contains).ToList();
            return new BolognaCiktiVerisi(i + 1, a.Length > 500 ? a[..497] + "…" : a, pcler.Select((p, k) => (p, k)).ToDictionary(x => x.p, x => x.k == 0 ? 4 : 3));
        }).ToList();
        var kredi = d.Teorik is { } t && d.Uygulama is { } u ? t + u / 2m : (decimal?)null;
        return new BolognaDersVerisi(s.Kod, Baslik(s.Ad), d.Yariyil ?? KoddanYariyil(s.Kod), kredi, d.Akts ?? s.Akts, d.Teorik, d.Uygulama, s.Secmeli, ciktilar,
            s.Koordinator is { Length: > 0 } k ? k : null);
    }

    /// <summary>"VERi HABERLEŞMESi VE AĞLAR" → "Veri Haberleşmesi ve Ağlar".</summary>
    public static string Baslik(string ad)
    {
        var kelimeler = ad.ToLower(Tr).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(k => k[..1].ToUpper(Tr) + k[1..]);
        return string.Join(' ', kelimeler).Replace("Ve ", "ve ").Replace(" İle ", " ile ");
    }

    private static decimal? Sayi(string s) => decimal.TryParse(s.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
}

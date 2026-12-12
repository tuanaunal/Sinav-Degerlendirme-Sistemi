using System.Reflection;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme.Raporlama;

/// <summary>
/// Biçimden bağımsız rapor modeli. Yönerge: "Raporlar PDF, Excel ve Word olarak indirilebilir. Rapor üst bilgisinde yıl, dönem,
/// bölüm, ders, öğretim elemanı, sınav türü ve rapor tarihi bulunur; değerler ekrandakilerle aynı olmalıdır."
/// Rapor içeriği bir kez (ekranın kullandığı analiz servislerinden) üretilir; üç biçim de aynı modeli çizer. Böylece PDF, Word ve
/// Excel'deki sayılar birbirinin ve ekranın aynısıdır.
/// </summary>
public record RaporBelgesi(string Baslik, RaporUstBilgisi UstBilgi, List<RaporBolumu> Bolumler, string DosyaAdi, bool Yatay = false, string? AltNot = null,
    List<RaporImzasi>? Imzalar = null);

/// <summary>Her raporda aynı olan üst bilgi.</summary>
public record RaporUstBilgisi(string AkademikYil, string Donem, string Fakulte, string Bolum, string Ders, string OgretimElemani, string SinavTuru, DateTime RaporTarihi)
{
    public const string Kurum = "SELÇUK ÜNİVERSİTESİ";
    public const string TumBolumler = "Tüm bölümler";

    /// <summary>Ders kaydından üst bilgi. Ders; Bolum.Fakulte ve Egitmenler.Kullanici yüklenmiş olmalıdır.</summary>
    public static RaporUstBilgisi Olustur(Ders ders, string sinavTuru, DateTime? tarih = null) => new(
        ders.AkademikYil, ders.Donem == Domain.Donem.Guz ? "Güz" : "Bahar", ders.Bolum?.Fakulte?.Ad ?? "", ders.Bolum?.Ad ?? "",
        $"{ders.Kod} {ders.Ad} ({(ders.OgretimTuru == OgretimTuru.IkinciOgretim ? "İÖ" : "NÖ")})",
        string.Join(", ", ders.Egitmenler.OrderBy(e => e.Gorev).Select(e => e.Kullanici.TamAd)), sinavTuru, tarih ?? DateTime.Now);

    /// <summary>Üst bilgi tablosunun alanları (her biçimde aynı sırada).</summary>
    public List<(string Ad, string Deger)> Alanlar() =>
    [
        ("Akademik Yıl", AkademikYil), ("Dönem", Donem), ("Fakülte", Fakulte), ("Bölüm", Bolum), ("Ders", Ders),
        ("Öğretim Elemanı", OgretimElemani), ("Sınav Türü", SinavTuru), ("Rapor Tarihi", RaporTarihi.ToString("d.MM.yyyy HH:mm", ResmiFormUretici.Tr)),
    ];

    /// <summary>Başlık satırları: T.C. / üniversite / fakülte / bölüm.</summary>
    public List<string> KurumSatirlari() =>
        new[] { "T.C.", Kurum, Fakulte.ToUpper(ResmiFormUretici.Tr), Bolum is "" or TumBolumler ? "" : $"{Bolum.ToUpper(ResmiFormUretici.Tr)} BÖLÜMÜ" }
            .Where(s => s.Length > 0).ToList();
}

public record RaporBolumu(string Baslik, List<RaporOgesi> Ogeler);

public abstract record RaporOgesi;

/// <summary>Düz metin; Kucuk: açıklama notu (küçük, italik).</summary>
public record RaporParagrafi(string Metin, bool Kucuk = false) : RaporOgesi;

/// <summary>Ad–değer çiftleri (iki çift yan yana çizilir).</summary>
public record RaporBilgileri(List<(string Ad, string Deger)> Ciftler) : RaporOgesi;

/// <summary>Tablo. Genislikler: göreli sütun genişlikleri (verilmezse eşit).</summary>
public record RaporTablosu(string[] Basliklar, List<string[]> Satirlar, float[]? Genislikler = null, string? BosMetin = null) : RaporOgesi;

/// <summary>
/// Sütun grafiği. Veri: etiket ve değer; Yuzde: değerler 0-100 arası başarı oranıdır. Esik: kesik çizgiyle gösterilen hedef.
/// </summary>
public record RaporGrafigi(string Baslik, List<(string Etiket, decimal Deger)> Veri, bool Yuzde = false, decimal? Esik = null);

/// <summary>Yan yana çizilen grafikler. Üç biçimde de aynı görünür (Word ve Excel'e resim olarak eklenir).</summary>
public record RaporGrafikleri(params RaporGrafigi[] Grafikler) : RaporOgesi;

public enum RaporBicimi { Pdf, Word, Excel }

public static class RaporBicimleri
{
    /// <summary>"pdf", "docx"/"word", "xlsx"/"excel"; tanınmazsa null.</summary>
    public static RaporBicimi? Coz(string? bicim, RaporBicimi varsayilan = RaporBicimi.Pdf) => bicim?.Trim().ToLowerInvariant() switch
    {
        null or "" => varsayilan,
        "pdf" => RaporBicimi.Pdf,
        "docx" or "word" => RaporBicimi.Word,
        "xlsx" or "excel" => RaporBicimi.Excel,
        _ => null,
    };

    public const string Hata = "Rapor biçimi pdf, docx veya xlsx olmalıdır.";

    public static string Mime(RaporBicimi b) => b switch
    {
        RaporBicimi.Pdf => "application/pdf",
        RaporBicimi.Word => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        _ => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    };

    public static string Uzanti(RaporBicimi b) => b switch { RaporBicimi.Pdf => "pdf", RaporBicimi.Word => "docx", _ => "xlsx" };

    internal static byte[]? Logo()
    {
        using var akis = Assembly.GetExecutingAssembly().GetManifestResourceStream("selcuk-logo.png");
        if (akis is null) return null;
        using var ms = new MemoryStream();
        akis.CopyTo(ms);
        return ms.ToArray();
    }
}

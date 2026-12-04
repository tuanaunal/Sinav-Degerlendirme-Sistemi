using System.Text.RegularExpressions;

namespace Sds.Api.YapayZeka;

/// <summary>
/// Yapay zekâya gönderilecek metindeki kişisel verileri takma adlarla değiştirir ve yanıtta geri açar. Yönerge: "Yapay zekâya
/// gönderilen veriler kimliksizleştirilir, onaysız kişisel veri aktarılmaz."
/// Bilinen kişiler (öğrenci adı ve numarası) <see cref="Ekle"/> ile tanıtılır; ayrıca tanıtılmamış öğrenci numarası
/// (9-12 haneli sayı), T.C. kimlik numarası benzeri 11 haneli sayılar ve e-posta adresleri kalıpla yakalanır.
/// </summary>
public partial class Kimliksizlestirici
{
    private readonly Dictionary<string, string> gercektenTakmaya = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> takmadanGercege = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> sayaclar = new();

    /// <summary>Gönderilen son metinde maskelenen değer sayısı.</summary>
    public int MaskelenenSayisi { get; private set; }

    /// <summary>Bir öğrenciyi tanıtır: numarası ve adı aynı takma ada ([OGRENCI_n]) bağlanır.</summary>
    public string OgrenciEkle(string ogrenciNo, string? adSoyad)
    {
        if (gercektenTakmaya.TryGetValue(ogrenciNo, out var mevcut)) return mevcut;
        var takma = YeniTakma("OGRENCI");
        Bagla(ogrenciNo, takma);
        if (!string.IsNullOrWhiteSpace(adSoyad)) Bagla(adSoyad.Trim(), takma + "_AD");
        return takma;
    }

    /// <summary>Herhangi bir kişisel değeri (ör. öğretim elemanı adı) verilen türde takma adla tanıtır.</summary>
    public string Ekle(string deger, string tur)
    {
        deger = deger.Trim();
        if (gercektenTakmaya.TryGetValue(deger, out var mevcut)) return mevcut;
        var takma = YeniTakma(tur);
        Bagla(deger, takma);
        return takma;
    }

    /// <summary>Tanıtılan değerleri (uzundan kısaya) ve kalıplara uyan kişisel verileri takma adlarla değiştirir.</summary>
    public string Maskele(string metin)
    {
        var sayi = 0;
        foreach (var (gercek, takma) in gercektenTakmaya.OrderByDescending(x => x.Key.Length))
        {
            var desen = new Regex($@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(gercek)}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            metin = desen.Replace(metin, _ => { sayi++; return takma; });
        }
        metin = EpostaDeseni().Replace(metin, m => { sayi++; return Ekle(m.Value, "EPOSTA"); });
        metin = NumaraDeseni().Replace(metin, m =>
        {
            sayi++;
            return m.Value.Length == 11 ? Ekle(m.Value, "KIMLIKNO") : OgrenciEkle(m.Value, null);
        });
        MaskelenenSayisi = sayi;
        return metin;
    }

    /// <summary>Yanıttaki takma adları gerçek değerlere çevirir (uzundan kısaya, böylece [OGRENCI_1_AD] doğru açılır).</summary>
    public string GeriAc(string metin)
    {
        foreach (var (takma, gercek) in takmadanGercege.OrderByDescending(x => x.Key.Length))
            metin = metin.Replace(takma, gercek, StringComparison.Ordinal);
        return metin;
    }

    private string YeniTakma(string tur)
    {
        sayaclar[tur] = sayaclar.GetValueOrDefault(tur) + 1;
        return $"[{tur}_{sayaclar[tur]}]";
    }

    private void Bagla(string gercek, string takma)
    {
        gercektenTakmaya[gercek] = takma;
        takmadanGercege[takma] = gercek;
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex EpostaDeseni();

    /// <summary>9-12 haneli, başka rakama bitişik olmayan sayı (öğrenci no veya kimlik no). Takma adların içindeki sayılara dokunmaz.</summary>
    [GeneratedRegex(@"(?<![\d_\[])\d{9,12}(?![\d\]])")]
    private static partial Regex NumaraDeseni();
}

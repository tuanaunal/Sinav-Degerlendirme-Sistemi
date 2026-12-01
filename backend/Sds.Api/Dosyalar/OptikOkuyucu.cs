using System.Text;
using System.Text.RegularExpressions;
using Sds.Api.Domain;

namespace Sds.Api.Dosyalar;

/// <summary>Optik dosyadaki bir satır.</summary>
public record OptikSatir(
    int SatirNo,
    string OgrenciNo,
    string AdSoyad,
    char? Kitapcik,
    char? SinavTuru,
    string Cevaplar,
    bool CevapAnahtariMi);

public record OptikOkumaSonucu(
    string Kodlama,
    List<OptikSatir> Satirlar,
    List<string> Uyarilar)
{
    public IEnumerable<OptikSatir> Ogrenciler => Satirlar.Where(s => !s.CevapAnahtariMi);
    public IEnumerable<OptikSatir> CevapAnahtarlari => Satirlar.Where(s => s.CevapAnahtariMi);

    /// <summary>En uzun cevap dizisi; cevap anahtarı girilmeden önce soru sayısı tahmini olarak kullanılır.</summary>
    public int TahminiSoruSayisi => Satirlar.Count == 0 ? 0 : Satirlar.Max(s => s.Cevaplar.TrimEnd().Length);
}

public class DosyaOkumaHatasi(string mesaj) : Exception(mesaj);

/// <summary>
/// Optik okuyucunun ürettiği sabit genişlikli metin dosyasını, yöneticinin tanımladığı alan indislerine göre ayrıştırır.
/// Düzen değişirse kod değil yalnızca Optik Form Ayarları güncellenir.
/// </summary>
public static partial class OptikOkuyucu
{
    static OptikOkuyucu() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Kitapçık türü olarak kabul edilen harfler.</summary>
    public const string KitapcikHarfleri = "ABCDE";
    /// <summary>Cevap alanında beklenen karakterler: şıklar, boş (' ') ve birden fazla işaret ('*').</summary>
    public const string CevapKarakterleri = "ABCDE *";

    // Kağıtların bu oranından fazlasında düzensizlik varsa dosya seçili optik form düzenine uymuyor sayılır.
    // Doğru düzende düzensizlik nadirdir (ör. ilk soruyu boş bırakan öğrenci); kayık düzende neredeyse her kağıtta görülür.
    private const double DuzensizKagitSiniri = 0.4;

    public static OptikOkumaSonucu Oku(byte[] icerik, IReadOnlyCollection<OptikFormAlani> alanlar)
    {
        if (icerik.Length == 0) throw new DosyaOkumaHatasi("Optik dosyası boş.");
        if (icerik.Take(4096).Contains((byte)0))
            throw new DosyaOkumaHatasi("Bu dosya bir metin dosyası değil. Optik okuyucunun ürettiği .txt dosyasını yükleyin.");

        var (metin, kodlama) = Coz(icerik);

        Aralik Al(OptikAlan a) => alanlar.FirstOrDefault(x => x.Alan == a) is { } x
            ? new Aralik(x.Baslangic, x.Bitis)
            : throw new DosyaOkumaHatasi($"Seçilen optik şablonda {a} alanı tanımlı değil.");
        var no = Al(OptikAlan.OgrenciNo);
        var ad = Al(OptikAlan.AdSoyad);
        var kitapcik = Al(OptikAlan.KitapcikTuru);
        var tur = Al(OptikAlan.SinavTuru);
        var cevap = Al(OptikAlan.Cevaplar);

        var satirlar = new List<OptikSatir>();
        var uyarilar = new List<string>();
        var gecersizKitapcik = new Dictionary<int, char>(); // satır no → okunan harf
        var satirNo = 0;
        foreach (var hamSatir in metin.Split('\n'))
        {
            satirNo++;
            var satir = hamSatir.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(satir)) continue;

            if (satir.Length <= cevap.Baslangic)
            {
                uyarilar.Add($"{satirNo}. satır cevap alanına ulaşmayacak kadar kısa ({satir.Length} karakter); atlandı.");
                continue;
            }

            var ogrenciNo = no.Kes(satir).Trim();
            var kitapcikHarfi = Karakter(kitapcik.Kes(satir));
            var adSoyad = Metin.AdSoyad(ad.Kes(satir));
            // Öğretim üyesinin optiğe okuttuğu cevap anahtarı kağıdı: numara sıfırlarla ya da ad "CEVAP ANAHTARI"
            var anahtarMi = (ogrenciNo.Length > 0 && ogrenciNo.All(c => c == '0')) ||
                            Metin.Anahtar(adSoyad).StartsWith("cevapanahtari");

            satirlar.Add(new OptikSatir(
                satirNo,
                ogrenciNo,
                adSoyad,
                kitapcikHarfi is { } kh && KitapcikHarfleri.Contains(kh) ? kh : null, // geçersiz harf boş sayılır, öğretim üyesi seçer
                Karakter(tur.Kes(satir)),
                cevap.Kes(satir).ToUpperInvariant(),
                anahtarMi));

            if (!anahtarMi && ogrenciNo.Length > 0 && !ogrenciNo.All(char.IsDigit))
                uyarilar.Add($"{satirNo}. satırdaki öğrenci numarası rakam dışı karakter içeriyor: \"{ogrenciNo}\".");
            if (!anahtarMi && kitapcikHarfi is { } h && !KitapcikHarfleri.Contains(h))
                gecersizKitapcik[satirNo] = h;
        }

        if (satirlar.Count == 0)
            throw new DosyaOkumaHatasi("Optik dosyasında okunabilir satır bulunamadı. Seçilen optik şablonun doğru olduğunu kontrol edin.");
        if (!satirlar.Any(s => !s.CevapAnahtariMi))
            throw new DosyaOkumaHatasi("Optik dosyasında öğrenci satırı bulunamadı.");

        SablonUyumunuDenetle(satirlar.Where(s => !s.CevapAnahtariMi).ToList(), gecersizKitapcik, uyarilar);

        var bosNo = satirlar.Count(s => !s.CevapAnahtariMi && s.OgrenciNo.Length == 0);
        if (bosNo > 0) uyarilar.Add($"{bosNo} kağıtta öğrenci numarası kodlanmamış; eşleştirme adımında elle eşleştirilebilir.");
        var bosKitapcik = satirlar.Count(s => !s.CevapAnahtariMi && s.Kitapcik is null) - gecersizKitapcik.Count;
        if (bosKitapcik > 0) uyarilar.Add($"{bosKitapcik} kağıtta kitapçık türü boş bırakılmış.");

        return new OptikOkumaSonucu(kodlama, satirlar, uyarilar);
    }

    /// <summary>
    /// Dosya seçili optik form düzenine uymuyorsa (alanlar kaymışsa) isimdeki harfler ve boşluklar kitapçık veya cevap
    /// alanına düşer ve dosya sessizce yanlış okunur. Her kağıtta düzensizlik aranır: geçersiz kitapçık harfi, boşlukla
    /// başlayan cevaplar, şık olmayan karakter, cevapların ortasında uzun boşluk, harf içeren numara. Düzensiz kağıt oranı
    /// yüksekse dosya reddedilir; tek tük düzensizlikler uyarı olarak bildirilir.
    /// </summary>
    private static void SablonUyumunuDenetle(List<OptikSatir> ogrenciler, Dictionary<int, char> gecersizKitapcik, List<string> uyarilar)
    {
        if (ogrenciler.Count == 0) return;
        var bosBaslayan = new List<OptikSatir>();
        var sikDisi = new List<char>();
        var sikDisiKagit = 0;
        var aradaBosluk = 0;
        var harfliNumara = 0;
        var duzensiz = 0;
        foreach (var o in ogrenciler)
        {
            var cevap = o.Cevaplar.TrimEnd();
            var gecersiz = cevap.Where(c => !CevapKarakterleri.Contains(c)).ToList();
            var bas = cevap.StartsWith(' ');
            var arada = UzunBosluk().IsMatch(cevap);
            var harf = o.OgrenciNo.Any(char.IsLetter);
            if (bas) bosBaslayan.Add(o);
            if (gecersiz.Count > 0) { sikDisi.AddRange(gecersiz); sikDisiKagit++; }
            if (arada) aradaBosluk++;
            if (harf) harfliNumara++;
            if (gecersizKitapcik.ContainsKey(o.SatirNo) || bas || gecersiz.Count > 0 || arada || harf) duzensiz++;
        }

        static string Ornek(IEnumerable<char> k) =>
            string.Join(", ", k.Distinct().Take(5).Select(c => char.IsWhiteSpace(c) ? "boşluk" : c.ToString()));

        if (duzensiz >= Math.Max(2, ogrenciler.Count * DuzensizKagitSiniri))
        {
            var bulgular = new List<string>();
            if (gecersizKitapcik.Count > 0) bulgular.Add($"{gecersizKitapcik.Count} kağıtta kitapçık türü A–E dışında ({Ornek(gecersizKitapcik.Values)})");
            if (bosBaslayan.Count > 0) bulgular.Add($"{bosBaslayan.Count} kağıtta cevap alanı boşlukla başlıyor");
            if (sikDisiKagit > 0) bulgular.Add($"{sikDisiKagit} kağıtta cevap alanında şık olmayan karakter var ({Ornek(sikDisi)})");
            if (aradaBosluk > 0) bulgular.Add($"{aradaBosluk} kağıtta cevapların arasında uzun boşluk var");
            if (harfliNumara > 0) bulgular.Add($"{harfliNumara} kağıtta öğrenci numarası harf içeriyor");
            throw new DosyaOkumaHatasi(
                $"Optik dosyası, seçilen optik şablonun düzenine uymuyor; {ogrenciler.Count} kağıdın {duzensiz} tanesinde alanlar beklenen yerde değil: " +
                string.Join("; ", bulgular) + ". Dosyanız başka bir optik formla basılmış olabilir: listeden doğru optik şablonu seçin; uygun şablon yoksa sistem yöneticisi Optik Form Ayarları'ndan ekleyebilir.");
        }

        if (gecersizKitapcik.Count > 0)
            uyarilar.Add($"{gecersizKitapcik.Count} kağıtta kitapçık türü geçersiz ({Ornek(gecersizKitapcik.Values)}); boş sayıldı, eşleştirme adımında seçebilirsiniz.");
        if (sikDisi.Count > 0)
            uyarilar.Add($"Cevap alanında şık olmayan {sikDisi.Count} karakter var ({Ornek(sikDisi)}); bu cevaplar yanlış sayılır.");
    }

    /// <summary>Cevapların arasında 4 veya daha fazla ardışık boşluk (alan bir isim parçasıyla başlıyor demektir).</summary>
    [GeneratedRegex(@"\S {4,}\S")]
    private static partial Regex UzunBosluk();

    /// <summary>
    /// Türkçe karakterlerin doğru okunması için kodlama tespiti: geçerli UTF-8 ise UTF-8,
    /// değilse optik okuyucuların varsayılanı Windows-1254 (Türkçe).
    /// </summary>
    private static (string Metin, string Kodlama) Coz(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
            return (Encoding.UTF8.GetString(b, 3, b.Length - 3), "UTF-8");
        try
        {
            var utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(b);
            return (utf8, b.Any(x => x >= 0x80) ? "UTF-8" : "ASCII");
        }
        catch (DecoderFallbackException)
        {
            return (Encoding.GetEncoding(1254).GetString(b), "Windows-1254 (Türkçe)");
        }
    }

    private static char? Karakter(string s)
    {
        var t = s.Trim().ToUpperInvariant();
        return t.Length == 0 ? null : t[0];
    }

    /// <summary>0 tabanlı, bitiş dahil aralık; Bitiş null ise satır sonuna kadar.</summary>
    private readonly record struct Aralik(int Baslangic, int? Bitis)
    {
        public string Kes(string satir)
        {
            if (Baslangic >= satir.Length) return "";
            var son = Bitis is null ? satir.Length - 1 : Math.Min(Bitis.Value, satir.Length - 1);
            return satir.Substring(Baslangic, son - Baslangic + 1);
        }
    }
}

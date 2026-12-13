using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Sds.Api.Controllers;

namespace Sds.Api.Degerlendirme;

/// <summary>Taslaktaki bir sayının denetimi: metindeki ifade, yazılan ve analizdeki gerçek değer.</summary>
public record TaslakDenetimi(string Ifade, decimal Yazilan, decimal? Gercek, bool Tutarli);

/// <summary>Denetlenmiş taslak: metin, dayanakları, metinden okunan sayıların denetimi ve tutarsızlık açıklamaları.</summary>
public record DenetlenmisTaslak(string Metin, List<OneriDayanagi> Dayanaklar, List<TaslakDenetimi> MetinDenetimleri, List<string> Tutarsizliklar);

/// <summary>
/// "Sınavın Değerlendirmesi" metninin yapay zekâ taslağı. Yönerge (madde 4–5, kabul kriteri K8): yapay zekâ başarı verilerine
/// dayanır, öneride bulunur, nihai karar öğretim elemanınındır; önerileri gerçek sayısal analizlerle tutarlıdır. Bu yüzden taslak
/// iki yoldan denetlenir: (1) yapay zekânın ayrı alanlarda verdiği dayanak sayıları, (2) metnin içinde geçen soru/çıktı yüzdeleri,
/// ortalama, medyan, standart sapma ve sınav başarı oranı. Taslak kaydedilmez; öğretim elemanı düzenleyip kendisi kaydeder.
/// </summary>
public static class DegerlendirmeTaslagi
{
    public const string Amac = "Değerlendirme taslağı";
    private static readonly CultureInfo Tr = new("tr-TR");

    public const string Talimat = """
        Sen bir ölçme-değerlendirme uzmanısın. Bir sınavın analiz verilerinden, üniversitenin "Sınav Başarısı Analiz ve
        Değerlendirme Formu"nun "Sınavın Değerlendirmesi" bölümü için öğretim elemanı adına resmî bir değerlendirme metni taslağı yaz.
        Kurallar:
        - Yalnızca verilen sayılara dayan; sayı uydurma. Yüzdeleri en fazla bir ondalıkla, Türkçe ondalık virgülüyle yaz (ör. %54,1).
        - Metin 5 paragraf olsun ve sırayla şu konuları ele alsın: (1) sınavın genel başarı durumu: katılım, ortalama, medyan,
          standart sapma ve başarı oranı; (2) öğrencilerin zorlandığı konular: en zor sorular, soru metni veya ilgili öğrenme çıktısı
          verildiyse hangi konuyu ölçtükleri, dikkat çeken şık dağılımları ve olası cevap anahtarı / ifade sorunları; (3) başarılı
          olunan öğrenme çıktıları; (4) eksik kalan kazanımlar: eşiğin altında kalan çıktılar (yoksa bunu belirt, en düşük çıktıyı yaz);
          (5) öğretim sürecine yönelik kısa, uygulanabilir iyileştirme önerileri.
        - Soru numaralarını S5, çıktıları ÖÇ3 biçiminde yaz. Bir soru veya çıktının yüzdesini verirken numarasının hemen ardından yaz
          (ör. "S10 (%2,6)", "ÖÇ4 başarısı %33,6").
        - Öğrenci adı veya numarası yazma; birinci tekil şahıs kullanma ("…gözlenmiştir", "…önerilmektedir" gibi edilgen ve resmî dil).
        - Metinde kullandığın her önemli sayıyı "dayanaklar" listesine de ekle. Dayanak türleri: soruBasari (soruNo), sikOrani
          (soruNo, sik), guclik (soruNo), ayirtEdicilik (soruNo), ciktiBasari (ciktiNo), sinavBasari, ortalama. Kullanılmayan alanları
          0 veya "" bırak. Güçlük ve ayırt edicilik indekslerini veride yazdığı gibi iki ondalıkla yaz.
        """;

    /// <summary>
    /// Gemini bazen geçerli bir yanıt içinde metni cümlenin ortasında bırakır ("… ÖÇ3'te ("). Tamamlanmış metin cümle sonu işaretiyle
    /// biter; bitmiyorsa yanıt bir kez daha istenir.
    /// </summary>
    public static bool MetinTamMi(string metin) => Regex.IsMatch(metin, @"[.!?…][""'”’)\]]*\s*$");

    /// <summary>Yapay zekâ bazen "%78.3" yazar; metinler raporlardaki gibi Türkçe ondalık virgülüyle saklanır. Tarihlere dokunmaz.</summary>
    public static string TurkceOndalik(string metin) => Regex.Replace(metin, @"(?<![\d.,])(\d{1,3})\.(\d{1,2})(?!\d|[.,]\d)", "$1,$2");

    public static JsonObject Sema()
    {
        // Dayanak öğesi iyileştirme önerileriyle aynı yapıdadır (aynı denetimden geçer)
        var dayanak = OneriUretici.Sema()["properties"]!["oneriler"]!["items"]!["properties"]!["dayanaklar"]!.DeepClone();
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["metin"] = new JsonObject { ["type"] = "string" }, ["dayanaklar"] = dayanak },
            ["required"] = new JsonArray("metin", "dayanaklar"),
            ["additionalProperties"] = false,
        };
    }

    /// <summary>Deneme sağlayıcısı için yerel taslak (yapay zekâ değildir): istatistiklerden üretilen otomatik metin.</summary>
    public static string KuralTabanli(SinavAnaliziYaniti a) =>
        new JsonObject { ["metin"] = ResmiFormUretici.OtomatikDegerlendirme(a), ["dayanaklar"] = new JsonArray() }.ToJsonString();

    /// <summary>Yanıtı okur, dayanakları ve metindeki sayıları gerçek analizle karşılaştırır.</summary>
    public static DenetlenmisTaslak Denetle(string json, SinavAnaliziYaniti a)
    {
        JsonNode? kok;
        try { kok = JsonNode.Parse(json); }
        catch (JsonException) { throw new YapayZeka.YzHatasi("Yapay zekâ yanıtı geçerli JSON değil; tekrar deneyin."); }
        var metin = TurkceOndalik((kok?["metin"]?.GetValue<string>() ?? "").Trim());
        if (metin.Length == 0) throw new YapayZeka.YzHatasi("Yapay zekâ boş bir taslak döndürdü; tekrar deneyin.");
        if (metin.Length > 4000) metin = metin[..4000];

        var dayanaklar = new List<OneriDayanagi>();
        foreach (var d in (kok?["dayanaklar"] as JsonArray ?? []).OfType<JsonObject>())
        {
            try
            {
                int? Sayi(string ad) => d[ad]?.GetValue<int>() is int v && v > 0 ? v : null;
                var sik = (d["sik"]?.GetValue<string>() ?? "").Trim();
                dayanaklar.Add(OneriUretici.Denetle(new OneriDayanagi(d["tur"]?.GetValue<string>() ?? "", Sayi("soruNo"), Sayi("ciktiNo"),
                    sik.Length == 0 ? null : sik, d["deger"]?.GetValue<decimal>() ?? 0), a));
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException) { }
        }

        var denetimler = MetinDenetimi(metin, a);
        var tutarsizliklar = dayanaklar.Where(d => !d.Tutarli).Select(d => d.GercekDeger is { } g
                ? $"{OneriUretici.DayanakMetni(d)} denmiş, analizde {g.ToString("0.##", Tr)}" : $"{OneriUretici.DayanakMetni(d)}: analizde böyle bir değer yok")
            .Concat(denetimler.Where(x => !x.Tutarli).Select(x => x.Gercek is { } g
                ? $"Metinde \"{x.Ifade}\" yazıyor, analizde {g.ToString("0.##", Tr)}" : $"Metinde \"{x.Ifade}\" yazıyor, analizde böyle bir soru/çıktı yok"))
            .Distinct().ToList();
        return new DenetlenmisTaslak(metin, dayanaklar, denetimler, tutarsizliklar);
    }

    // Sayı: 54 / 54,1 / 54.1
    private const string Sayi = @"(\d{1,3}(?:[.,]\d{1,2})?)";
    // Yüzdenin ardından "ile S5" / "ile ÖÇ3" geliyorsa yüzde sonraki soruya/çıktıya aittir ("%84,1 ile S1")
    // ("%25,5 oranı ile ÖÇ3" ve "%12,0 oranıyla S16" de aynı: "-yla/-la" ile biten bağlaç)
    private const string Baglac = @"(?:'\p{L}+)?(?:\s+oran\p{L}*)?\s+(?:ile|\p{L}+y?l[ae])\s+";
    private const string SonrakineAitDegil = @"(?![.,]?\d)(?!" + Baglac + @"(?:S\d|ÖÇ\s?\d))";
    // Eşik değeri bir oran değildir: "%50'nin altında kalan", "%50 başarı eşiğinin" denetlenmez
    private const string EsikDegil = @"(?![.,]?\d)(?!'?\p{L}*\s+(?:başarı\s+)?(?:eşi|sınır|altında|altına|üzerinde|üstünde))";
    // Soru veya çıktı numarasından sonra, başka bir soru/çıktı numarası ya da satır sonu gelmeden yazılan ilk yüzde ("S10 (%2,6)")
    private static readonly Regex SoruYuzde = new(@"\bS(\d{1,3})\b(?:(?!\bS\d|ÖÇ\s?\d)[^\n%]){0,60}%\s?" + Sayi + SonrakineAitDegil + EsikDegil, RegexOptions.Compiled);
    internal static readonly Regex CiktiYuzde = new(@"ÖÇ\s?(\d{1,2})\b(?:(?!\bS\d|ÖÇ\s?\d)[^\n%]){0,60}%\s?" + Sayi + SonrakineAitDegil + EsikDegil, RegexOptions.Compiled);
    // Yüzde önce, numara sonra: "%84,1 ile S1", "%45,3 ile ÖÇ4"
    private static readonly Regex YuzdeIleSoru = new(@"%\s?" + Sayi + Baglac + @"S(\d{1,3})\b", RegexOptions.Compiled);
    internal static readonly Regex YuzdeIleCikti = new(@"%\s?" + Sayi + Baglac + @"ÖÇ\s?(\d{1,2})\b", RegexOptions.Compiled);
    internal static readonly Regex Ortalama = new(@"\bortalama(?:sı)?\b[^\d\n%]{0,25}" + Sayi, RegexOptions.Compiled | RegexOptions.IgnoreCase);
    internal static readonly Regex Medyan = new(@"\bmedyan(?:ı)?\b[^\d\n%]{0,25}" + Sayi, RegexOptions.Compiled | RegexOptions.IgnoreCase);
    internal static readonly Regex Sapma = new(@"\bstandart sapma(?:sı)?\b[^\d\n%]{0,25}" + Sayi, RegexOptions.Compiled | RegexOptions.IgnoreCase);
    internal static readonly Regex BasariOrani = new(@"(?<!(?:\bS\d{1,3}|ÖÇ\s?\d{1,2})[^\n]{0,40})\b(?:başarı|geçme)\s+oranı\b[^\d\n%]{0,25}%\s?" + Sayi + EsikDegil,
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "ortalaması 100 üzerinden 62,7" gibi ölçek ifadeleri özet sayısı sanılmasın diye özet denetiminden önce çıkarılır
    internal static readonly Regex Olcek = new(@"\(?\s*100\s+(?:puan\s+)?üzerinden\s*\)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex CiktiNo = new(@"ÖÇ\s?(\d{1,2})\b", RegexOptions.Compiled);
    private static readonly Regex CumleSonu = new(@"[.!?]\s|\n", RegexOptions.Compiled);

    /// <summary>
    /// Verilen konumdan önce aynı cümlede anılan çıktılar. "ÖÇ4 ve ÖÇ5 … bu iki çıktının başarı oranı %75" cümlesindeki oran genel
    /// başarı oranı değil, o çıktıların başarısıdır.
    /// </summary>
    internal static List<int> CumledekiCiktilar(string metin, int konum)
    {
        var once = metin[..konum];
        var bas = CumleSonu.Matches(once).LastOrDefault() is { } m ? m.Index + m.Length : 0;
        return CiktiNo.Matches(once[bas..]).Select(x => int.Parse(x.Groups[1].Value)).Distinct().ToList();
    }

    internal static decimal Oku(string s) => decimal.Parse(s.Replace(',', '.'), CultureInfo.InvariantCulture);

    /// <summary>
    /// Metinde geçen sayıları gerçek analizle karşılaştırır. Soru yüzdesi, sorunun başarısı veya şıklarından birinin oranıyla; çıktı
    /// yüzdesi çıktı başarısıyla; ortalama, medyan, standart sapma ve sınav başarı oranı özet istatistiklerle karşılaştırılır.
    /// Oranlarda ±1 puan fark veya doğru yuvarlama kabul edilir.
    /// </summary>
    public static List<TaslakDenetimi> MetinDenetimi(string metin, SinavAnaliziYaniti a)
    {
        var sonuc = new List<TaslakDenetimi>();
        static bool Yakin(decimal g, decimal y) => Math.Abs(g - y) <= OneriUretici.OranToleransi || OneriUretici.YuvarlanmisHali(g, y, 0);

        var soruEslesmeleri = SoruYuzde.Matches(metin).Select(m => (m.Value, No: m.Groups[1].Value, Deger: m.Groups[2].Value))
            .Concat(YuzdeIleSoru.Matches(metin).Select(m => (m.Value, No: m.Groups[2].Value, Deger: m.Groups[1].Value)));
        foreach (var m in soruEslesmeleri)
        {
            var no = int.Parse(m.No);
            var y = Oku(m.Deger);
            var q = a.Sorular.FirstOrDefault(x => x.SoruNo == no);
            if (q is null) { sonuc.Add(new(m.Value.Trim(), y, null, false)); continue; }
            var adaylar = new[] { q.BasariOrani }.Concat(q.SikOranlari.Values).ToList();
            var eslesen = adaylar.Where(g => Yakin(g, y)).Cast<decimal?>().FirstOrDefault();
            sonuc.Add(new(m.Value.Trim(), y, eslesen ?? q.BasariOrani, eslesen is not null));
        }
        var ciktiEslesmeleri = CiktiYuzde.Matches(metin).Select(m => (m.Value, No: m.Groups[1].Value, Deger: m.Groups[2].Value))
            .Concat(YuzdeIleCikti.Matches(metin).Select(m => (m.Value, No: m.Groups[2].Value, Deger: m.Groups[1].Value)));
        foreach (var m in ciktiEslesmeleri)
        {
            var no = int.Parse(m.No);
            var y = Oku(m.Deger);
            var c = a.Ciktilar.FirstOrDefault(x => x.SiraNo == no);
            sonuc.Add(new(m.Value.Trim(), y, c?.BasariOrani, c?.BasariOrani is { } g && Yakin(g, y)));
        }
        var ozetMetni = Olcek.Replace(metin, " ");
        void Ozet(Regex r, decimal? gercek, bool ciktiOlabilir = false)
        {
            foreach (Match m in r.Matches(ozetMetni))
            {
                var y = Oku(m.Groups[1].Value);
                if (ciktiOlabilir && !(gercek is { } genel && Yakin(genel, y)))
                {
                    var nolar = CumledekiCiktilar(ozetMetni, m.Index);
                    if (a.Ciktilar.FirstOrDefault(c => nolar.Contains(c.SiraNo) && c.BasariOrani is { } b && Yakin(b, y)) is { } cikti)
                    {
                        sonuc.Add(new(m.Value.Trim(), y, cikti.BasariOrani, true));
                        continue;
                    }
                }
                sonuc.Add(new(m.Value.Trim(), y, gercek, gercek is { } g && Yakin(g, y)));
            }
        }
        Ozet(Ortalama, a.Ozet.Ortalama);
        Ozet(Medyan, a.Ozet.Medyan);
        Ozet(Sapma, a.Ozet.StandartSapma);
        Ozet(BasariOrani, a.BasariOrani, ciktiOlabilir: true);
        return sonuc;
    }
}

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Sds.Api.Degerlendirme;

/// <summary>Bir sorunun bir öğrenme çıktısıyla ilişkisi. Duzey "Birincil" veya "Ikincil"; Pay, soru puanının bu çıktıya düşen yüzdesidir.</summary>
public record SoruCiktiIliskisi(int SoruNo, int CiktiId, string Duzey, decimal Pay, string? Gerekce = null, bool YzOnerisi = false);

public record SoruCiktiOnerisi(int SoruNo, List<SoruCiktiIliskisi> Iliskiler);

public record CiktiOnerisi(List<SoruCiktiOnerisi> Oneriler, List<string> Uyarilar, string Model, long CagriId);

/// <summary>Öneriye girdi olan soru (A kitapçığı numarası, puanı ve onaylanmış metni).</summary>
public record OneriSorusu(int SoruNo, decimal Puan, string Metin, string? Secenekler);

/// <summary>Öneriye girdi olan öğrenme çıktısı.</summary>
public record OneriCiktisi(int Id, int SiraNo, string Aciklama);

/// <summary>
/// Soru–öğrenme çıktısı önerisinin sağlayıcıdan bağımsız parçaları. Yönerge: yapay zekâ her soruyu ders öğrenme çıktılarıyla
/// eşleştirir; birincil/ikincil ilişki ve kısa gerekçe önerir; birden fazla çıktı ölçülüyorsa puan dağılımı açıkça tanımlanır
/// ve genel başarıda çift sayım yapılmaz. Öneriyi öğretim elemanı kabul eder, düzenler veya siler.
/// </summary>
public static partial class CiktiOnerici
{
    public const string Birincil = "Birincil";
    public const string Ikincil = "Ikincil";
    public const int EnFazlaCikti = 3;

    public const string Talimat = """
        Sen bir ölçme-değerlendirme uzmanısın. Her sınav sorusunu, verilen ders öğrenme çıktılarıyla (ÖÇ) eşleştir.
        Kurallar:
        - Her soru için tam bir "birincil" çıktı seç: sorunun asıl ölçtüğü çıktı.
        - Soru başka çıktıları da belirgin biçimde ölçüyorsa en fazla iki "ikincil" çıktı ekle; zorlama ilişki kurma.
        - "pay", soru puanının o çıktıya düşen yüzdesidir; bir sorunun payları toplamı 100 olmalıdır (tek çıktıda 100).
        - "gerekce" alanına sorunun o çıktıyı neden ölçtüğünü bir cümleyle Türkçe yaz.
        - Yalnızca listede verilen çıktı numaralarını (ciktiNo) kullan; yeni çıktı uydurma.
        - Bir soru hiçbir çıktıyla makul biçimde ilişkilendirilemiyorsa "iliskiler" listesini boş bırak ve "uyarilar"a yaz.
        - Metni verilmeyen bir soru ekteki veya mesajdaki soru dosyasında numarasıyla aranır; dosyada bulamadığın soru için öneri
          yapma ve "uyarilar"a yaz.
        """;

    public static JsonObject Sema() => JsonNode.Parse("""
        {
          "type": "object",
          "properties": {
            "oneriler": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "soruNo": { "type": "integer" },
                  "iliskiler": {
                    "type": "array",
                    "items": {
                      "type": "object",
                      "properties": {
                        "ciktiNo": { "type": "integer" },
                        "duzey": { "type": "string", "enum": ["birincil", "ikincil"] },
                        "pay": { "type": "number" },
                        "gerekce": { "type": "string" }
                      },
                      "required": ["ciktiNo", "duzey", "pay", "gerekce"],
                      "additionalProperties": false
                    }
                  }
                },
                "required": ["soruNo", "iliskiler"],
                "additionalProperties": false
              }
            },
            "uyarilar": { "type": "array", "items": { "type": "string" } }
          },
          "required": ["oneriler", "uyarilar"],
          "additionalProperties": false
        }
        """)!.AsObject();

    public static string Mesaj(string dersBilgisi, IReadOnlyList<OneriCiktisi> ciktilar, IReadOnlyList<OneriSorusu> sorular) =>
        $"{dersBilgisi}\n\nÖğrenme çıktıları:\n" +
        string.Join('\n', ciktilar.Select(c => $"ÖÇ{c.SiraNo} (ciktiNo={c.SiraNo}): {c.Aciklama}")) +
        "\n\nSorular:\n" +
        string.Join('\n', sorular.Select(s => $"S{s.SoruNo} ({s.Puan.ToString("0.##", CultureInfo.InvariantCulture)} puan): {s.Metin}" +
                                              (string.IsNullOrWhiteSpace(s.Secenekler) ? "" : $" Seçenekler: {s.Secenekler}")));

    /// <summary>
    /// Yanıtı doğrular: bilinmeyen soru/çıktı atılır, her soruda tek birincil sağlanır, en fazla 3 çıktı tutulur ve paylar
    /// toplamı 100 olacak biçimde normalleştirilir. Her düzeltme uyarı olarak eklenir.
    /// </summary>
    public static (List<SoruCiktiOnerisi> Oneriler, List<string> Uyarilar) Dogrula(string json, IReadOnlyList<OneriCiktisi> ciktilar, IReadOnlyCollection<int> soruNolari)
    {
        JsonNode? kok;
        try { kok = JsonNode.Parse(json); }
        catch (JsonException) { throw new YapayZeka.YzHatasi("Yapay zekâ yanıtı geçerli JSON değil; tekrar deneyin veya eşleştirmeyi elle yapın."); }
        var uyarilar = (kok?["uyarilar"] as JsonArray ?? []).Select(u => u?.GetValue<string>()).Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u!).ToList();
        var siradan = ciktilar.ToDictionary(c => c.SiraNo);
        var sonuc = new List<SoruCiktiOnerisi>();
        foreach (var o in (kok?["oneriler"] as JsonArray ?? []).OfType<JsonObject>())
        {
            int no;
            try { no = o["soruNo"]!.GetValue<int>(); } catch { continue; }
            if (!soruNolari.Contains(no) || sonuc.Any(x => x.SoruNo == no)) continue;
            var ham = new List<(OneriCiktisi Cikti, string Duzey, decimal Pay, string? Gerekce)>();
            foreach (var i in (o["iliskiler"] as JsonArray ?? []).OfType<JsonObject>())
            {
                try
                {
                    var ciktiNo = i["ciktiNo"]!.GetValue<int>();
                    if (!siradan.TryGetValue(ciktiNo, out var c)) { uyarilar.Add($"S{no}: listede olmayan ÖÇ{ciktiNo} önerildi; atlandı."); continue; }
                    if (ham.Any(x => x.Cikti.Id == c.Id)) continue;
                    var duzey = string.Equals(i["duzey"]?.GetValue<string>(), "birincil", StringComparison.OrdinalIgnoreCase) ? Birincil : Ikincil;
                    var gerekce = i["gerekce"]?.GetValue<string>()?.Trim();
                    ham.Add((c, duzey, Math.Max(0, i["pay"]?.GetValue<decimal>() ?? 0), string.IsNullOrEmpty(gerekce) ? null : gerekce[..Math.Min(gerekce.Length, 500)]));
                }
                catch (Exception e) when (e is InvalidOperationException or FormatException or NullReferenceException) { }
            }
            if (ham.Count == 0) continue;
            // Birincil önce, en fazla 3 çıktı; tek birincil
            ham = ham.OrderBy(x => x.Duzey == Birincil ? 0 : 1).ToList();
            if (ham.Count > EnFazlaCikti) { uyarilar.Add($"S{no}: {ham.Count} çıktı önerildi; ilk {EnFazlaCikti} tanesi alındı."); ham = ham.Take(EnFazlaCikti).ToList(); }
            if (ham.Count(x => x.Duzey == Birincil) != 1)
            {
                if (ham.All(x => x.Duzey != Birincil)) uyarilar.Add($"S{no}: birincil çıktı belirtilmemişti; ilk çıktı birincil yapıldı.");
                ham = ham.Select((x, k) => x with { Duzey = k == 0 ? Birincil : Ikincil }).ToList();
            }
            var paylar = PaylariDuzelt(ham.Select(x => x.Pay).ToList(), out var duzeldi);
            if (duzeldi) uyarilar.Add($"S{no}: payların toplamı 100 değildi; orantılı olarak düzeltildi.");
            sonuc.Add(new SoruCiktiOnerisi(no, ham.Select((x, k) => new SoruCiktiIliskisi(no, x.Cikti.Id, x.Duzey, paylar[k], x.Gerekce, true)).ToList()));
        }
        var eksik = soruNolari.Except(sonuc.Select(s => s.SoruNo)).Order().ToList();
        if (eksik.Count > 0) uyarilar.Add($"Şu sorular için öneri yok: {string.Join(", ", eksik.Select(n => $"S{n}"))}; bunları elle eşleştirin.");
        return (sonuc.OrderBy(s => s.SoruNo).ToList(), uyarilar);
    }

    /// <summary>Payları toplamı tam 100 olacak biçimde orantılı ölçekler (hepsi 0 ise eşit böler); son pay yuvarlama farkını alır.</summary>
    public static List<decimal> PaylariDuzelt(List<decimal> paylar, out bool duzeldi)
    {
        var toplam = paylar.Sum();
        duzeldi = Math.Abs(toplam - 100) > 0.01m;
        var olcekli = toplam <= 0 ? paylar.Select(_ => 100m / paylar.Count).ToList() : paylar.Select(p => p * 100 / toplam).ToList();
        var sonuc = olcekli.Select(p => Math.Round(p, 2)).ToList();
        sonuc[^1] = 100 - sonuc.Take(sonuc.Count - 1).Sum();
        return sonuc;
    }

    /// <summary>
    /// Kural tabanlı yerel öneri (Deneme sağlayıcısı için; yapay zekâ değildir): soru metniyle çıktı açıklamasındaki ortak
    /// anlamlı kelimelere göre en çok örtüşen çıktı birincil, belirgin örtüşen ikinci çıktı ikincil (%70/%30) olur.
    /// </summary>
    public static string KuralTabanli(IReadOnlyList<OneriCiktisi> ciktilar, IReadOnlyList<OneriSorusu> sorular)
    {
        var ciktiKelimeleri = ciktilar.ToDictionary(c => c, c => Kelimeler(c.Aciklama));
        var dizi = new JsonArray();
        foreach (var s in sorular)
        {
            var soru = Kelimeler($"{s.Metin} {s.Secenekler}");
            var skorlar = ciktilar.Select(c => (Cikti: c, Ortak: ciktiKelimeleri[c].Where(soru.Contains).ToList()))
                .Where(x => x.Ortak.Count > 0).OrderByDescending(x => x.Ortak.Count).ThenBy(x => x.Cikti.SiraNo).Take(2).ToList();
            if (skorlar.Count == 0) continue;
            var ikili = skorlar.Count == 2 && skorlar[1].Ortak.Count * 2 >= skorlar[0].Ortak.Count;
            var iliskiler = new JsonArray();
            for (var k = 0; k < (ikili ? 2 : 1); k++)
                iliskiler.Add(new JsonObject
                {
                    ["ciktiNo"] = skorlar[k].Cikti.SiraNo,
                    ["duzey"] = k == 0 ? "birincil" : "ikincil",
                    ["pay"] = ikili ? (k == 0 ? 70 : 30) : 100,
                    ["gerekce"] = $"Ortak kavramlar: {string.Join(", ", skorlar[k].Ortak.Take(3))}.",
                });
            dizi.Add(new JsonObject { ["soruNo"] = s.SoruNo, ["iliskiler"] = iliskiler });
        }
        return new JsonObject
        {
            ["oneriler"] = dizi,
            ["uyarilar"] = new JsonArray(JsonValue.Create("Deneme sağlayıcısı: kelime örtüşmesine dayalı kural tabanlı öneri kullanıldı (yapay zekâ değil).")),
        }.ToJsonString();
    }

    private static readonly HashSet<string> Dolgu = new(StringComparer.Ordinal)
    {
        "bir", "ve", "ile", "için", "olan", "olarak", "hangisidir", "nedir", "aşağıdakilerden", "temel", "kullanılan", "ilgili",
        "bilgi", "beceri", "kazanma", "anlama", "uygulama", "yapabilme", "edinme", "veya", "gibi", "ne", "bu", "da", "de", "en",
    };

    /// <summary>Küçük harfe çevrilmiş, 4+ harfli, dolgu olmayan kelimelerin ilk 5 harfi (basit kök yaklaşımı).</summary>
    private static HashSet<string> Kelimeler(string metin) =>
        KelimeDeseni().Matches(metin.ToLower(new CultureInfo("tr-TR"))).Select(m => m.Value)
            .Where(k => k.Length >= 4 && !Dolgu.Contains(k)).Select(k => k[..Math.Min(5, k.Length)]).ToHashSet();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex KelimeDeseni();
}

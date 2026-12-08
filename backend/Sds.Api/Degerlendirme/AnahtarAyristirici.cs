using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Sds.Api.Degerlendirme;

public record SecenekOnerisi(string Harf, string Metin);

/// <summary>
/// Bir sorunun önerisi. Cevap "" ise belgede cevap bulunamamıştır (uydurulmaz); Okunamadi, sorunun bir kısmının
/// okunamadığını belirtir; Not, yapay zekânın açıklamasıdır.
/// </summary>
public record SoruOnerisi(int SoruNo, string Metin, List<SecenekOnerisi> Secenekler, string Cevap, decimal? Puan, bool Okunamadi, string? Not);

public record AnahtarOnerisi(List<SoruOnerisi> Sorular, List<string> Uyarilar, string Model, long CagriId, DateTime Tarih);

/// <summary>
/// Soru dosyasından cevap anahtarı önerisi çıkarmanın sağlayıcıdan bağımsız parçaları: Word metni, talimat, JSON şeması,
/// yanıt doğrulaması ve (Deneme sağlayıcısı için) kural tabanlı yerel ayrıştırma. Yönerge: okunamayan kısımlar uydurulmaz,
/// kullanıcıya bildirilir; anahtar öğretim elemanı onaylamadan kesinleşmez.
/// </summary>
public static partial class AnahtarAyristirici
{
    public const string Sikler = "ABCDE";

    public const string Talimat = """
        Sen bir sınav cevap anahtarı ayrıştırıcısısın. Verilen soru dosyasından her sorunun numarasını, metnini, seçeneklerini,
        doğru cevabını ve puanını çıkar.
        Kurallar:
        - Yalnızca belgede açıkça yazanı aktar; hiçbir şeyi tahmin etme veya uydurma.
        - Doğru cevap belgede işaretli değilse veya bir cevap anahtarı bölümünde yazmıyorsa "cevap" alanını boş bırak ("").
        - Cevap tek bir büyük harftir (A-E); birden fazla doğru şık açıkça belirtilmişse harfleri birleştir (ör. "AC").
        - Puan belgede yazmıyorsa "puan" alanına 0 yaz.
        - Bir sorunun metni, seçeneği veya cevabı okunamıyorsa (bozuk metin, okunamayan görsel vb.) "okunamadi" true olsun ve
          "not" alanında neyin okunamadığını kısaca açıkla.
        - Görsel, denklem, kod ve tabloları metin içinde mümkün olduğunca koru (denklemler için düz metin/LaTeX, kod için olduğu gibi).
        - Köşeli parantezli takma adları ([OGRENCI_1] gibi) olduğu gibi bırak.
        - Metindeki "[Görsel 3]" gibi yer tutucular belgedeki görsellerdir; görselin kendisi sana gönderilmedi. Yer tutucuyu soru
          metninde olduğu gibi bırak; sorunun cevabı görsele bağlıysa cevabı tahmin etme, "okunamadi" true yap ve "not" alanına
          görselin görülemediğini yaz. "[Denklem: …]" yer tutucuları denklemin düz metin hâlidir; olduğu gibi koru.
        - Belgenin genelindeki sorunları (eksik sayfa, karışık numaralama vb.) "uyarilar" listesine Türkçe yaz.
        """;

    /// <summary>Yanıtın uyması gereken JSON şeması (yapılandırılmış çıktı).</summary>
    public static JsonObject Sema() => JsonNode.Parse("""
        {
          "type": "object",
          "properties": {
            "sorular": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "soruNo": { "type": "integer" },
                  "metin": { "type": "string" },
                  "secenekler": {
                    "type": "array",
                    "items": {
                      "type": "object",
                      "properties": { "harf": { "type": "string" }, "metin": { "type": "string" } },
                      "required": ["harf", "metin"],
                      "additionalProperties": false
                    }
                  },
                  "cevap": { "type": "string" },
                  "puan": { "type": "number" },
                  "okunamadi": { "type": "boolean" },
                  "not": { "type": "string" }
                },
                "required": ["soruNo", "metin", "secenekler", "cevap", "puan", "okunamadi", "not"],
                "additionalProperties": false
              }
            },
            "uyarilar": { "type": "array", "items": { "type": "string" } }
          },
          "required": ["sorular", "uyarilar"],
          "additionalProperties": false
        }
        """)!.AsObject();

    /// <summary>
    /// Word (.docx) belgesinin metni; tablolar satır satır, hücreler " | " ile ayrılır. Görseller "[Görsel n]", denklemler
    /// "[Denklem: …]" (kesir, üs, alt simge ve kök korunarak düz metin) yer tutucusuyla yerinde gösterilir; görselin kendisi metne
    /// girmez. Yönerge: görsel, denklem, kod ve tablolar mümkün olduğunca korunur; okunamayan kısımlar kullanıcıya bildirilir.
    /// </summary>
    public static string WordMetni(byte[] icerik) => WordMetniAyrintili(icerik).Metin;

    public static (string Metin, int GorselSayisi, int DenklemSayisi) WordMetniAyrintili(byte[] icerik)
    {
        using var akis = new MemoryStream(icerik);
        using var belge = WordprocessingDocument.Open(akis, false);
        var govde = belge.MainDocumentPart?.Document?.Body ?? throw new InvalidDataException("Word belgesinin gövdesi okunamadı.");
        var sb = new StringBuilder();
        int gorsel = 0, denklem = 0;
        foreach (var oge in govde.ChildElements)
        {
            if (oge is W.Paragraph p) sb.AppendLine(Metin(p));
            else if (oge is W.Table t)
                foreach (var satir in t.Elements<W.TableRow>())
                    sb.AppendLine(string.Join(" | ", satir.Elements<W.TableCell>().Select(h => Metin(h).Trim())));
            else if (oge.LocalName == "oMathPara") sb.AppendLine(Metin(oge));
        }
        return (sb.ToString(), gorsel, denklem);

        // Paragraf/hücre metni: düz metin, sekme ve satır sonları; görsel ve denklemler yer tutucuyla
        string Metin(OpenXmlElement e)
        {
            var m = new StringBuilder();
            foreach (var c in e.ChildElements) Yaz(c, m);
            return m.ToString();
        }

        void Yaz(OpenXmlElement e, StringBuilder m)
        {
            switch (e)
            {
                case W.Text tx: m.Append(tx.Text); return;
                case W.TabChar: m.Append('\t'); return;
                case W.Break: m.Append('\n'); return;
                case W.Drawing or W.Picture: m.Append($"[Görsel {++gorsel}]"); return;
                case W.Paragraph p when e.Parent is not W.Body: m.Append(Metin(p)).Append('\n'); return;
            }
            if (e.LocalName == "oMath") { denklem++; m.Append($"[Denklem: {Denklem(e).Trim()}]"); return; }
            if (e.LocalName == "object") { m.Append($"[Görsel {++gorsel}]"); return; } // eski OLE nesnesi / Denklem Düzenleyicisi
            foreach (var c in e.ChildElements) Yaz(c, m);
        }
    }

    /// <summary>OMML denklemini okunabilir düz metne çevirir: a/b, x^(2), x_(i), √(x); tanımadığı yapıların yalnızca metnini alır.</summary>
    public static string Denklem(OpenXmlElement e)
    {
        string Alt(string ad) => e.ChildElements.FirstOrDefault(c => c.LocalName == ad) is { } c ? Denklem(c) : "";
        static string Grup(string s) => s.Length <= 1 ? s : $"({s})";
        return e.LocalName switch
        {
            "t" => e.InnerText,
            "f" => $"{Grup(Alt("num"))}/{Grup(Alt("den"))}",
            "sSup" => $"{Alt("e")}^{Grup(Alt("sup"))}",
            "sSub" => $"{Alt("e")}_{Grup(Alt("sub"))}",
            "sSubSup" => $"{Alt("e")}_{Grup(Alt("sub"))}^{Grup(Alt("sup"))}",
            "rad" => Alt("deg") is { Length: > 0 } d ? $"√[{d}]({Alt("e")})" : $"√({Alt("e")})",
            "d" => $"({string.Join(", ", e.ChildElements.Where(c => c.LocalName == "e").Select(Denklem))})",
            "nary" => $"{(e.Descendants().FirstOrDefault(c => c.LocalName == "chr")?.GetAttributes().FirstOrDefault(a => a.LocalName == "val").Value ?? "∫")}" +
                      $"{(Alt("sub") is { Length: > 0 } s ? $"_{Grup(s)}" : "")}{(Alt("sup") is { Length: > 0 } u ? $"^{Grup(u)}" : "")} {Alt("e")}",
            "naryPr" or "fPr" or "sSupPr" or "sSubPr" or "radPr" or "dPr" or "rPr" or "ctrlPr" => "",
            _ => string.Concat(e.ChildElements.Select(Denklem)),
        };
    }

    /// <summary>
    /// Yapay zekâ yanıtını doğrular ve sadeleştirir: geçersiz cevaplar boşaltılır, tekrarlanan veya aralık dışı soru
    /// numaraları atılır; her düzeltme uyarı olarak eklenir. Hiçbir değer uydurulmaz.
    /// </summary>
    public static (List<SoruOnerisi> Sorular, List<string> Uyarilar) Dogrula(string json)
    {
        JsonNode? kok;
        try { kok = JsonNode.Parse(json); }
        catch (JsonException) { throw new YapayZeka.YzHatasi("Yapay zekâ yanıtı geçerli JSON değil; tekrar deneyin veya anahtarı elle girin."); }
        var uyarilar = (kok?["uyarilar"] as JsonArray ?? []).Select(u => u?.GetValue<string>()).Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u!).ToList();
        var sorular = new List<SoruOnerisi>();
        foreach (var s in kok?["sorular"] as JsonArray ?? [])
        {
            try { SoruEkle(s); }
            catch (Exception e) when (e is InvalidOperationException or FormatException)
            {
                uyarilar.Add($"Biçimi bozuk bir soru önerisi atlandı ({s?["soruNo"]}).");
            }
        }

        void SoruEkle(JsonNode? s)
        {
            if (s is not JsonObject o || o["soruNo"]?.GetValue<int>() is not int no) return;
            if (no is < 1 or > 200) { uyarilar.Add($"Geçersiz soru numarası ({no}) atlandı."); return; }
            if (sorular.Any(x => x.SoruNo == no)) { uyarilar.Add($"{no}. soru birden fazla kez geldi; ilki kullanıldı."); return; }
            var ham = (o["cevap"]?.GetValue<string>() ?? "").Trim().ToUpperInvariant();
            var cevap = new string(ham.Where(c => !char.IsWhiteSpace(c) && c != ',').Distinct().Order().ToArray());
            var not = o["not"]?.GetValue<string>();
            if (cevap.Any(c => !Sikler.Contains(c)))
            {
                uyarilar.Add($"{no}. sorunun önerilen cevabı (\"{ham}\") geçerli bir şık değil; boş bırakıldı.");
                cevap = "";
            }
            var puan = o["puan"]?.GetValue<decimal>() is decimal p && p > 0 ? Math.Round(p, 2) : (decimal?)null;
            var secenekler = (o["secenekler"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Select(x => new SecenekOnerisi((x["harf"]?.GetValue<string>() ?? "").Trim().ToUpperInvariant(), (x["metin"]?.GetValue<string>() ?? "").Trim()))
                .Where(x => x.Harf.Length == 1).ToList();
            sorular.Add(new SoruOnerisi(no, Kisalt((o["metin"]?.GetValue<string>() ?? "").Trim(), 4000), secenekler, cevap, puan,
                o["okunamadi"]?.GetValue<bool>() ?? false, string.IsNullOrWhiteSpace(not) ? null : not.Trim()));
        }
        // Görsel yer tutucusu içeren sorular kontrol için işaretlenir (görsel yapay zekâya gönderilmedi)
        sorular = sorular.Select(x => x.Metin.Contains("[Görsel ") || x.Secenekler.Any(c => c.Metin.Contains("[Görsel "))
            ? x with { Okunamadi = true, Not = x.Not ?? "Soruda görsel var; görsel yapay zekâya gönderilmedi, soruyu ve cevabı kontrol edin." }
            : x).OrderBy(x => x.SoruNo).ToList();
        if (sorular.Count == 0) uyarilar.Add("Belgede soru bulunamadı.");
        var eksik = Enumerable.Range(1, sorular.Count == 0 ? 0 : sorular.Max(x => x.SoruNo)).Except(sorular.Select(x => x.SoruNo)).ToList();
        if (eksik.Count > 0) uyarilar.Add($"Şu soru numaraları belgede bulunamadı: {string.Join(", ", eksik)}.");
        var cevapsiz = sorular.Where(x => x.Cevap == "").Select(x => x.SoruNo).ToList();
        if (cevapsiz.Count > 0) uyarilar.Add($"{cevapsiz.Count} sorunun cevabı belgede bulunamadı ({string.Join(", ", cevapsiz)}); bunları elle girin.");
        return (sorular, uyarilar);
    }

    /// <summary>
    /// Kural tabanlı yerel ayrıştırma (Deneme sağlayıcısı için; yapay zekâ değildir). "1. Soru…", "A) seçenek", "(4 puan)",
    /// "Cevap: B" satırlarını ve "CEVAP ANAHTARI" bölümündeki "1-B 2-C" listelerini tanır. Sonuç, yapay zekâ yanıtıyla aynı JSON biçimindedir.
    /// </summary>
    public static string KuralTabanli(string metin)
    {
        var sorular = new SortedDictionary<int, (StringBuilder Metin, List<(string Harf, string Metin)> Secenekler, string Cevap, decimal Puan)>();
        var anahtar = new Dictionary<int, string>();
        int? aktif = null;
        var anahtarBolumu = false;
        foreach (var hamSatir in metin.Split('\n'))
        {
            var satir = hamSatir.Trim();
            if (satir.Length == 0) continue;
            if (AnahtarBasligi().IsMatch(satir)) { anahtarBolumu = true; aktif = null; }
            if (anahtarBolumu)
            {
                foreach (Match m in AnahtarCifti().Matches(satir)) anahtar[int.Parse(m.Groups[1].Value)] = m.Groups[2].Value.ToUpperInvariant();
                continue;
            }
            if (SoruSatiri().Match(satir) is { Success: true } sm)
            {
                aktif = int.Parse(sm.Groups[1].Value);
                var govde = sm.Groups[2].Value;
                var puan = PuanIfadesi().Match(govde) is { Success: true } pm ? decimal.Parse(pm.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) : 0;
                sorular[aktif.Value] = (new StringBuilder(PuanIfadesi().Replace(govde, "").Trim()), [], "", puan);
                continue;
            }
            if (aktif is not int no) continue;
            var s = sorular[no];
            if (CevapSatiri().Match(satir) is { Success: true } cm) { sorular[no] = s with { Cevap = cm.Groups[1].Value.ToUpperInvariant() }; continue; }
            var secenekler = SecenekDeseni().Matches(satir);
            if (secenekler.Count > 0 && secenekler[0].Index == 0)
                foreach (Match m in secenekler) s.Secenekler.Add((m.Groups[1].Value.ToUpperInvariant(), m.Groups[2].Value.Trim()));
            else if (s.Secenekler.Count == 0) s.Metin.Append(' ').Append(satir);
        }
        var dizi = new JsonArray();
        foreach (var (no, s) in sorular)
        {
            var cevap = s.Cevap != "" ? s.Cevap : anahtar.GetValueOrDefault(no, "");
            dizi.Add(new JsonObject
            {
                ["soruNo"] = no,
                ["metin"] = s.Metin.ToString().Trim(),
                ["secenekler"] = new JsonArray(s.Secenekler.Select(x => (JsonNode)new JsonObject { ["harf"] = x.Harf, ["metin"] = x.Metin }).ToArray()),
                ["cevap"] = cevap,
                ["puan"] = s.Puan,
                ["okunamadi"] = false,
                ["not"] = "",
            });
        }
        return new JsonObject
        {
            ["sorular"] = dizi,
            ["uyarilar"] = new JsonArray(JsonValue.Create("Deneme sağlayıcısı: kural tabanlı yerel ayrıştırma kullanıldı (yapay zekâ değil)."))
        }.ToJsonString();
    }

    private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..n];

    [GeneratedRegex(@"^(\d{1,3})\s*[\.\)]\s*(.+)$")]
    private static partial Regex SoruSatiri();

    [GeneratedRegex(@"([A-Ea-e])\s*[\)\.]\s*(.*?)(?=\s+[A-Ea-e]\s*[\)\.]\s|$)")]
    private static partial Regex SecenekDeseni();

    [GeneratedRegex(@"\((\d+(?:[.,]\d+)?)\s*(?:puan|p)\)", RegexOptions.IgnoreCase)]
    private static partial Regex PuanIfadesi();

    [GeneratedRegex(@"^(?:doğru\s+)?cevap\s*[:\-]\s*([A-Ea-e])\b", RegexOptions.IgnoreCase)]
    private static partial Regex CevapSatiri();

    [GeneratedRegex(@"cevap\s+anahtar", RegexOptions.IgnoreCase)]
    private static partial Regex AnahtarBasligi();

    [GeneratedRegex(@"\b(\d{1,3})\s*[-–:\.\)]\s*([A-Ea-e])\b")]
    private static partial Regex AnahtarCifti();
}

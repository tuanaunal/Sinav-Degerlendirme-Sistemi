using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Sds.Api.Controllers;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Bir önerinin dayandığı sayı. Tur: soruBasari (soru başarı %), sikOrani (şık seçilme %), guclik (p), ayirtEdicilik (D),
/// ciktiBasari (öğrenme çıktısı başarı %), sinavBasari (sınav başarı oranı %), ortalama (sınav ortalaması).
/// GercekDeger: analizden okunan değer; Tutarli: önerideki değer gerçeğe yakın mı.
/// </summary>
public record OneriDayanagi(string Tur, int? SoruNo, int? CiktiNo, string? Sik, decimal Deger, decimal? GercekDeger = null, bool Tutarli = true);

/// <summary>Doğrulanmış öneri (henüz kaydedilmemiş).</summary>
public record OneriTaslagi(OneriTuru Tur, string Baslik, string Metin, List<OneriDayanagi> Dayanaklar, bool Tutarli, string? TutarlilikNotu);

/// <summary>
/// İyileştirme önerilerinin sağlayıcıdan bağımsız parçaları. Yönerge: öneriler başarı verilerine dayanır, her biri ilgili soru,
/// oran ve çıktıyla gerekçelendirilir; yapay zekâ önerileri gerçek sayısal analizlerle tutarlıdır. Bu yüzden yapay zekâdan
/// gerekçe sayılarını ayrı alanlarda ister ve her birini analizden okunan gerçek değerle karşılaştırırız.
/// </summary>
public static class OneriUretici
{
    /// <summary>Oranlarda (yüzde puanı) ve indekslerde kabul edilen en büyük fark.</summary>
    public const decimal OranToleransi = 1.0m;
    public const decimal IndeksToleransi = 0.02m;
    public const int EnFazlaOneri = 8;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public const string Talimat = """
        Sen bir ölçme-değerlendirme uzmanısın. Bir sınavın analiz verilerine bakarak öğretim elemanına somut iyileştirme önerileri yaz.
        Kurallar:
        - Yalnızca verilen sayılara dayan; sayı uydurma. Oranları en fazla bir ondalıkla, Türkçe ondalık virgülüyle (ör. %78,3), güçlük ve ayırt edicilik indekslerini
          veride yazdığı gibi iki ondalıkla yaz.
        - Her öneriyi en az bir "dayanak" ile gerekçelendir: dayanak, veride geçen bir sayıdır (ör. S17 için B şıkkı oranı 78,3).
        - Dayanak türleri: soruBasari (soruNo), sikOrani (soruNo, sik), guclik (soruNo), ayirtEdicilik (soruNo),
          ciktiBasari (ciktiNo), sinavBasari, ortalama. Kullanılmayan alanları 0 veya "" bırak.
        - Örnek öneri türleri: başarısı düşük konuya daha fazla süre ayırmak, örnek soru çözümünü artırmak, çok sayıda öğrencinin aynı
          yanlış şıkkı seçtiği sorunun ifadesini veya cevap anahtarını incelemek, ayırt ediciliği düşük soruyu yeniden yazmak.
        - En fazla 8 öneri yaz; en önemliler önce. Metinler Türkçe, kısa ve uygulanabilir olsun.
        - "tur": konu (öğretimle ilgili), soru (bir sorunun kendisi), cikti (öğrenme çıktısı), genel.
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
                  "tur": { "type": "string", "enum": ["konu", "soru", "cikti", "genel"] },
                  "baslik": { "type": "string" },
                  "metin": { "type": "string" },
                  "dayanaklar": {
                    "type": "array",
                    "items": {
                      "type": "object",
                      "properties": {
                        "tur": { "type": "string", "enum": ["soruBasari", "sikOrani", "guclik", "ayirtEdicilik", "ciktiBasari", "sinavBasari", "ortalama"] },
                        "soruNo": { "type": "integer" },
                        "ciktiNo": { "type": "integer" },
                        "sik": { "type": "string" },
                        "deger": { "type": "number" }
                      },
                      "required": ["tur", "soruNo", "ciktiNo", "sik", "deger"],
                      "additionalProperties": false
                    }
                  }
                },
                "required": ["tur", "baslik", "metin", "dayanaklar"],
                "additionalProperties": false
              }
            }
          },
          "required": ["oneriler"],
          "additionalProperties": false
        }
        """)!.AsObject();

    /// <summary>Yapay zekâya giden veri için noktalı biçim.</summary>
    static string S(decimal d) => d.ToString("0.##", Inv);

    /// <summary>Kullanıcıya gösterilen metinler için Türkçe biçim (virgüllü).</summary>
    static string T(decimal d) => d.ToString("0.##", Tr);

    private static readonly CultureInfo Tr = new("tr-TR");

    /// <summary>Yapay zekâya verilecek veri özeti (öğrenci kimliği içermez).</summary>
    public static string VeriOzeti(string dersBilgisi, SinavAnaliziYaniti a)
    {
        var sb = new StringBuilder();
        sb.AppendLine(dersBilgisi);
        sb.AppendLine($"Giren öğrenci: {a.Ozet.Giren}. Ortalama (100 üzerinden): {S(a.Ozet.Ortalama ?? 0)}. Sınav başarı oranı (geçme {a.GecmeSiniri}): %{S(a.BasariOrani ?? 0)}.");
        if (a.MaddeAnalizi is { Guvenirlik: { } g }) sb.AppendLine($"Güvenirlik (Cronbach alfa): {S(g)}.");
        sb.AppendLine("\nSorular (soruNo: başarı %, güçlük p, ayırt edicilik D, şık oranları %, doğru cevap, ölçtüğü çıktılar):");
        foreach (var q in a.Sorular)
        {
            if (q.Iptal) { sb.AppendLine($"S{q.SoruNo}: iptal edildi"); continue; }
            var ciktilar = a.Ciktilar.Where(c => c.Sorular.Contains(q.SoruNo)).Select(c => $"ÖÇ{c.SiraNo}");
            var siklar = q.SikOranlari.Count == 0 ? "" : " şıklar " + string.Join(" ", q.SikOranlari.Where(x => x.Value > 0).Select(x => $"{x.Key}:{S(x.Value)}"));
            sb.AppendLine($"S{q.SoruNo}: başarı {S(q.BasariOrani)}, p {S(q.Guclik ?? 0)}, D {(q.AyirtEdicilik is { } d ? S(d) : "-")}{siklar}" +
                          (q.DogruCevap is { } dc ? $", doğru {dc}" : q.Klasik ? ", klasik" : "") + $", çıktılar {string.Join(",", ciktilar)}");
        }
        sb.AppendLine("\nÖğrenme çıktıları (ciktiNo: başarı %, durum, açıklama):");
        foreach (var c in a.Ciktilar)
            sb.AppendLine($"ÖÇ{c.SiraNo}: {(c.BasariOrani is { } b ? S(b) : "-")}, {c.Durum}, {c.Aciklama}");
        if (a.Esikler is { } e) sb.AppendLine($"Çıktı başarı eşiği %{e.CiktiBasariEsigi}.");
        return sb.ToString();
    }

    /// <summary>Dayanağın analizdeki gerçek değeri; böyle bir soru/çıktı/şık yoksa null.</summary>
    public static decimal? GercekDeger(OneriDayanagi d, SinavAnaliziYaniti a)
    {
        var q = d.SoruNo is { } no ? a.Sorular.FirstOrDefault(x => x.SoruNo == no) : null;
        return d.Tur switch
        {
            "soruBasari" => q?.BasariOrani,
            "sikOrani" => q is not null && d.Sik is { } s && q.SikOranlari.TryGetValue(s.ToUpperInvariant(), out var v) ? v : null,
            "guclik" => q?.Guclik,
            "ayirtEdicilik" => q?.AyirtEdicilik,
            "ciktiBasari" => d.CiktiNo is { } cn ? a.Ciktilar.FirstOrDefault(c => c.SiraNo == cn)?.BasariOrani : null,
            "sinavBasari" => a.BasariOrani,
            "ortalama" => a.Ozet.Ortalama,
            _ => null,
        };
    }

    /// <summary>
    /// Dayanağı gerçek değerle karşılaştırır: oranlarda ±1 puan, indekslerde ±0,02 fark kabul edilir. Gerçek değerin, önerinin
    /// kullandığı ondalık sayısına doğru yuvarlanmışı da tutarlıdır (0,13 → "0,1"); indekslerde en az bir ondalık aranır, böylece
    /// 0 ile 1 arasındaki bir indeks tam sayıya yuvarlanıp (0,6 → "1") tutarlı sayılmaz.
    /// </summary>
    public static OneriDayanagi Denetle(OneriDayanagi d, SinavAnaliziYaniti a)
    {
        var gercek = GercekDeger(d, a);
        var indeks = d.Tur is "guclik" or "ayirtEdicilik";
        var tolerans = indeks ? IndeksToleransi : OranToleransi;
        return d with { GercekDeger = gercek, Tutarli = gercek is { } g && (Math.Abs(g - d.Deger) <= tolerans || YuvarlanmisHali(g, d.Deger, indeks ? 1 : 0)) };
    }

    /// <summary>Gerçek değer, yazılan değerin ondalık sayısına (en az <paramref name="enAzOndalik"/>) yuvarlanınca yazılan değere eşit mi.</summary>
    public static bool YuvarlanmisHali(decimal gercek, decimal yazilan, int enAzOndalik)
    {
        var ondalik = Math.Max((decimal.GetBits(yazilan)[3] >> 16) & 0xFF, enAzOndalik);
        return Math.Round(gercek, ondalik, MidpointRounding.AwayFromZero) == Math.Round(yazilan, ondalik, MidpointRounding.AwayFromZero);
    }

    public static string DayanakMetni(OneriDayanagi d) => d.Tur switch
    {
        "soruBasari" => $"S{d.SoruNo} başarısı %{T(d.Deger)}",
        "sikOrani" => $"S{d.SoruNo} {d.Sik} şıkkı %{T(d.Deger)}",
        "guclik" => $"S{d.SoruNo} güçlük {T(d.Deger)}",
        "ayirtEdicilik" => $"S{d.SoruNo} ayırt edicilik {T(d.Deger)}",
        "ciktiBasari" => $"ÖÇ{d.CiktiNo} başarısı %{T(d.Deger)}",
        "sinavBasari" => $"sınav başarısı %{T(d.Deger)}",
        "ortalama" => $"ortalama {T(d.Deger)}",
        _ => d.Tur,
    };

    /// <summary>
    /// Yanıtı doğrular ve her dayanağı gerçek analizle karşılaştırır. Dayanağı olmayan öneri "gerekçesiz", gerçek değerle tutmayan
    /// ya da var olmayan soru/çıktıya dayanan öneri "tutarsız" olarak işaretlenir (silinmez; öğretim elemanı görür).
    /// </summary>
    public static List<OneriTaslagi> Dogrula(string json, SinavAnaliziYaniti a)
    {
        JsonNode? kok;
        try { kok = JsonNode.Parse(json); }
        catch (JsonException) { throw new YapayZeka.YzHatasi("Yapay zekâ yanıtı geçerli JSON değil; tekrar deneyin."); }
        var sonuc = new List<OneriTaslagi>();
        foreach (var o in (kok?["oneriler"] as JsonArray ?? []).OfType<JsonObject>().Take(EnFazlaOneri))
        {
            try
            {
                var baslik = DegerlendirmeTaslagi.TurkceOndalik((o["baslik"]?.GetValue<string>() ?? "").Trim());
                var metin = DegerlendirmeTaslagi.TurkceOndalik((o["metin"]?.GetValue<string>() ?? "").Trim());
                if (baslik.Length == 0 && metin.Length == 0) continue;
                var tur = (o["tur"]?.GetValue<string>() ?? "") switch { "konu" => OneriTuru.Konu, "soru" => OneriTuru.Soru, "cikti" => OneriTuru.Cikti, _ => OneriTuru.Genel };
                var dayanaklar = (o["dayanaklar"] as JsonArray ?? []).OfType<JsonObject>().Select(d =>
                {
                    int? Sayi(string ad) => d[ad]?.GetValue<int>() is int v && v > 0 ? v : null;
                    var sik = (d["sik"]?.GetValue<string>() ?? "").Trim();
                    return Denetle(new OneriDayanagi(d["tur"]?.GetValue<string>() ?? "", Sayi("soruNo"), Sayi("ciktiNo"), sik.Length == 0 ? null : sik,
                        d["deger"]?.GetValue<decimal>() ?? 0), a);
                }).ToList();
                var tutarsiz = dayanaklar.Where(d => !d.Tutarli).ToList();
                string? not = dayanaklar.Count == 0 ? "Gerekçesiz: öneri hiçbir analiz sayısına dayanmıyor."
                    : tutarsiz.Count == 0 ? null
                    : "Tutarsız: " + string.Join("; ", tutarsiz.Select(d => d.GercekDeger is { } g
                        ? $"{DayanakMetni(d)} denmiş, analizde {T(g)}" : $"{DayanakMetni(d)}: analizde böyle bir değer yok"));
                sonuc.Add(new OneriTaslagi(tur, Kisalt(baslik.Length == 0 ? metin : baslik, 200), Kisalt(metin, 2000), dayanaklar, not is null, not));
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException) { }
        }
        return sonuc;
    }

    /// <summary>
    /// Kural tabanlı yerel öneriler (Deneme sağlayıcısı için; yapay zekâ değildir). Sayılar doğrudan analizden alınır:
    /// eşiğin altındaki çıktılar, baskın yanlış şıkkı olan sorular, ayırt ediciliği düşük sorular ve çok kolay sorular.
    /// </summary>
    public static string KuralTabanli(SinavAnaliziYaniti a)
    {
        var dizi = new JsonArray();
        void Ekle(string tur, string baslik, string metin, params JsonObject[] dayanaklar) =>
            dizi.Add(new JsonObject { ["tur"] = tur, ["baslik"] = baslik, ["metin"] = metin, ["dayanaklar"] = new JsonArray(dayanaklar.Select(x => (JsonNode)x).ToArray()) });
        JsonObject D(string tur, decimal deger, int soru = 0, int cikti = 0, string sik = "") =>
            new() { ["tur"] = tur, ["soruNo"] = soru, ["ciktiNo"] = cikti, ["sik"] = sik, ["deger"] = deger };

        foreach (var c in a.Ciktilar.Where(c => c.Durum == CiktiHesabi.HedefAltinda).OrderBy(c => c.BasariOrani))
            Ekle("cikti", $"ÖÇ{c.SiraNo} konularını pekiştirin",
                $"ÖÇ{c.SiraNo} başarısı %{T(c.BasariOrani!.Value)} ile eşiğin altında kaldı. Bu çıktıyı ölçen konulara (S{string.Join(", S", c.Sorular)}) derste daha fazla süre ayırın ve örnek soru çözümünü artırın.",
                D("ciktiBasari", c.BasariOrani!.Value, cikti: c.SiraNo));
        // Baskın yanlış şık yalnızca soru başarısı düşükse anlamlıdır (çok kitapçıklı sınavda şık harfleri kitapçığa göre değişebilir)
        foreach (var q in a.Sorular.Where(q => !q.Iptal && q.SikOranlari.Count > 0 && q.BasariOrani < 50))
        {
            var celdirici = q.SikOranlari.Where(s => s.Key.Length == 1 && q.DogruCevap?.Contains(s.Key) != true).OrderByDescending(s => s.Value).FirstOrDefault();
            if (celdirici.Key is null || celdirici.Value < 40) continue;
            Ekle("soru", $"S{q.SoruNo}: cevap anahtarını ve ifadeyi inceleyin",
                $"Öğrencilerin %{T(celdirici.Value)}'i {celdirici.Key} şıkkını seçti, doğru cevap {q.DogruCevap}. Cevap anahtarında hata veya soru ifadesinde yanlış yönlendirme olabilir.",
                D("sikOrani", celdirici.Value, q.SoruNo, sik: celdirici.Key), D("soruBasari", q.BasariOrani, q.SoruNo));
        }
        foreach (var q in a.Sorular.Where(q => !q.Iptal && q.AyirtEdicilik is < 0.20m))
            Ekle("soru", $"S{q.SoruNo}: soruyu yeniden yazın",
                $"S{q.SoruNo} sorusunun ayırt ediciliği {T(q.AyirtEdicilik!.Value)}; başarılı ve başarısız öğrencileri ayırmıyor. Çeldiricileri ve ifadeyi gözden geçirin.",
                D("ayirtEdicilik", q.AyirtEdicilik!.Value, q.SoruNo));
        foreach (var q in a.Sorular.Where(q => !q.Iptal && q.Guclik is > 0.90m))
            Ekle("soru", $"S{q.SoruNo}: güçlüğünü artırın",
                $"S{q.SoruNo} çok kolay (güçlük {T(q.Guclik!.Value)}); bilgi düzeyini ölçmek yerine daha üst düzey bir beceriyi ölçecek biçimde yeniden düzenlenebilir.",
                D("guclik", q.Guclik!.Value, q.SoruNo));
        if (dizi.Count == 0)
            Ekle("genel", "Belirgin bir sorun görülmedi",
                $"Sınavın başarı oranı %{T(a.BasariOrani ?? 0)}; çıktılar eşiğin üstünde ve sorular yeterince ayırt edici.",
                D("sinavBasari", a.BasariOrani ?? 0));
        while (dizi.Count > EnFazlaOneri) dizi.RemoveAt(dizi.Count - 1);
        return new JsonObject { ["oneriler"] = dizi }.ToJsonString();
    }

    public static string JsonDayanaklar(IEnumerable<OneriDayanagi> d) => JsonSerializer.Serialize(d, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public static List<OneriDayanagi> Dayanaklar(string json) =>
        JsonSerializer.Deserialize<List<OneriDayanagi>>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];

    private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..n];
}

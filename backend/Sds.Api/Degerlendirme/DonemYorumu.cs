using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Sds.Api.Controllers;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Dönem önerisinin dayanağı. Tur: donemOrtalama, donemBasari, sinavOrtalama (Sinav), sinavBasari (Sinav), ciktiDonemBasari (CiktiNo),
/// ciktiSinavBasari (Sinav, CiktiNo), oncekiDonemOrtalama, oncekiDonemBasari, oncekiCiktiBasari (CiktiNo).
/// </summary>
public record DonemDayanagi(string Tur, string? Sinav, int? CiktiNo, decimal Deger, decimal? GercekDeger = null, bool Tutarli = true);

/// <summary>HedefTuru: OgrenmeCiktisi (CiktiNo ile) veya Genel; MÜDEK önlemine dönüştürülürken hedef olarak kullanılır.</summary>
public record DonemOnerisi(string Baslik, string Metin, string HedefTuru, int? CiktiNo, List<DonemDayanagi> Dayanaklar, bool Tutarli, string? TutarlilikNotu);

/// <summary>Önceki değerlendirilmiş dönemin karşılaştırma değerleri (aynı ders kodu).</summary>
public record OncekiDonemVerisi(string DonemAdi, decimal? Ortalama, decimal? BasariOrani, List<SinavOrtalamasi> Sinavlar,
    Dictionary<int, (decimal? Basari, bool TanimDegisti)> Ciktilar);

public record DenetlenmisDonemYorumu(string Yorum, List<DonemOnerisi> Oneriler, List<string> Tutarsizliklar, int DenetlenenSayi);

/// <summary>
/// Dönem değerlendirmesinde yapay zekâ yorumu ve iyileştirme önerileri. Hocanın şartı: yapay zekâ analiz ve değerlendirmede aktif
/// kullanılır. Yönerge: dönem sonu birleşik sonuçlar ve önceki dönemlerle karşılaştırma (değişen çıktı tanımları belirtilir);
/// öneriler başarı verilerine dayanır ve gerçek sayısal analizlerle tutarlıdır; kararlaştırılan önlemler MÜDEK için kaydedilir.
/// Yapay zekâya yalnızca dönem istatistikleri gider (öğrenci kimliği yok). Yorum ve öneriler not değiştirmez; öğretim elemanı
/// önerileri isterse sürekli iyileştirme önlemine dönüştürür.
/// </summary>
public static class DonemYorumu
{
    public const string Amac = "Dönem değerlendirmesi";
    public const int EnFazlaOneri = 6;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly CultureInfo Tr = new("tr-TR");
    private static string S(decimal? d) => d is { } x ? x.ToString("0.##", Inv) : "-";
    private static string T(decimal d) => d.ToString("0.##", Tr);

    public const string Talimat = """
        Sen bir ölçme-değerlendirme uzmanısın. Bir dersin dönem sonu sonuçlarını (bütün sınavların birleşik değerlendirmesi, öğrenme
        çıktılarının sınavlara göre ve dönem genelindeki başarısı, varsa önceki dönemle karşılaştırma) yorumla ve öğretim elemanına
        dönem düzeyinde iyileştirme önerileri yaz.
        Kurallar:
        - Yalnızca verilen sayılara dayan; sayı uydurma. Yüzdeleri en fazla bir ondalıkla, Türkçe ondalık virgülüyle yaz (ör. %54,1).
        - "yorum": 2–4 paragraf, resmî ve edilgen dil. Dönem ağırlıklı ortalaması ve başarı oranı, sınavlar arasındaki değişim (ör. vizeden
          finale), eşiğin altında kalan çıktılar ve önceki döneme göre değişim. Önceki dönemde tanımı değişen çıktıları karşılaştırırken
          bunu belirt. Çıktıları ÖÇ3 biçiminde, yüzdesini numarasının hemen ardından yaz (ör. "ÖÇ4 dönem başarısı %42,5").
        - "oneriler": en fazla 6 somut, uygulanabilir öneri; en önemliler önce. Bir çıktıyla ilgiliyse hedefTuru "cikti" ve ciktiNo,
          değilse "genel" ve ciktiNo 0.
        - Her öneriyi en az bir dayanakla gerekçelendir. Dayanak türleri: donemOrtalama, donemBasari, sinavOrtalama (sinav), sinavBasari
          (sinav), ciktiDonemBasari (ciktiNo), ciktiSinavBasari (sinav, ciktiNo), oncekiDonemOrtalama, oncekiDonemBasari,
          oncekiCiktiBasari (ciktiNo). "sinav" alanına sınav adını veride yazdığı gibi yaz; kullanılmayan alanları "" veya 0 bırak.
        - Öğrenci adı veya numarası yazma.
        """;

    public static JsonObject Sema() => JsonNode.Parse("""
        {
          "type": "object",
          "properties": {
            "yorum": { "type": "string" },
            "oneriler": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "baslik": { "type": "string" },
                  "metin": { "type": "string" },
                  "hedefTuru": { "type": "string", "enum": ["cikti", "genel"] },
                  "ciktiNo": { "type": "integer" },
                  "dayanaklar": {
                    "type": "array",
                    "items": {
                      "type": "object",
                      "properties": {
                        "tur": { "type": "string", "enum": ["donemOrtalama", "donemBasari", "sinavOrtalama", "sinavBasari", "ciktiDonemBasari",
                          "ciktiSinavBasari", "oncekiDonemOrtalama", "oncekiDonemBasari", "oncekiCiktiBasari"] },
                        "sinav": { "type": "string" },
                        "ciktiNo": { "type": "integer" },
                        "deger": { "type": "number" }
                      },
                      "required": ["tur", "sinav", "ciktiNo", "deger"],
                      "additionalProperties": false
                    }
                  }
                },
                "required": ["baslik", "metin", "hedefTuru", "ciktiNo", "dayanaklar"],
                "additionalProperties": false
              }
            }
          },
          "required": ["yorum", "oneriler"],
          "additionalProperties": false
        }
        """)!.AsObject();

    /// <summary>Önceki değerlendirilmiş dönem (seçili dönemden önceki en yakın, erişilebilir olan); yoksa null.</summary>
    public static OncekiDonemVerisi? OncekiDonem(KarsilastirmaYaniti k)
    {
        var sira = k.Donemler.FindIndex(d => d.Secili);
        if (sira <= 0) return null;
        var onceki = k.Donemler.Take(sira).LastOrDefault(d => d.Degerlendirildi && d.Erisilebilir);
        if (onceki is null) return null;
        var ciktilar = new Dictionary<int, (decimal?, bool)>();
        foreach (var c in k.Ciktilar)
            if (c.Degerler.FirstOrDefault(v => v.DersId == onceki.DersId) is { Tanimsiz: false } v) ciktilar[c.SiraNo] = (v.Basari, v.TanimDegisti);
        return new OncekiDonemVerisi(onceki.DonemAdi, onceki.Ortalama, onceki.BasariOrani, onceki.Sinavlar, ciktilar);
    }

    /// <summary>Yapay zekâya giden veri (öğrenci kimliği içermez).</summary>
    public static string VeriOzeti(DonemAnaliziYaniti a, OncekiDonemVerisi? onceki, int ciktiEsigi)
    {
        var g = a.Genel;
        var o = a.Ozet;
        var sb = new StringBuilder();
        sb.AppendLine($"Ders: {g.DersKodu} {g.DersAdi}, {g.AkademikYil} {g.Donem}, {g.Sinif}. sınıf.");
        sb.AppendLine("Değerlendirme: " + (g.OzelPlan && g.Plan is { } p ? string.Join(", ", p.Select(b => $"{b.Ad} %{b.Agirlik}")) : $"Vize %{g.VizeAgirligi}, Final %{g.FinalAgirligi}") +
                      $"; bütünleme finalin yerine geçer. Geçme notu {g.GecmeSiniri}, final alt sınırı {g.FinalAltSiniri}.");
        sb.AppendLine($"Dönem: {o.Toplam} öğrenci; ağırlıklı ortalama {S(o.AgirlikliOrtalama)}, medyan {S(o.Medyan)}, standart sapma {S(o.StandartSapma)}; " +
                      $"başarı oranı %{S(o.BasariOrani)} (başarılı {o.Basarili}, şartlı geçen {o.SartliGecen}, başarısız {o.Basarisiz}).");
        sb.AppendLine("Harf dağılımı: " + string.Join(", ", a.HarfDagilimi.Where(h => h.Sayi > 0).Select(h => $"{h.Harf} {h.Sayi}")));
        sb.AppendLine("\nSınavlar (sinav: giren/kayıtlı, ortalama, medyan, başarı %):");
        foreach (var s in a.Sinavlar)
            sb.AppendLine($"{s.Sinav}: {s.Giren}/{s.Toplam}, ortalama {S(s.Ortalama)}, medyan {S(s.Medyan)}, başarı %{S(s.BasariOrani)}");
        sb.AppendLine($"\nÖğrenme çıktıları (ciktiNo: açıklama; sınavlara göre başarı %; dönem başarısı %). Çıktı başarı eşiği %{ciktiEsigi}:");
        foreach (var c in a.Ciktilar)
            sb.AppendLine($"ÖÇ{c.SiraNo}: {c.Aciklama}; " + string.Join(", ", c.Sinavlar.Select(x => $"{x.Sinav} {S(x.Basari)}")) + $"; dönem {S(c.DonemBasarisi)}");
        if (onceki is null) sb.AppendLine("\nÖnceki dönem: karşılaştırılabilecek değerlendirilmiş dönem yok.");
        else
        {
            sb.AppendLine($"\nÖnceki dönem ({onceki.DonemAdi}): ağırlıklı ortalama {S(onceki.Ortalama)}, başarı oranı %{S(onceki.BasariOrani)}; " +
                          string.Join(", ", onceki.Sinavlar.Select(x => $"{x.Sinav} ortalama {S(x.Ortalama)}")));
            foreach (var (no, (basari, degisti)) in onceki.Ciktilar.OrderBy(x => x.Key))
                sb.AppendLine($"Önceki ÖÇ{no}: {S(basari)}" + (degisti ? " (tanımı bu dönemde değişti)" : ""));
        }
        return sb.ToString();
    }

    /// <summary>Dayanağın gerçek değeri; böyle bir sınav/çıktı yoksa null.</summary>
    public static decimal? GercekDeger(DonemDayanagi d, DonemAnaliziYaniti a, OncekiDonemVerisi? onceki)
    {
        DonemSinavIstatistigi? Sinav() => a.Sinavlar.FirstOrDefault(s => Esit(s.Sinav, d.Sinav));
        DonemCiktisi? Cikti() => d.CiktiNo is { } n ? a.Ciktilar.FirstOrDefault(c => c.SiraNo == n) : null;
        return d.Tur switch
        {
            "donemOrtalama" => a.Ozet.AgirlikliOrtalama,
            "donemBasari" => a.Ozet.BasariOrani,
            "sinavOrtalama" => Sinav()?.Ortalama,
            "sinavBasari" => Sinav()?.BasariOrani,
            "ciktiDonemBasari" => Cikti()?.DonemBasarisi,
            "ciktiSinavBasari" => Cikti()?.Sinavlar.FirstOrDefault(s => Esit(s.Sinav, d.Sinav))?.Basari,
            "oncekiDonemOrtalama" => onceki?.Ortalama,
            "oncekiDonemBasari" => onceki?.BasariOrani,
            "oncekiCiktiBasari" => d.CiktiNo is { } n && onceki?.Ciktilar.TryGetValue(n, out var v) == true ? v.Basari : null,
            _ => null,
        };
    }

    /// <summary>Sınav adları gevşek eşlenir: "Vize" ile "Ara Sınav (Vize)" aynıdır.</summary>
    private static bool Esit(string sinav, string? ad)
    {
        if (string.IsNullOrWhiteSpace(ad)) return false;
        var x = sinav.ToLower(Tr);
        var y = ad.Trim().ToLower(Tr);
        return x == y || x.Contains(y) || y.Contains(x);
    }

    public static string DayanakMetni(DonemDayanagi d) => d.Tur switch
    {
        "donemOrtalama" => $"dönem ortalaması {T(d.Deger)}",
        "donemBasari" => $"dönem başarı oranı %{T(d.Deger)}",
        "sinavOrtalama" => $"{d.Sinav} ortalaması {T(d.Deger)}",
        "sinavBasari" => $"{d.Sinav} başarı oranı %{T(d.Deger)}",
        "ciktiDonemBasari" => $"ÖÇ{d.CiktiNo} dönem başarısı %{T(d.Deger)}",
        "ciktiSinavBasari" => $"ÖÇ{d.CiktiNo} {d.Sinav} başarısı %{T(d.Deger)}",
        "oncekiDonemOrtalama" => $"önceki dönem ortalaması {T(d.Deger)}",
        "oncekiDonemBasari" => $"önceki dönem başarı oranı %{T(d.Deger)}",
        "oncekiCiktiBasari" => $"önceki dönem ÖÇ{d.CiktiNo} başarısı %{T(d.Deger)}",
        _ => d.Tur,
    };

    private static bool Yakin(decimal g, decimal y) => Math.Abs(g - y) <= OneriUretici.OranToleransi || OneriUretici.YuvarlanmisHali(g, y, 0);

    /// <summary>Yanıtı okur; dayanakları ve yorum ile öneri metinlerindeki sayıları dönem analiziyle karşılaştırır.</summary>
    public static DenetlenmisDonemYorumu Denetle(string json, DonemAnaliziYaniti a, OncekiDonemVerisi? onceki)
    {
        JsonNode? kok;
        try { kok = JsonNode.Parse(json); }
        catch (JsonException) { throw new YapayZeka.YzHatasi("Yapay zekâ yanıtı geçerli JSON değil; tekrar deneyin."); }
        var yorum = DegerlendirmeTaslagi.TurkceOndalik((kok?["yorum"]?.GetValue<string>() ?? "").Trim());
        if (yorum.Length == 0) throw new YapayZeka.YzHatasi("Yapay zekâ boş bir yorum döndürdü; tekrar deneyin.");
        var tutarsizliklar = new List<string>();
        var denetlenen = 0;

        void MetniDenetle(string metin)
        {
            foreach (var (ifade, tutarli, gercek) in MetinDenetimi(metin, a, onceki))
            {
                denetlenen++;
                if (!tutarli) tutarsizliklar.Add(gercek is { } g ? $"Metinde \"{ifade}\" yazıyor, analizde {T(g)}" : $"Metinde \"{ifade}\" yazıyor, analizde böyle bir çıktı yok");
            }
        }
        MetniDenetle(yorum);

        var oneriler = new List<DonemOnerisi>();
        foreach (var o in (kok?["oneriler"] as JsonArray ?? []).OfType<JsonObject>().Take(EnFazlaOneri))
        {
            try
            {
                var baslik = DegerlendirmeTaslagi.TurkceOndalik((o["baslik"]?.GetValue<string>() ?? "").Trim());
                var metin = DegerlendirmeTaslagi.TurkceOndalik((o["metin"]?.GetValue<string>() ?? "").Trim());
                if (baslik.Length == 0 && metin.Length == 0) continue;
                var ciktiNo = o["ciktiNo"]?.GetValue<int>() is int n && n > 0 && a.Ciktilar.Any(c => c.SiraNo == n) ? n : (int?)null;
                var hedef = o["hedefTuru"]?.GetValue<string>() == "cikti" && ciktiNo is not null ? "OgrenmeCiktisi" : "Genel";
                var dayanaklar = (o["dayanaklar"] as JsonArray ?? []).OfType<JsonObject>().Select(d =>
                {
                    var sinav = (d["sinav"]?.GetValue<string>() ?? "").Trim();
                    var x = new DonemDayanagi(d["tur"]?.GetValue<string>() ?? "", sinav.Length == 0 ? null : sinav,
                        d["ciktiNo"]?.GetValue<int>() is int c && c > 0 ? c : null, d["deger"]?.GetValue<decimal>() ?? 0);
                    var g = GercekDeger(x, a, onceki);
                    return x with { GercekDeger = g, Tutarli = g is { } v && Yakin(v, x.Deger) };
                }).ToList();
                denetlenen += dayanaklar.Count;
                var tutarsiz = dayanaklar.Where(d => !d.Tutarli).ToList();
                var once = tutarsizliklar.Count;
                MetniDenetle(metin);
                var metinTutarsiz = tutarsizliklar.Skip(once).ToList();
                var notlar = tutarsiz.Select(d => d.GercekDeger is { } g ? $"{DayanakMetni(d)} denmiş, analizde {T(g)}" : $"{DayanakMetni(d)}: analizde böyle bir değer yok")
                    .Concat(metinTutarsiz).ToList();
                string? not = dayanaklar.Count == 0 ? "Gerekçesiz: öneri hiçbir analiz sayısına dayanmıyor."
                    : notlar.Count == 0 ? null : "Tutarsız: " + string.Join("; ", notlar);
                tutarsizliklar.AddRange(notlar.Except(metinTutarsiz));
                oneriler.Add(new DonemOnerisi(Kisalt(baslik.Length == 0 ? metin : baslik, 200), Kisalt(metin, 2000), hedef, ciktiNo, dayanaklar, not is null, not));
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException) { }
        }
        return new DenetlenmisDonemYorumu(yorum, oneriler, tutarsizliklar.Distinct().ToList(), denetlenen);
    }

    private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";

    /// <summary>
    /// Metindeki sayıları dönem analiziyle karşılaştırır. Dönem metni birden çok sınavı ve önceki dönemi anar; bu yüzden bir değer,
    /// bağlamındaki adaylardan herhangi biriyle uyuşuyorsa tutarlıdır: çıktı yüzdesi o çıktının dönem, sınav veya önceki dönem
    /// başarısıyla; ortalama dönem, sınav veya önceki dönem ortalamalarıyla; başarı oranı dönem, sınav veya önceki dönem oranlarıyla
    /// ya da aynı cümlede anılan çıktıların başarısıyla.
    /// </summary>
    public static List<(string Ifade, bool Tutarli, decimal? Gercek)> MetinDenetimi(string metin, DonemAnaliziYaniti a, OncekiDonemVerisi? onceki)
    {
        var sonuc = new List<(string, bool, decimal?)>();
        void Ekle(string ifade, decimal y, IEnumerable<decimal?> adaylar)
        {
            var liste = adaylar.Where(x => x is not null).Select(x => x!.Value).ToList();
            sonuc.Add((ifade.Trim(), liste.Any(g => Yakin(g, y)), liste.Count == 0 ? null : liste.OrderBy(g => Math.Abs(g - y)).First()));
        }
        IEnumerable<decimal?> CiktiAdaylari(int no)
        {
            var c = a.Ciktilar.FirstOrDefault(x => x.SiraNo == no);
            if (c is null) yield break;
            yield return c.DonemBasarisi;
            foreach (var s in c.Sinavlar) yield return s.Basari;
            if (onceki?.Ciktilar.TryGetValue(no, out var v) == true) yield return v.Basari;
        }
        foreach (Match m in DegerlendirmeTaslagi.CiktiYuzde.Matches(metin))
            Ekle(m.Value, DegerlendirmeTaslagi.Oku(m.Groups[2].Value), CiktiAdaylari(int.Parse(m.Groups[1].Value)));
        foreach (Match m in DegerlendirmeTaslagi.YuzdeIleCikti.Matches(metin))
            Ekle(m.Value, DegerlendirmeTaslagi.Oku(m.Groups[1].Value), CiktiAdaylari(int.Parse(m.Groups[2].Value)));

        var ozetMetni = DegerlendirmeTaslagi.Olcek.Replace(metin, " ");
        var ortalamalar = new List<decimal?> { a.Ozet.AgirlikliOrtalama, onceki?.Ortalama }
            .Concat(a.Sinavlar.Select(s => s.Ortalama)).Concat(onceki?.Sinavlar.Select(s => s.Ortalama) ?? []).ToList();
        foreach (Match m in DegerlendirmeTaslagi.Ortalama.Matches(ozetMetni)) Ekle(m.Value, DegerlendirmeTaslagi.Oku(m.Groups[1].Value), ortalamalar);
        foreach (Match m in DegerlendirmeTaslagi.Medyan.Matches(ozetMetni))
            Ekle(m.Value, DegerlendirmeTaslagi.Oku(m.Groups[1].Value), a.Sinavlar.Select(s => s.Medyan).Append(a.Ozet.Medyan));
        foreach (Match m in DegerlendirmeTaslagi.Sapma.Matches(ozetMetni))
            Ekle(m.Value, DegerlendirmeTaslagi.Oku(m.Groups[1].Value), a.Sinavlar.Select(s => s.StandartSapma).Append(a.Ozet.StandartSapma));
        var oranlar = new List<decimal?> { a.Ozet.BasariOrani, onceki?.BasariOrani }.Concat(a.Sinavlar.Select(s => s.BasariOrani))
            .Concat(onceki?.Sinavlar.Select(s => s.BasariOrani) ?? []).ToList();
        foreach (Match m in DegerlendirmeTaslagi.BasariOrani.Matches(metin))
            Ekle(m.Value, DegerlendirmeTaslagi.Oku(m.Groups[1].Value), oranlar.Concat(DegerlendirmeTaslagi.CumledekiCiktilar(metin, m.Index).SelectMany(CiktiAdaylari)));
        return sonuc;
    }

    /// <summary>
    /// Deneme sağlayıcısı için yerel yorum (yapay zekâ değildir): dönem sayıları, eşiğin altındaki çıktılar ve önceki döneme göre
    /// düşüşler doğrudan analizden yazılır.
    /// </summary>
    public static string KuralTabanli(DonemAnaliziYaniti a, OncekiDonemVerisi? onceki, int ciktiEsigi)
    {
        var o = a.Ozet;
        var sb = new StringBuilder($"Dönem sonunda {o.Toplam} öğrencinin ağırlıklı ortalaması {T(o.AgirlikliOrtalama ?? 0)}, dönem başarı oranı %{T(o.BasariOrani ?? 0)} olarak gerçekleşmiştir.");
        foreach (var s in a.Sinavlar.Where(s => s.Ortalama is not null)) sb.Append($" {s.Sinav} ortalaması {T(s.Ortalama!.Value)}.");
        if (onceki?.Ortalama is { } po) sb.Append($"\n\nÖnceki dönemde ({onceki.DonemAdi}) ağırlıklı ortalama {T(po)} idi.");
        var dizi = new JsonArray();
        JsonObject D(string tur, decimal deger, int cikti = 0, string sinav = "") => new() { ["tur"] = tur, ["sinav"] = sinav, ["ciktiNo"] = cikti, ["deger"] = deger };
        foreach (var c in a.Ciktilar.Where(c => c.DonemBasarisi < ciktiEsigi).OrderBy(c => c.DonemBasarisi).Take(EnFazlaOneri))
            dizi.Add(new JsonObject
            {
                ["baslik"] = $"ÖÇ{c.SiraNo} konularını gelecek dönemde pekiştirin",
                ["metin"] = $"ÖÇ{c.SiraNo} dönem başarısı %{T(c.DonemBasarisi!.Value)} ile %{ciktiEsigi} eşiğinin altında kaldı. Bu çıktıya ders planında daha fazla süre ve uygulama ayrılması önerilir.",
                ["hedefTuru"] = "cikti", ["ciktiNo"] = c.SiraNo,
                ["dayanaklar"] = new JsonArray(D("ciktiDonemBasari", c.DonemBasarisi!.Value, c.SiraNo)),
            });
        return new JsonObject { ["yorum"] = sb.ToString(), ["oneriler"] = dizi }.ToJsonString();
    }
}

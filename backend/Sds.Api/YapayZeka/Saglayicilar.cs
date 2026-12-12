using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using Google.GenAI;
using Google.GenAI.Types;
using Sds.Api.Domain;

namespace Sds.Api.YapayZeka;

/// <summary>Sağlayıcıdan bağımsız istek: sistem talimatı, (kimliksizleştirilmiş) kullanıcı metni ve isteğe bağlı JSON şeması.</summary>
public record YzIstegi(string Sistem, string Mesaj, JsonObject? JsonSemasi = null, int MaksimumToken = 16000,
    IReadOnlyList<YzEki>? Ekler = null, string? DenemeYaniti = null);

/// <summary>İsteğe eklenen belge (yalnızca PDF; sağlayıcıya olduğu gibi gönderilir, maskelenemez).</summary>
public record YzEki(string Ad, string MimeTuru, byte[] Veri);

/// <summary>Yanıt metni ve yanıtı üreten modelin sağlayıcının bildirdiği adı/sürümü.</summary>
public record YzYaniti(string Metin, string Model, int? GirdiTokeni, int? CiktiTokeni);

/// <summary>
/// Sağlayıcıya ulaşılamadığında veya istek reddedildiğinde; mesaj kullanıcıya gösterilebilir. Gecici: sağlayıcının yoğunluk,
/// istek sınırı veya sunucu hatası gibi kısa sürede kendiliğinden geçen bir durumu (tekrar denenir).
/// </summary>
public class YzHatasi(string mesaj, Exception? ic = null, bool gecici = false) : Exception(mesaj, ic)
{
    public bool Gecici { get; } = gecici;
}

public interface IYzSaglayici
{
    YzSaglayiciTuru Tur { get; }
    /// <summary>Gerekli API anahtarı yapılandırılmış mı (anahtarın kendisi hiçbir yere döndürülmez)</summary>
    bool Hazir { get; }
    Task<YzYaniti> TamamlaAsync(YzIstegi istek, string model, CancellationToken iptal = default);
}

/// <summary>
/// API anahtarı gerektirmeyen yerel sağlayıcı: ağ çağrısı yapmaz. JSON şeması verilmişse şemaya uyan boş/varsayılan bir nesne,
/// verilmemişse aldığı metnin kısa bir özetini döndürür. Geliştirme, test ve anahtarsız tanıtım içindir.
/// </summary>
public class DenemeSaglayici : IYzSaglayici
{
    public const string ModelAdi = "sds-deneme-1";
    public YzSaglayiciTuru Tur => YzSaglayiciTuru.Deneme;
    public bool Hazir => true;

    public Task<YzYaniti> TamamlaAsync(YzIstegi istek, string model, CancellationToken iptal = default)
    {
        // Özellik, Deneme sağlayıcısının ne yanıtlayacağını (ör. kural tabanlı yerel ayrıştırma sonucu) kendisi verebilir
        var metin = istek.DenemeYaniti ?? (istek.JsonSemasi is { } sema
            ? Ornek(sema)!.ToJsonString()
            : $"Deneme sağlayıcısı yanıtı. Alınan metin ({istek.Mesaj.Length} karakter): {Kisalt(istek.Mesaj, 300)}");
        return Task.FromResult(new YzYaniti(metin, ModelAdi, istek.Sistem.Length + istek.Mesaj.Length, metin.Length));
    }

    private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    /// <summary>JSON şemasından en küçük geçerli örnek: nesnede zorunlu alanlar, dizide boş dizi, metinde "", sayıda 0.</summary>
    private static JsonNode? Ornek(JsonNode? sema)
    {
        var tur = sema?["type"]?.GetValue<string>();
        return tur switch
        {
            "object" => new JsonObject((sema!["properties"] as JsonObject ?? [])
                .Select(p => KeyValuePair.Create(p.Key, Ornek(p.Value)))),
            "array" => new JsonArray(),
            "string" => JsonValue.Create(sema!["enum"] is JsonArray { Count: > 0 } e ? e[0]!.GetValue<string>() : ""),
            "integer" or "number" => JsonValue.Create(0),
            "boolean" => JsonValue.Create(false),
            _ => null,
        };
    }
}

/// <summary>Anthropic Claude (resmî C# SDK). Ret durumunda sunucu taraflı yedek model devreye girer.</summary>
public class ClaudeSaglayici(YzAnahtarlari anahtarlar) : IYzSaglayici
{
    public const string AnahtarAyari = "Yz:Claude:ApiKey";
    private string? Anahtar => anahtarlar.Oku(YzSaglayiciTuru.Claude);
    public YzSaglayiciTuru Tur => YzSaglayiciTuru.Claude;
    public bool Hazir => !string.IsNullOrWhiteSpace(Anahtar);

    public async Task<YzYaniti> TamamlaAsync(YzIstegi istek, string model, CancellationToken iptal = default)
    {
        if (Anahtar is not { } anahtar) throw new YzHatasi("Claude API anahtarı tanımlı değil. Bilgi işlem anahtarı Yapay Zekâ ekranından girmelidir.");
        AnthropicClient istemci = new() { ApiKey = anahtar };
        var parametreler = new MessageCreateParams
        {
            Model = model,
            MaxTokens = istek.MaksimumToken,
            System = istek.Sistem,
            Messages = [new BetaUserMessageParam { Content = Icerik(istek) }],
            // Güvenlik sınıflandırıcısı reddederse yanıt, sunucu tarafında uygun yedek modelle üretilir
            Betas = [AnthropicBeta.ServerSideFallback2026_07_01],
            Fallbacks = new Default(),
            OutputConfig = istek.JsonSemasi is { } sema
                ? new BetaOutputConfig { Format = new BetaJsonOutputFormat { Schema = Sema(sema) } }
                : null,
        };
        try
        {
            var yanit = await istemci.Beta.Messages.Create(parametreler, cancellationToken: iptal);
            if (yanit.StopReason == "refusal")
                throw new YzHatasi("Claude bu isteği yanıtlamayı reddetti.");
            if (yanit.StopReason == "max_tokens")
                throw new YzHatasi("Claude yanıtı azami uzunlukta kesildi; daha kısa bir girdiyle tekrar deneyin.");
            var metin = string.Concat(yanit.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
            return new YzYaniti(metin, yanit.Model.ToString() ?? model, (int?)yanit.Usage.InputTokens, (int?)yanit.Usage.OutputTokens);
        }
        catch (AnthropicUnauthorizedException e) { throw new YzHatasi("Claude API anahtarı geçersiz.", e); }
        catch (AnthropicRateLimitException e) { throw new YzHatasi("Claude istek sınırına ulaşıldı; biraz sonra tekrar deneyin.", e, gecici: true); }
        catch (AnthropicApiException e) { throw new YzHatasi($"Claude isteği başarısız: {e.Message}", e, gecici: GeciciMi(e.Message)); }
        catch (AnthropicIOException e) { throw new YzHatasi("Claude'a bağlanılamadı.", e, gecici: true); }
    }

    /// <summary>PDF ekleri metinden önce belge bloğu olarak gönderilir.</summary>
    private static List<BetaContentBlockParam> Icerik(YzIstegi istek)
    {
        var bloklar = new List<BetaContentBlockParam>();
        foreach (var ek in istek.Ekler ?? [])
            bloklar.Add(new BetaRequestDocumentBlock { Source = new BetaBase64PdfSource { Data = Convert.ToBase64String(ek.Veri) }, Title = ek.Ad });
        bloklar.Add(new BetaTextBlockParam { Text = istek.Mesaj });
        return bloklar;
    }

    /// <summary>Sağlayıcı mesajından geçici durum (yoğunluk, istek sınırı, sunucu hatası) tanıma.</summary>
    public static bool GeciciMi(string mesaj) =>
        new[] { "high demand", "overloaded", "unavailable", "resource_exhausted", "rate limit", "try again later", "429", "500", "502", "503", "504", "529" }
            .Any(k => mesaj.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static Dictionary<string, JsonElement> Sema(JsonObject sema) =>
        sema.ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value));
}

/// <summary>Google Gemini (resmî .NET SDK, Gemini Developer API).</summary>
public class GeminiSaglayici(YzAnahtarlari anahtarlar) : IYzSaglayici
{
    public const string AnahtarAyari = "Yz:Gemini:ApiKey";
    private string? Anahtar => anahtarlar.Oku(YzSaglayiciTuru.Gemini);
    public YzSaglayiciTuru Tur => YzSaglayiciTuru.Gemini;
    public bool Hazir => !string.IsNullOrWhiteSpace(Anahtar);

    public async Task<YzYaniti> TamamlaAsync(YzIstegi istek, string model, CancellationToken iptal = default)
    {
        if (Anahtar is not { } anahtar) throw new YzHatasi("Gemini API anahtarı tanımlı değil. Bilgi işlem anahtarı Yapay Zekâ ekranından girmelidir.");
        var istemci = new Client(apiKey: anahtar);
        var ayar = new GenerateContentConfig
        {
            SystemInstruction = new Google.GenAI.Types.Content { Parts = [new Part { Text = istek.Sistem }] },
            MaxOutputTokens = istek.MaksimumToken,
            // Görevler (ayrıştırma, eşleştirme, öneri) verilen veriye dayanır; düşük düşünme düzeyi yanıtı dakikalardan saniyelere indirir
            ThinkingConfig = new ThinkingConfig { ThinkingLevel = ThinkingLevel.Low },
        };
        if (istek.JsonSemasi is { } sema)
        {
            ayar.ResponseMimeType = "application/json";
            ayar.ResponseJsonSchema = JsonSerializer.SerializeToElement(sema);
        }
        try
        {
            var parcalar = (istek.Ekler ?? []).Select(ek => new Part { InlineData = new Blob { Data = ek.Veri, MimeType = ek.MimeTuru } }).ToList();
            parcalar.Add(new Part { Text = istek.Mesaj });
            var icerik = new List<Google.GenAI.Types.Content> { new() { Role = "user", Parts = parcalar } };
            var yanit = await istemci.Models.GenerateContentAsync(model: model, contents: icerik, config: ayar, cancellationToken: iptal);
            var aday = yanit.Candidates?.FirstOrDefault();
            var metin = string.Concat(aday?.Content?.Parts?.Select(p => p.Text) ?? []);
            if (string.IsNullOrEmpty(metin))
                throw new YzHatasi($"Gemini boş yanıt döndürdü{(aday?.FinishReason is { } f ? $" ({f})" : "")}.");
            return new YzYaniti(metin, yanit.ModelVersion ?? model, yanit.UsageMetadata?.PromptTokenCount, yanit.UsageMetadata?.CandidatesTokenCount);
        }
        catch (YzHatasi) { throw; }
        catch (OperationCanceledException) { throw; }
        // ApiException (ClientError / ServerError) HttpRequestException'dan türer; geçicilik HTTP durum koduna göre belirlenir
        catch (ApiException e) { throw HataSiniflandir(e.StatusCode, e.Message, model, e); }
        catch (HttpRequestException e) { throw new YzHatasi("Gemini'ye bağlanılamadı.", e, gecici: true); }
        catch (Exception e) { throw new YzHatasi($"Gemini isteği başarısız: {e.Message}", e); }
    }

    /// <summary>İstek sınırı (429), zaman aşımı (408) ve sunucu hataları (5xx) geçicidir; 400/401/403/404 kalıcıdır.</summary>
    public static bool GeciciKod(int durumKodu) => durumKodu is 408 or 429 or >= 500;

    /// <summary>
    /// Gemini API hatasını kullanıcıya gösterilecek Türkçe mesaja çevirir. Günlük kota (ücretsiz katmanda model başına günlük istek
    /// sınırı) dolduysa tekrar denemek boşunadır: kalıcı sayılır ve ne yapılabileceği yazılır. Dakikalık sınır ve sunucu hataları
    /// geçicidir (tekrar denenir). Sağlayıcının uzun ayrıntı metni kayda kısaltılarak geçer.
    /// </summary>
    public static YzHatasi HataSiniflandir(int durumKodu, string mesaj, string model, Exception? ic = null)
    {
        if (durumKodu == 429 && (mesaj.Contains("PerDay", StringComparison.OrdinalIgnoreCase) || mesaj.Contains("per day", StringComparison.OrdinalIgnoreCase)))
            return new YzHatasi($"Gemini'nin günlük kullanım sınırı doldu (model: {model}). Ücretsiz katmanda her model için günlük istek sınırı vardır ve " +
                "sınır gün içinde kendiliğinden yenilenir. Beklemeden devam etmek için Yönetim → Yapay Zekâ ekranından başka bir Gemini modeli " +
                "seçin veya Google AI Studio'da faturalandırmayı açın.", ic, gecici: false);
        if (durumKodu == 401 || durumKodu == 403 || mesaj.Contains("API key not valid", StringComparison.OrdinalIgnoreCase))
            return new YzHatasi("Gemini API anahtarı geçersiz veya yetkisiz. Anahtarı Google AI Studio'da kontrol edip Yapay Zekâ ekranından yeniden girin.", ic, gecici: false);
        if (durumKodu == 404)
            return new YzHatasi($"Gemini modeli bulunamadı veya bu anahtarla kullanılamıyor (model: {model}). Yönetim → Yapay Zekâ ekranından başka bir model seçin.", ic, gecici: false);
        var ilkSatir = mesaj.Split((char)10, (char)13)[0].Trim();
        return new YzHatasi($"Gemini isteği başarısız: {(ilkSatir.Length > 300 ? ilkSatir[..300] + "…" : ilkSatir)}", ic, gecici: GeciciKod(durumKodu));
    }
}

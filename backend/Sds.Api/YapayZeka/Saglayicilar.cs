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
public record YzIstegi(string Sistem, string Mesaj, JsonObject? JsonSemasi = null, int MaksimumToken = 16000);

/// <summary>Yanıt metni ve yanıtı üreten modelin sağlayıcının bildirdiği adı/sürümü.</summary>
public record YzYaniti(string Metin, string Model, int? GirdiTokeni, int? CiktiTokeni);

/// <summary>Sağlayıcıya ulaşılamadığında veya istek reddedildiğinde; mesaj kullanıcıya gösterilebilir.</summary>
public class YzHatasi(string mesaj, Exception? ic = null) : Exception(mesaj, ic);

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
        var metin = istek.JsonSemasi is { } sema
            ? Ornek(sema)!.ToJsonString()
            : $"Deneme sağlayıcısı yanıtı. Alınan metin ({istek.Mesaj.Length} karakter): {Kisalt(istek.Mesaj, 300)}";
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
public class ClaudeSaglayici(IConfiguration yapilandirma) : IYzSaglayici
{
    public const string AnahtarAyari = "Yz:Claude:ApiKey";
    private string? Anahtar => yapilandirma[AnahtarAyari];
    public YzSaglayiciTuru Tur => YzSaglayiciTuru.Claude;
    public bool Hazir => !string.IsNullOrWhiteSpace(Anahtar);

    public async Task<YzYaniti> TamamlaAsync(YzIstegi istek, string model, CancellationToken iptal = default)
    {
        if (!Hazir) throw new YzHatasi($"Claude API anahtarı tanımlı değil ({AnahtarAyari}).");
        AnthropicClient istemci = new() { ApiKey = Anahtar };
        var parametreler = new MessageCreateParams
        {
            Model = model,
            MaxTokens = istek.MaksimumToken,
            System = istek.Sistem,
            Messages = [new BetaUserMessageParam { Content = istek.Mesaj }],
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
        catch (AnthropicRateLimitException e) { throw new YzHatasi("Claude istek sınırına ulaşıldı; biraz sonra tekrar deneyin.", e); }
        catch (AnthropicApiException e) { throw new YzHatasi($"Claude isteği başarısız: {e.Message}", e); }
        catch (AnthropicIOException e) { throw new YzHatasi("Claude'a bağlanılamadı.", e); }
    }

    private static Dictionary<string, JsonElement> Sema(JsonObject sema) =>
        sema.ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value));
}

/// <summary>Google Gemini (resmî .NET SDK, Gemini Developer API).</summary>
public class GeminiSaglayici(IConfiguration yapilandirma) : IYzSaglayici
{
    public const string AnahtarAyari = "Yz:Gemini:ApiKey";
    private string? Anahtar => yapilandirma[AnahtarAyari];
    public YzSaglayiciTuru Tur => YzSaglayiciTuru.Gemini;
    public bool Hazir => !string.IsNullOrWhiteSpace(Anahtar);

    public async Task<YzYaniti> TamamlaAsync(YzIstegi istek, string model, CancellationToken iptal = default)
    {
        if (!Hazir) throw new YzHatasi($"Gemini API anahtarı tanımlı değil ({AnahtarAyari}).");
        var istemci = new Client(apiKey: Anahtar);
        var ayar = new GenerateContentConfig
        {
            SystemInstruction = new Google.GenAI.Types.Content { Parts = [new Part { Text = istek.Sistem }] },
            MaxOutputTokens = istek.MaksimumToken,
        };
        if (istek.JsonSemasi is { } sema)
        {
            ayar.ResponseMimeType = "application/json";
            ayar.ResponseJsonSchema = JsonSerializer.SerializeToElement(sema);
        }
        try
        {
            var yanit = await istemci.Models.GenerateContentAsync(model: model, contents: istek.Mesaj, config: ayar, cancellationToken: iptal);
            var aday = yanit.Candidates?.FirstOrDefault();
            var metin = string.Concat(aday?.Content?.Parts?.Select(p => p.Text) ?? []);
            if (string.IsNullOrEmpty(metin))
                throw new YzHatasi($"Gemini boş yanıt döndürdü{(aday?.FinishReason is { } f ? $" ({f})" : "")}.");
            return new YzYaniti(metin, yanit.ModelVersion ?? model, yanit.UsageMetadata?.PromptTokenCount, yanit.UsageMetadata?.CandidatesTokenCount);
        }
        catch (YzHatasi) { throw; }
        catch (OperationCanceledException) { throw; }
        catch (Exception e) { throw new YzHatasi($"Gemini isteği başarısız: {e.Message}", e); }
    }
}

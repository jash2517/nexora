using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nexora.Core;

[JsonConverter(typeof(JsonStringEnumConverter<AiProviderKind>))]
public enum AiProviderKind { none, groq, gemini, ollama }

public enum AiMode { off, byok, local }

public enum AiErrorCode { auth, quota, offline, timeout, modelUnavailable, cancelled, invalidResponse }

public sealed record AiModelPreset(string ModelId, string Label, string Badge);

public static class AiAssistantCatalog
{
    public const string DefaultCloudLlama70B = "llama-3.3-70b-versatile";
    public const string DefaultLocalLlama70B = "llama3.3:70b";
    public const string DefaultGeminiModel = "gemini-2.5-flash";

    private static readonly AiModelPreset[] GroqPresets =
    [
        new(DefaultCloudLlama70B, "Llama 3.3 70B", "70B Default"),
        new("llama-3.1-8b-instant", "Llama 3.1 8B", "Fast"),
        new("deepseek-r1-distill-llama-70b", "DeepSeek R1 70B", "Reasoning")
    ];

    private static readonly AiModelPreset[] GeminiPresets =
    [
        new(DefaultGeminiModel, "Gemini 2.5 Flash", "Default"),
        new("gemini-2.5-pro", "Gemini 2.5 Pro", "Pro")
    ];

    private static readonly AiModelPreset[] LocalLlamaPresets =
    [
        new(DefaultLocalLlama70B, "Llama 3.3 70B", "70B Default"),
        new("llama3.1:70b", "Llama 3.1 70B", "70B"),
        new("llama3.2", "Llama 3.2", "3B Light")
    ];

    public static AiMode GetMode(AiProviderKind provider) => provider switch
    {
        AiProviderKind.groq or AiProviderKind.gemini => AiMode.byok,
        AiProviderKind.ollama => AiMode.local,
        _ => AiMode.off
    };

    public static bool IsByok(AiProviderKind provider) => GetMode(provider) == AiMode.byok;

    public static string? SecretKeyFor(AiProviderKind provider) => provider switch
    {
        AiProviderKind.groq => "ai.groq.key",
        AiProviderKind.gemini => "ai.gemini.key",
        _ => null
    };

    public static string DefaultModelFor(AiProviderKind provider) => provider switch
    {
        AiProviderKind.groq => DefaultCloudLlama70B,
        AiProviderKind.gemini => DefaultGeminiModel,
        AiProviderKind.ollama => DefaultLocalLlama70B,
        _ => ""
    };

    public static string ResolveModel(AssistantConfig config) =>
        string.IsNullOrWhiteSpace(config.ModelId)
            ? DefaultModelFor(config.Provider)
            : config.ModelId.Trim();

    public static IReadOnlyList<AiModelPreset> GetPresets(AiProviderKind provider) => provider switch
    {
        AiProviderKind.groq => GroqPresets,
        AiProviderKind.gemini => GeminiPresets,
        AiProviderKind.ollama => LocalLlamaPresets,
        _ => []
    };

    public static string FormatBadge(AssistantConfig config) => config.Provider switch
    {
        AiProviderKind.none => "Disconnected",
        AiProviderKind.groq => $"BYOK · Groq · {ResolveModel(config)}",
        AiProviderKind.gemini => $"BYOK · Gemini · {ResolveModel(config)}",
        AiProviderKind.ollama => $"Local Llama · {ResolveModel(config)}",
        _ => "Disconnected"
    };
}

public sealed record AssistantConfig
{
    public int SchemaVersion { get; init; } = 1;
    public AiProviderKind Provider { get; init; } = AiProviderKind.none;
    public string ModelId { get; init; } = "";
    public string OllamaBaseUrl { get; init; } = "http://127.0.0.1:11434";
    public bool AllowRemoteOllama { get; init; }
    public bool HistoryEnabled { get; init; }
}

public sealed record AiChatMessage(string Role, string Text, DateTimeOffset TimestampUtc);

public sealed record AiStreamEvent(string RequestId, bool IsComplete, string? DeltaText, AiErrorCode? ErrorCode, string? ErrorMessage);

public interface ISecretVault
{
    void SaveSecret(string key, string secret);
    string? ReadSecret(string key);
    void DeleteSecret(string key);
    bool HasSecret(string key);
}

public sealed class InMemorySecretVault : ISecretVault
{
    private readonly Dictionary<string, string> _secrets = new(StringComparer.Ordinal);
    public void SaveSecret(string key, string secret) => _secrets[key] = secret;
    public string? ReadSecret(string key) => _secrets.GetValueOrDefault(key);
    public void DeleteSecret(string key) => _secrets.Remove(key);
    public bool HasSecret(string key) => _secrets.ContainsKey(key);
}

public static class AiEndpointValidator
{
    public static bool IsAllowedCloudHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        (uri.Host.Equals("api.groq.com", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase));

    public static bool IsLoopbackUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
        uri.IsLoopback;
}

public sealed class AssistantConfigStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    private readonly string _filePath;
    public AssistantConfig Config { get; private set; } = new();
    public event Action? Changed;

    public AssistantConfigStore(string filePath)
    {
        _filePath = filePath;
        Load();
    }

    public void Load()
    {
        if (!File.Exists(_filePath)) return;
        try
        {
            Config = JsonSerializer.Deserialize<AssistantConfig>(File.ReadAllText(_filePath, Encoding.UTF8), JsonOpts) ?? new();
        }
        catch { AtomicFileStore.QuarantineCorruptFile(_filePath); }
    }

    public void Save(AssistantConfig cfg)
    {
        Config = cfg;
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(cfg, JsonOpts));
        AtomicFileStore.WriteBytesAtomically(_filePath, bytes);
        Changed?.Invoke();
    }
}

public sealed class HttpAiClient(HttpMessageHandler? customHandler = null) : IDisposable
{
    public const int MaxRequestChars = 32_000;
    public const int MaxResponseBytes = 1024 * 1024;
    private readonly HttpClient _http = customHandler is null ? new HttpClient() : new HttpClient(customHandler);

    public async Task<(bool Ok, string Message)> TestConnectionAsync(AssistantConfig config, ISecretVault vault, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            switch (config.Provider)
            {
                case AiProviderKind.none:
                    return (false, "No AI provider configured.");
                case AiProviderKind.ollama:
                    if (!config.AllowRemoteOllama && !AiEndpointValidator.IsLoopbackUrl(config.OllamaBaseUrl))
                        return (false, "Local Llama endpoint must be loopback unless remote confirmed.");
                    var ollamaUrl = config.OllamaBaseUrl.TrimEnd('/') + "/api/tags";
                    using (var resp = await _http.GetAsync(ollamaUrl, cts.Token).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode) return (false, $"Ollama HTTP {(int)resp.StatusCode}");
                        var payload = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                        if (payload.Length > MaxResponseBytes) payload = payload[..MaxResponseBytes];
                        var installed = ParseOllamaModelNames(payload);
                        var activeModel = AiAssistantCatalog.ResolveModel(config);
                        if (installed.Count == 0)
                            return (true, $"Ollama reachable ✓ (0 models pulled; run: ollama pull {activeModel})");
                        var hasActive = installed.Any(m => m.Equals(activeModel, StringComparison.OrdinalIgnoreCase) ||
                                                           m.StartsWith(activeModel + ":", StringComparison.OrdinalIgnoreCase));
                        return hasActive
                            ? (true, $"Local Llama ready ✓ ({activeModel} installed · {installed.Count} total)")
                            : (true, $"Ollama reachable ✓ ({installed.Count} models; missing {activeModel})");
                    }
                case AiProviderKind.groq:
                    var groqKey = vault.ReadSecret("ai.groq.key");
                    if (string.IsNullOrWhiteSpace(groqKey)) return (false, "Missing Groq API key in OS Vault.");
                    using (var req = new HttpRequestMessage(HttpMethod.Get, "https://api.groq.com/openai/v1/models"))
                    {
                        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", groqKey);
                        using var resp = await _http.SendAsync(req, cts.Token).ConfigureAwait(false);
                        return resp.IsSuccessStatusCode ? (true, "Groq connected ✓") : (false, $"Groq HTTP {(int)resp.StatusCode}");
                    }
                case AiProviderKind.gemini:
                    var gemKey = vault.ReadSecret("ai.gemini.key");
                    if (string.IsNullOrWhiteSpace(gemKey)) return (false, "Missing Gemini API key in OS Vault.");
                    using (var req = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models"))
                    {
                        req.Headers.Add("x-goog-api-key", gemKey);
                        using var resp = await _http.SendAsync(req, cts.Token).ConfigureAwait(false);
                        return resp.IsSuccessStatusCode ? (true, "Gemini connected ✓") : (false, $"Gemini HTTP {(int)resp.StatusCode}");
                    }
                default:
                    return (false, "Unknown provider");
            }
        }
        catch (OperationCanceledException) { return (false, "Connection timed out."); }
        catch (Exception ex) { return (false, $"Offline or unreachable: {ex.Message}"); }
    }

    public async Task StreamChatAsync(
        string requestId,
        AssistantConfig config,
        ISecretVault vault,
        IReadOnlyList<AiChatMessage> history,
        Action<AiStreamEvent> onEvent,
        CancellationToken ct = default)
    {
        if (config.Provider == AiProviderKind.none)
        {
            onEvent(new AiStreamEvent(requestId, true, null, AiErrorCode.auth, "Configure an AI provider in Settings first."));
            return;
        }

        var totalChars = history.Sum(m => m.Text.Length);
        if (totalChars > MaxRequestChars)
        {
            onEvent(new AiStreamEvent(requestId, true, null, AiErrorCode.invalidResponse, $"Prompt exceeds {MaxRequestChars:N0} character limit."));
            return;
        }

        using var totalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        totalCts.CancelAfter(TimeSpan.FromSeconds(120));

        try
        {
            var req = BuildRequest(config, vault, history);
            if (req is null)
            {
                onEvent(new AiStreamEvent(requestId, true, null, AiErrorCode.auth, "Missing API key or invalid endpoint."));
                return;
            }

            using (req)
            using (var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, totalCts.Token).ConfigureAwait(false))
            {
                if (!resp.IsSuccessStatusCode)
                {
                    var code = (int)resp.StatusCode switch
                    {
                        401 or 403 => AiErrorCode.auth,
                        429 => AiErrorCode.quota,
                        404 => AiErrorCode.modelUnavailable,
                        _ => AiErrorCode.invalidResponse
                    };
                    onEvent(new AiStreamEvent(requestId, true, null, code, $"Provider returned HTTP {(int)resp.StatusCode}"));
                    return;
                }

                await using var stream = await resp.Content.ReadAsStreamAsync(totalCts.Token).ConfigureAwait(false);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var totalBytes = 0;

                while (!totalCts.IsCancellationRequested &&
                       await reader.ReadLineAsync(totalCts.Token).ConfigureAwait(false) is { } line)
                {
                    totalBytes += Encoding.UTF8.GetByteCount(line);
                    if (totalBytes > MaxResponseBytes)
                    {
                        onEvent(new AiStreamEvent(requestId, true, null, AiErrorCode.invalidResponse, "Response exceeded 1 MiB ceiling."));
                        return;
                    }

                    var delta = ExtractDelta(config.Provider, line);
                    if (!string.IsNullOrEmpty(delta))
                    {
                        onEvent(new AiStreamEvent(requestId, false, delta, null, null));
                    }
                }

                onEvent(new AiStreamEvent(requestId, true, null, null, null));
            }
        }
        catch (OperationCanceledException)
        {
            var code = ct.IsCancellationRequested ? AiErrorCode.cancelled : AiErrorCode.timeout;
            onEvent(new AiStreamEvent(requestId, true, null, code, code == AiErrorCode.cancelled ? "Cancelled" : "Timed out"));
        }
        catch (HttpRequestException ex)
        {
            onEvent(new AiStreamEvent(requestId, true, null, AiErrorCode.offline, $"Network error: {ex.Message}"));
        }
        catch (Exception ex)
        {
            onEvent(new AiStreamEvent(requestId, true, null, AiErrorCode.invalidResponse, ex.Message));
        }
    }

    private static List<string> ParseOllamaModelNames(string json)
    {
        var names = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("models", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in arr.EnumerateArray())
                {
                    if (item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String &&
                        n.GetString() is { } s && !string.IsNullOrWhiteSpace(s))
                    {
                        names.Add(s);
                    }
                    if (names.Count >= 50) break;
                }
            }
        }
        catch { /* ignore malformed optional tag payload */ }
        return names;
    }

    private static HttpRequestMessage? BuildRequest(AssistantConfig config, ISecretVault vault, IReadOnlyList<AiChatMessage> messages)
    {
        var model = AiAssistantCatalog.ResolveModel(config);

        switch (config.Provider)
        {
            case AiProviderKind.groq:
            {
                var key = vault.ReadSecret("ai.groq.key");
                if (string.IsNullOrWhiteSpace(key)) return null;
                var body = JsonSerializer.Serialize(new
                {
                    model,
                    stream = true,
                    messages = messages.Select(m => new { role = m.Role, content = m.Text })
                });
                var req = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                return req;
            }
            case AiProviderKind.gemini:
            {
                var key = vault.ReadSecret("ai.gemini.key");
                if (string.IsNullOrWhiteSpace(key)) return null;
                var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:streamGenerateContent?alt=sse";
                var body = JsonSerializer.Serialize(new
                {
                    contents = messages.Select(m => new
                    {
                        role = m.Role == "assistant" ? "model" : "user",
                        parts = new[] { new { text = m.Text } }
                    })
                });
                var req = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                };
                req.Headers.Add("x-goog-api-key", key);
                return req;
            }
            case AiProviderKind.ollama:
            {
                if (!config.AllowRemoteOllama && !AiEndpointValidator.IsLoopbackUrl(config.OllamaBaseUrl)) return null;
                var url = config.OllamaBaseUrl.TrimEnd('/') + "/api/chat";
                var body = JsonSerializer.Serialize(new
                {
                    model,
                    stream = true,
                    messages = messages.Select(m => new { role = m.Role, content = m.Text })
                });
                return new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                };
            }
            default:
                return null;
        }
    }

    public static string? ExtractDelta(AiProviderKind provider, string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var jsonPart = line.StartsWith("data:", StringComparison.Ordinal) ? line["data:".Length..].Trim() : line.Trim();
        if (jsonPart == "[DONE]" || !jsonPart.StartsWith('{')) return null;

        try
        {
            using var doc = JsonDocument.Parse(jsonPart);
            var root = doc.RootElement;
            return provider switch
            {
                AiProviderKind.groq => root.TryGetProperty("choices", out var ch) && ch.GetArrayLength() > 0 &&
                                       ch[0].TryGetProperty("delta", out var d) && d.TryGetProperty("content", out var c)
                    ? c.GetString()
                    : null,
                AiProviderKind.gemini => root.TryGetProperty("candidates", out var ca) && ca.GetArrayLength() > 0 &&
                                         ca[0].TryGetProperty("content", out var co) && co.TryGetProperty("parts", out var pa) &&
                                         pa.GetArrayLength() > 0 && pa[0].TryGetProperty("text", out var tx)
                    ? tx.GetString()
                    : null,
                AiProviderKind.ollama => root.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var mc)
                    ? mc.GetString()
                    : null,
                _ => null
            };
        }
        catch { return null; }
    }

    public void Dispose() => _http.Dispose();
}

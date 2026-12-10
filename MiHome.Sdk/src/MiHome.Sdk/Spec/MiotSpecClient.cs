using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiHome.Sdk.Spec;

public interface IMiotSpecClient
{
    Task<MiotSpecTtsAction?> ResolveXiaoAiTtsActionAsync(
        string model,
        CancellationToken cancellationToken = default);

    bool IsLikelySpeakerCandidate(string? model, string? deviceName = null);
}

public class MiotSpecClient : IMiotSpecClient
{
    public const string DefaultMiotSpecBaseUrl = "https://miot-spec.org/miot-spec-v2";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _indexLock = new(1, 1);
    private readonly ConcurrentDictionary<string, MiotSpecTtsAction?> _resolvedCache =
        new(StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, string>? _modelToUrnIndex;
    private DateTime _indexLoadedAtUtc;

    public MiotSpecClient(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public virtual bool IsLikelySpeakerCandidate(string? model, string? deviceName = null)
    {
        if (!string.IsNullOrWhiteSpace(model))
        {
            var m = model.Trim().ToLowerInvariant();
            if (m.Contains("wifispeaker", StringComparison.Ordinal) ||
                m.Contains(".speaker.", StringComparison.Ordinal) ||
                m.Contains("soundbox", StringComparison.Ordinal) ||
                m.StartsWith("xiaomi.tvspeaker", StringComparison.Ordinal))
            {
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(deviceName))
        {
            var n = deviceName.Trim();
            if (n.Contains("小爱", StringComparison.OrdinalIgnoreCase) ||
                n.Contains("音箱", StringComparison.OrdinalIgnoreCase) ||
                n.Contains("XiaoAi", StringComparison.OrdinalIgnoreCase) ||
                n.Contains("Speaker", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public virtual async Task<MiotSpecTtsAction?> ResolveXiaoAiTtsActionAsync(
        string model,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            return null;
        }

        var normalizedModel = model.Trim();
        if (_resolvedCache.TryGetValue(normalizedModel, out var cached))
        {
            return cached;
        }

        var index = await GetOrLoadModelIndexAsync(cancellationToken);
        if (!index.TryGetValue(normalizedModel, out var urnType) || string.IsNullOrWhiteSpace(urnType))
        {
            _resolvedCache[normalizedModel] = null;
            return null;
        }

        var instanceUrl = $"{DefaultMiotSpecBaseUrl}/instance?type={Uri.EscapeDataString(urnType)}";
        using var resp = await _httpClient.GetAsync(instanceUrl, cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }

        var json = await resp.Content.ReadAsStringAsync(cancellationToken);
        var resolved = ExtractPlayTextActionFromSpecJson(normalizedModel, urnType, json);
        _resolvedCache[normalizedModel] = resolved;
        return resolved;
    }

    public static MiotSpecTtsAction? ExtractPlayTextActionFromSpecJson(
        string model,
        string urnType,
        string specJson)
    {
        if (string.IsNullOrWhiteSpace(specJson))
        {
            return null;
        }

        var spec = JsonSerializer.Deserialize<MiotInstanceDocument>(specJson, JsonOptions);
        if (spec?.Services == null || spec.Services.Count == 0)
        {
            return null;
        }

        // Prefer intelligent-speaker service -> play-text action, then fall back to any service containing play-text
        var orderedServices = spec.Services
            .OrderByDescending(s => s.Type?.Contains(":service:intelligent-speaker:", StringComparison.OrdinalIgnoreCase) == true)
            .ThenBy(s => s.Iid);

        foreach (var svc in orderedServices)
        {
            if (svc.Actions == null)
            {
                continue;
            }

            var playText = svc.Actions.FirstOrDefault(a =>
                a.Type?.Contains(":action:play-text:", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(a.Description, "Play Text", StringComparison.OrdinalIgnoreCase));

            if (playText != null)
            {
                return new MiotSpecTtsAction(
                    model,
                    urnType,
                    svc.Iid,
                    playText.Iid,
                    svc.Description,
                    playText.Description);
            }
        }

        return null;
    }

    private async Task<Dictionary<string, string>> GetOrLoadModelIndexAsync(CancellationToken cancellationToken)
    {
        if (_modelToUrnIndex != null && (DateTime.UtcNow - _indexLoadedAtUtc) < TimeSpan.FromHours(12))
        {
            return _modelToUrnIndex;
        }

        await _indexLock.WaitAsync(cancellationToken);
        try
        {
            if (_modelToUrnIndex != null && (DateTime.UtcNow - _indexLoadedAtUtc) < TimeSpan.FromHours(12))
            {
                return _modelToUrnIndex;
            }

            var url = $"{DefaultMiotSpecBaseUrl}/instances?status=released";
            using var resp = await _httpClient.GetAsync(url, cancellationToken);
            resp.EnsureSuccessStatusCode();

            var json = await resp.Content.ReadAsStringAsync(cancellationToken);
            var doc = JsonSerializer.Deserialize<MiotInstancesListDocument>(json, JsonOptions);

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (doc?.Instances != null)
            {
                foreach (var item in doc.Instances.OrderBy(i => i.Version))
                {
                    if (!string.IsNullOrWhiteSpace(item.Model) && !string.IsNullOrWhiteSpace(item.Type))
                    {
                        // Later versions overwrite earlier ones
                        map[item.Model.Trim()] = item.Type.Trim();
                    }
                }
            }

            _modelToUrnIndex = map;
            _indexLoadedAtUtc = DateTime.UtcNow;
            return map;
        }
        finally
        {
            _indexLock.Release();
        }
    }

    private sealed class MiotInstancesListDocument
    {
        [JsonPropertyName("instances")]
        public List<MiotInstanceIndexItem>? Instances { get; set; }
    }

    private sealed class MiotInstanceIndexItem
    {
        [JsonPropertyName("model")]
        public string? Model { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("version")]
        public int Version { get; set; }
    }

    private sealed class MiotInstanceDocument
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("services")]
        public List<MiotServiceNode>? Services { get; set; }
    }

    private sealed class MiotServiceNode
    {
        [JsonPropertyName("iid")]
        public int Iid { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("actions")]
        public List<MiotActionNode>? Actions { get; set; }
    }

    private sealed class MiotActionNode
    {
        [JsonPropertyName("iid")]
        public int Iid { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }
}

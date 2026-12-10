using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiHome.Sdk.Crypto;

namespace MiHome.Sdk.Http;

public interface IMiHomeCloudClient
{
    Task<IReadOnlyList<MiHomeDeviceInfo>> GetDevicesAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default);

    Task<MiHomeActionResult> CallActionAsync(
        MiHomeSession session,
        string did,
        int siid,
        int aiid,
        IReadOnlyList<object>? arguments = null,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateSessionAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default);
}

public class MiHomeCloudClient : IMiHomeCloudClient
{
    public const string DefaultMiotCloudBaseUrl = "https://api.io.mi.com/app";

    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions ResponseJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly HttpClient _httpClient;

    public MiHomeCloudClient(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient(new SocketsHttpHandler
        {
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All
        })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
    }

    public virtual async Task<IReadOnlyList<MiHomeDeviceInfo>> GetDevicesAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            getVirtualModel = false,
            getHuamiDevices = 0,
            get_split_device = false,
            support_smart_home = false
        };

        var decrypted = await PostEncryptedAsync(
            session,
            $"{DefaultMiotCloudBaseUrl}/home/device_list",
            JsonSerializer.Serialize(payload, RequestJsonOptions),
            cancellationToken);

        var envelope = JsonSerializer.Deserialize<DeviceListEnvelope>(decrypted, ResponseJsonOptions)
            ?? throw new MiHomeCloudException("Failed to deserialize Xiaomi device_list response.");

        if (envelope.Code != 0)
        {
            throw new MiHomeCloudException(
                $"Xiaomi device_list returned error (code={envelope.Code}): {envelope.Message ?? "unknown"}",
                miHomeCode: envelope.Code);
        }

        return envelope.Result?.List ?? (IReadOnlyList<MiHomeDeviceInfo>)Array.Empty<MiHomeDeviceInfo>();
    }

    public virtual async Task<MiHomeActionResult> CallActionAsync(
        MiHomeSession session,
        string did,
        int siid,
        int aiid,
        IReadOnlyList<object>? arguments = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(did);

        var payload = new
        {
            @params = new
            {
                did = did.Trim(),
                siid,
                aiid,
                @in = arguments ?? Array.Empty<object>()
            }
        };

        var decrypted = await PostEncryptedAsync(
            session,
            $"{DefaultMiotCloudBaseUrl}/miotspec/action",
            JsonSerializer.Serialize(payload, RequestJsonOptions),
            cancellationToken);

        var envelope = JsonSerializer.Deserialize<CallActionEnvelope>(decrypted, ResponseJsonOptions)
            ?? throw new MiHomeCloudException("Failed to deserialize Xiaomi miotspec/action response.");

        int? innerCode = null;
        if (!string.IsNullOrWhiteSpace(envelope.Result?.Code) &&
            int.TryParse(envelope.Result.Code, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedInner))
        {
            innerCode = parsedInner;
        }

        var result = new MiHomeActionResult(
            envelope.Code,
            envelope.Message,
            innerCode,
            envelope.Result?.ExeTime);

        if (!result.IsSuccess)
        {
            throw new MiHomeCloudException(
                $"Xiaomi miotspec/action failed (code={envelope.Code}, innerCode={envelope.Result?.Code}): {envelope.Message ?? "device rejected command"}",
                miHomeCode: innerCode ?? envelope.Code);
        }

        return result;
    }

    public virtual async Task<bool> ValidateSessionAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _ = await GetDevicesAsync(session, cancellationToken);
            return true;
        }
        catch (MiHomeCloudException ex) when (ex.IsAuthExpired)
        {
            return false;
        }
    }

    protected virtual async Task<string> PostEncryptedAsync(
        MiHomeSession session,
        string endpointUrl,
        string plainJson,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(session.XiaomiUserId);
        ArgumentException.ThrowIfNullOrWhiteSpace(session.ServiceToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(session.Ssecurity);

        var (formFields, signedNonce) = MiHomeCrypto.BuildEncryptedFormPayload(
            "POST",
            endpointUrl,
            plainJson,
            session.Ssecurity);

        using var req = new HttpRequestMessage(HttpMethod.Post, endpointUrl)
        {
            Content = new FormUrlEncodedContent(formFields)
        };

        req.Headers.TryAddWithoutValidation("User-Agent", MiHomePassportClient.DefaultMiHomeUserAgent);
        req.Headers.TryAddWithoutValidation("X-XIAOMI-PROTOCAL-FLAG-CLI", "PROTOCAL-HTTP2");
        req.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");
        req.Headers.TryAddWithoutValidation("Accept", "*/*");
        req.Headers.TryAddWithoutValidation("MIOT-ENCRYPT-ALGORITHM", "ENCRYPT-RC4");
        req.Headers.TryAddWithoutValidation("Connection", "keep-alive");
        req.Headers.TryAddWithoutValidation("Cookie", BuildMiotCookieHeader(session));

        using var resp = await _httpClient.SendAsync(req, cancellationToken);
        var rawBody = await resp.Content.ReadAsStringAsync(cancellationToken);

        if (resp.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new MiHomeCloudException(
                "Xiaomi MIoT Cloud session is unauthorized or expired (HTTP 401).",
                resp.StatusCode,
                miHomeCode: 401,
                isAuthExpired: true);
        }

        if (!resp.IsSuccessStatusCode)
        {
            throw new MiHomeCloudException(
                $"Xiaomi MIoT Cloud request failed with HTTP {(int)resp.StatusCode}.",
                resp.StatusCode);
        }

        var trimmed = rawBody.Trim();
        if (trimmed.StartsWith('{'))
        {
            // Unencrypted error JSON (e.g. auth failure)
            return trimmed;
        }

        try
        {
            return MiHomeCrypto.DecryptRc4(signedNonce, trimmed);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            throw new MiHomeCloudException("Failed to decrypt Xiaomi MIoT RC4 response payload.", innerException: ex);
        }
    }

    public static string BuildMiotCookieHeader(MiHomeSession session)
    {
        var deviceId = string.IsNullOrWhiteSpace(session.DeviceId)
            ? "ABCDEFABCDEFG"
            : session.DeviceId;

        return string.Join("; ",
            $"userId={session.XiaomiUserId}",
            $"serviceToken={session.ServiceToken}",
            $"yetAnotherServiceToken={session.ServiceToken}",
            "is_daylight=0",
            "channel=MI_APP_STORE",
            "dst_offset=0",
            "locale=zh_CN",
            "timezone=GMT+08:00",
            "sdkVersion=3.9",
            $"deviceId={deviceId}");
    }

    private sealed class DeviceListEnvelope
    {
        [JsonPropertyName("code")]
        public long Code { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("result")]
        public DeviceListResultBody? Result { get; set; }
    }

    private sealed class DeviceListResultBody
    {
        [JsonPropertyName("list")]
        public List<MiHomeDeviceInfo>? List { get; set; }
    }

    private sealed class CallActionEnvelope
    {
        [JsonPropertyName("code")]
        public long Code { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("result")]
        public CallActionResultBody? Result { get; set; }
    }

    private sealed class CallActionResultBody
    {
        [JsonPropertyName("did")]
        public string? Did { get; set; }

        [JsonPropertyName("code")]
        [JsonConverter(typeof(FlexibleStringJsonConverter))]
        public string? Code { get; set; }

        [JsonPropertyName("exe_time")]
        public long? ExeTime { get; set; }
    }
}

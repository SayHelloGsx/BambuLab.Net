using System.Net;
using System.Text.Json.Serialization;

namespace MiHome.Sdk;

public sealed record MiHomeSession
{
    public required string XiaomiUserId { get; init; }
    public string? CUserId { get; init; }
    public required string ServiceToken { get; init; }
    public required string Ssecurity { get; init; }
    public string? PassToken { get; init; }
    public string DeviceId { get; init; } = string.Empty;
    public DateTime? ExpiresAtUtc { get; init; }

    public bool IsExpired(DateTime nowUtc)
    {
        if (!ExpiresAtUtc.HasValue)
        {
            return false;
        }

        var exp = ExpiresAtUtc.Value.Kind == DateTimeKind.Local
            ? ExpiresAtUtc.Value.ToUniversalTime()
            : DateTime.SpecifyKind(ExpiresAtUtc.Value, DateTimeKind.Utc);
        var current = nowUtc.Kind == DateTimeKind.Local
            ? nowUtc.ToUniversalTime()
            : DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        return exp <= current.AddMinutes(2);
    }
}

public sealed record MiHomeQrLoginTicket
{
    public required string QrImageUrl { get; init; }
    public required string LoginUrl { get; init; }
    public required string LongPollUrl { get; init; }
    public required string DeviceId { get; init; }
    public int TimeoutSeconds { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
}

public enum MiHomeQrPollStatus
{
    Pending = 0,
    Succeeded = 1,
    Expired = 2,
    Failed = 3
}

public sealed record MiHomeQrPollResult(
    MiHomeQrPollStatus Status,
    MiHomeSession? Session = null,
    string? ErrorMessage = null);

public sealed class MiHomeDeviceInfo
{
    [JsonPropertyName("did")]
    public string Did { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("token")]
    public string? Token { get; set; }

    [JsonPropertyName("localip")]
    public string? LocalIp { get; set; }

    [JsonPropertyName("mac")]
    public string? Mac { get; set; }

    [JsonPropertyName("ssid")]
    public string? Ssid { get; set; }

    [JsonPropertyName("bssid")]
    public string? Bssid { get; set; }

    [JsonPropertyName("parent_id")]
    public string? ParentId { get; set; }

    [JsonPropertyName("isOnline")]
    public bool IsOnline { get; set; }

    [JsonPropertyName("desc")]
    public string? Desc { get; set; }
}

public sealed record MiHomeActionResult(
    long Code,
    string? Message,
    int? InnerCode = null,
    long? ExeTime = null)
{
    public bool IsSuccess => Code == 0 && (!InnerCode.HasValue || InnerCode.Value == 0);
}

public sealed record MiotSpecTtsAction(
    string Model,
    string UrnType,
    int ServiceIid,
    int ActionIid,
    string? ServiceDescription = null,
    string? ActionDescription = null);

public class MiHomeCloudException : Exception
{
    public HttpStatusCode? HttpStatusCode { get; }
    public long? MiHomeCode { get; }
    public bool IsAuthExpired { get; }

    public MiHomeCloudException(
        string message,
        HttpStatusCode? httpStatusCode = null,
        long? miHomeCode = null,
        bool isAuthExpired = false,
        Exception? innerException = null)
        : base(message, innerException)
    {
        HttpStatusCode = httpStatusCode;
        MiHomeCode = miHomeCode;
        IsAuthExpired = isAuthExpired
                        || httpStatusCode == System.Net.HttpStatusCode.Unauthorized
                        || miHomeCode is 401 or -4001001;
    }
}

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

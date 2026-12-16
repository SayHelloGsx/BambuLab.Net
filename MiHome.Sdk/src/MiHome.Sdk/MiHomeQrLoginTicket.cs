using System.Net;
using System.Text.Json.Serialization;

namespace MiHome.Sdk;

public sealed record MiHomeQrLoginTicket
{
    public required string QrImageUrl { get; init; }
    public required string LoginUrl { get; init; }
    public required string LongPollUrl { get; init; }
    public required string DeviceId { get; init; }
    public int TimeoutSeconds { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
}

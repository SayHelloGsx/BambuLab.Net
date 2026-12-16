using System.Net;
using System.Text.Json.Serialization;

namespace MiHome.Sdk;

public sealed record MiHomeQrPollResult(
    MiHomeQrPollStatus Status,
    MiHomeSession? Session = null,
    string? ErrorMessage = null);

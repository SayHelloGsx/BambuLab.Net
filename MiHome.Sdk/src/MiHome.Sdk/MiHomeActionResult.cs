using System.Net;
using System.Text.Json.Serialization;

namespace MiHome.Sdk;

public sealed record MiHomeActionResult(
    long Code,
    string? Message,
    int? InnerCode = null,
    long? ExeTime = null)
{
    public bool IsSuccess => Code == 0 && (!InnerCode.HasValue || InnerCode.Value == 0);
}

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BambuLab.Sdk.Http;

public sealed class CloudUserPreference
{
    [JsonPropertyName("uid")]
    public long Uid { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("handle")]
    public string Handle { get; set; } = string.Empty;

    public string GetMqttUserName() => Uid > 0 ? $"u_{Uid}" : string.Empty;
}

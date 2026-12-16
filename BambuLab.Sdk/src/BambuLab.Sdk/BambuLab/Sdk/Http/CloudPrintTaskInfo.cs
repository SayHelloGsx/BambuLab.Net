using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BambuLab.Sdk.Http;

public sealed class CloudPrintTaskInfo
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("designId")]
    public long DesignId { get; set; }

    [JsonPropertyName("designTitle")]
    public string DesignTitle { get; set; } = string.Empty;

    [JsonPropertyName("deviceId")]
    public string DeviceId { get; set; } = string.Empty;

    [JsonPropertyName("deviceName")]
    public string DeviceName { get; set; } = string.Empty;

    [JsonPropertyName("deviceModel")]
    public string DeviceModel { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("cover")]
    public string CoverUrl { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public int Status { get; set; }

    [JsonPropertyName("weight")]
    public float WeightGrams { get; set; }

    [JsonPropertyName("length")]
    public float LengthCm { get; set; }

    [JsonPropertyName("costTime")]
    public int CostTimeSeconds { get; set; }

    [JsonPropertyName("startTime")]
    public DateTimeOffset? StartTime { get; set; }

    [JsonPropertyName("endTime")]
    public DateTimeOffset? EndTime { get; set; }
}

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BambuLab.Sdk.Http;

public enum BambuCloudLoginStatus
{
    Succeeded = 0,
    VerificationCodeRequired = 1,
    TwoFactorRequired = 2,
    Failed = 3
}

public sealed record BambuCloudLoginResult(
    BambuCloudLoginStatus Status,
    AccessTokenData? TokenData = null,
    string? TfaKey = null,
    string? ErrorMessage = null)
{
    public bool IsSuccess => Status == BambuCloudLoginStatus.Succeeded && TokenData != null && !string.IsNullOrWhiteSpace(TokenData.AccessToken);
}

public sealed class CloudDeviceInfo
{
    [JsonPropertyName("dev_id")]
    public string DevId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("online")]
    public bool Online { get; set; }

    [JsonPropertyName("print_status")]
    public string PrintStatus { get; set; } = string.Empty;

    [JsonPropertyName("dev_model_name")]
    public string DevModelName { get; set; } = string.Empty;

    [JsonPropertyName("dev_product_name")]
    public string DevProductName { get; set; } = string.Empty;

    [JsonPropertyName("dev_access_code")]
    public string DevAccessCode { get; set; } = string.Empty;

    [JsonPropertyName("nozzle_diameter")]
    public float NozzleDiameter { get; set; }
}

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

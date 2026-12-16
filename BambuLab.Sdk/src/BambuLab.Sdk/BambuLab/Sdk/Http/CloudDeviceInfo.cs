using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BambuLab.Sdk.Http;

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

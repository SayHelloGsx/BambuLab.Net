using BambuLab.Sdk.Http;
using BambuLab.Sdk.Logging;

namespace BambuLab.Sdk;

public sealed class BambuPrinterOptions
{
    public required string Serial { get; init; }
    public BambuConnectionMode Mode { get; init; } = BambuConnectionMode.Lan;
    public required string MqttHost { get; init; }
    public int MqttPort { get; init; } = 8883;
    public required string MqttUserName { get; init; }
    public required string MqttAccessSecret { get; init; }
    public string? LanIpAddress { get; init; }
    public string? LanAccessCode { get; init; }
    public int FtpPort { get; init; } = 990;
    public int CameraPort { get; init; } = 6000;
    public int TimeoutSeconds { get; init; } = 60;
    public int WatchdogOfflineTimeoutSeconds { get; init; } = 60;
    public bool AutoReconnect { get; init; } = true;
    public PrinterModel? KnownModel { get; init; }
    public IBambuSdkLogger? Logger { get; init; }

    public static BambuPrinterOptions ForLan(
        string ipAddress,
        string lanAccessCode,
        string serial,
        PrinterModel? model = null,
        IBambuSdkLogger? logger = null) => new()
    {
        Serial = serial,
        Mode = BambuConnectionMode.Lan,
        MqttHost = ipAddress,
        MqttUserName = "bblp",
        MqttAccessSecret = lanAccessCode,
        LanIpAddress = ipAddress,
        LanAccessCode = lanAccessCode,
        KnownModel = model,
        Logger = logger
    };

    public static BambuPrinterOptions ForCloud(
        BambuCloudRegion region,
        string mqttUserName,
        string cloudAccessToken,
        string serial,
        string? lanIpAddress = null,
        string? lanAccessCode = null,
        PrinterModel? model = null,
        IBambuSdkLogger? logger = null)
    {
        var hasLan = !string.IsNullOrWhiteSpace(lanIpAddress) && !string.IsNullOrWhiteSpace(lanAccessCode);
        return new BambuPrinterOptions
        {
            Serial = serial,
            Mode = hasLan ? BambuConnectionMode.Hybrid : BambuConnectionMode.Cloud,
            MqttHost = BambuLabUrls.GetMqttHost(region),
            MqttUserName = mqttUserName,
            MqttAccessSecret = cloudAccessToken,
            LanIpAddress = hasLan ? lanIpAddress : null,
            LanAccessCode = hasLan ? lanAccessCode : null,
            KnownModel = model,
            Logger = logger
        };
    }
}

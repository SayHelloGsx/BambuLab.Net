using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterFilamentTrayDto
{
    public int Id { get; set; }
    public string TrayInfoIdx { get; set; } = string.Empty;
    public string TrayType { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
    public int NozzleTempMin { get; set; }
    public int NozzleTempMax { get; set; }
    public int? RemainPercent { get; set; }
    public bool IsEmpty { get; set; }
}

public class PrinterAmsUnitDto
{
    public int Id { get; set; }
    public string HumidityLevel { get; set; } = string.Empty;
    public int? HumidityRawPercent { get; set; }
    public float Temperature { get; set; }
    public int RemainingDryingMinutes { get; set; }
    public List<PrinterFilamentTrayDto> Trays { get; set; } = new();
}

public class PrinterHmsAlertDto
{
    public string Code { get; set; } = string.Empty;
    public int Module { get; set; }
    public int Severity { get; set; }
}

public class PrinterCameraInfoDto
{
    public string StreamType { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
    public string? RtspsUrl { get; set; }
    public int? Port { get; set; }
}

public class PrinterTelemetryDto
{
    public Guid DeviceId { get; set; }
    public string Serial { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string DetectedModel { get; set; } = string.Empty;
    public PrinterConnectionMode ConnectionMode { get; set; }
    public BambuSessionState SessionState { get; set; }
    public bool IsMqttConnected { get; set; }
    public bool IsPrinterOnline { get; set; }
    public bool CanUseLocalFtps { get; set; }
    public bool CanUseLocalCamera { get; set; }

    public string FirmwareVersion { get; set; } = string.Empty;
    public int? WifiSignalDbm { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? LastReportAtUtc { get; set; }

    public float NozzleTemp { get; set; }
    public float? NozzleTargetTemp { get; set; }
    public float BedTemp { get; set; }
    public float? BedTargetTemp { get; set; }
    public float? ChamberTemp { get; set; }
    public float? ChamberTargetTemp { get; set; }

    public int PartCoolingFanPercent { get; set; }
    public int AuxiliaryFanPercent { get; set; }
    public int ChamberFanPercent { get; set; }
    public int HeatbreakFanPercent { get; set; }

    public string GcodeState { get; set; } = "UNKNOWN";
    public string CurrentStage { get; set; } = "UNKNOWN";
    public int? ProgressPercent { get; set; }
    public int? RemainingMinutes { get; set; }
    public int CurrentLayer { get; set; }
    public int TotalLayers { get; set; }
    public string? FileName { get; set; }
    public string? SubtaskName { get; set; }
    public int SpeedLevel { get; set; } = 2;
    public int? SpeedMagnitudePercent { get; set; }
    public float NozzleDiameter { get; set; }
    public string NozzleType { get; set; } = string.Empty;
    public List<int> SkippedObjectIds { get; set; } = new();

    public string ChamberLight { get; set; } = "Unknown";
    public bool IsDoorOpen { get; set; }
    public bool HasSdCard { get; set; }
    public bool MqttSignatureRequired { get; set; }
    public bool WriteControlRejected { get; set; }
    public string? LastCommandErrorReason { get; set; }

    public int? ActiveTrayId { get; set; }
    public List<PrinterAmsUnitDto> AmsUnits { get; set; } = new();
    public PrinterFilamentTrayDto? ExternalSpool { get; set; }
    public List<PrinterHmsAlertDto> HmsAlerts { get; set; } = new();
    public PrinterCameraInfoDto Camera { get; set; } = new();
}

public class SetChamberLightInput
{
    public bool TurnOn { get; set; }
}

public class SetPrintSpeedInput
{
    [Range(1, 4)]
    public int SpeedLevel { get; set; } = 2;
}

public class SetTemperatureInput
{
    /// <summary>
    /// Target zone: "Bed", "Nozzle", or "Chamber".
    /// </summary>
    [Required]
    public string Target { get; set; } = "Bed";

    [Range(0, 350)]
    public int Temperature { get; set; }
}

public class SetFanSpeedInput
{
    /// <summary>
    /// 1 = PartCooling, 2 = Auxiliary, 3 = Chamber.
    /// </summary>
    [Range(1, 3)]
    public int FanType { get; set; } = 1;

    [Range(0, 100)]
    public int Percent { get; set; }
}

public class MoveAxisInput
{
    /// <summary>
    /// "X", "Y", or "Z".
    /// </summary>
    [Required]
    public string Axis { get; set; } = "Z";

    [Range(-250, 250)]
    public float DeltaMillimeters { get; set; }

    [Range(100, 12000)]
    public int FeedrateMmPerMin { get; set; } = 3000;
}

public class StartPrintJobInput
{
    [Required]
    public string FileName { get; set; } = string.Empty;

    [Range(1, 64)]
    public int PlateNumber { get; set; } = 1;

    public bool UseAms { get; set; } = true;
    public List<int>? AmsMapping { get; set; }
    public bool BedLeveling { get; set; } = true;
    public bool FlowCalibration { get; set; }
    public bool VibrationCalibration { get; set; }
    public bool Timelapse { get; set; }
}

public class SkipObjectsInput
{
    [Required]
    [MinLength(1)]
    public List<int> ObjectIds { get; set; } = new();
}

public class SetFilamentTrayInput
{
    public int AmsId { get; set; } = 255;
    public int TrayId { get; set; } = 254;

    [Required]
    public string FilamentCode { get; set; } = "PLA";

    [Required]
    [StringLength(8, MinimumLength = 6)]
    public string ColorHex { get; set; } = "FFFFFFFF";
}

public class SendGcodeInput
{
    [Required]
    [StringLength(2048)]
    public string Gcode { get; set; } = string.Empty;
}

public class FtpFileItemDto
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public bool IsDirectory { get; set; }
    public DateTime ModifiedTimeUtc { get; set; }
}

public class ThreeMfPlateSummaryDto
{
    public int PlateNumber { get; set; }
    public string Name { get; set; } = string.Empty;
    public int EstimatedTimeSeconds { get; set; }
    public float TotalWeightGrams { get; set; }
    public bool HasGcode { get; set; }
    public string? ThumbnailBase64Png { get; set; }
}

public class CloudTaskItemDto
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CoverUrl { get; set; } = string.Empty;
    public int Status { get; set; }
    public float WeightGrams { get; set; }
    public int CostTimeSeconds { get; set; }
    public DateTimeOffset? StartTime { get; set; }
    public DateTimeOffset? EndTime { get; set; }
}

public interface IPrinterRuntimeAppService : IApplicationService
{
    Task<PrinterTelemetryDto> GetTelemetryAsync(Guid deviceId, bool connectIfIdle = false);
    Task<PrinterTelemetryDto> ConnectAsync(Guid deviceId);
    Task DisconnectAsync(Guid deviceId);
    Task<PrinterTelemetryDto> RefreshTelemetryAsync(Guid deviceId);
    Task<List<CloudTaskItemDto>> GetCloudTasksAsync(Guid deviceId);

    Task SetChamberLightAsync(Guid deviceId, SetChamberLightInput input);
    Task StartPrintAsync(Guid deviceId, StartPrintJobInput input);
    Task PausePrintAsync(Guid deviceId);
    Task ResumePrintAsync(Guid deviceId);
    Task StopPrintAsync(Guid deviceId);
    Task SkipObjectsAsync(Guid deviceId, SkipObjectsInput input);
    Task SetPrintSpeedAsync(Guid deviceId, SetPrintSpeedInput input);
    Task SetTemperatureAsync(Guid deviceId, SetTemperatureInput input);
    Task SetFanSpeedAsync(Guid deviceId, SetFanSpeedInput input);
    Task HomeAxesAsync(Guid deviceId);
    Task MoveAxisAsync(Guid deviceId, MoveAxisInput input);
    Task SetFilamentTrayAsync(Guid deviceId, SetFilamentTrayInput input);
    Task LoadFilamentAsync(Guid deviceId, int targetTray = 254, int targetTemp = 215);
    Task UnloadFilamentAsync(Guid deviceId, int targetTemp = 215);
    Task ResumeFilamentActionAsync(Guid deviceId);
    Task SendGcodeAsync(Guid deviceId, SendGcodeInput input);

    Task<List<FtpFileItemDto>> GetFtpFilesAsync(Guid deviceId, string directory = "/");
    Task<string> UploadFtpFileAsync(Guid deviceId, IRemoteStreamContent file, string? targetPath = null);
    Task<IRemoteStreamContent> DownloadFtpFileAsync(Guid deviceId, string filePath);
    Task DeleteFtpFileAsync(Guid deviceId, string filePath);
    Task<List<ThreeMfPlateSummaryDto>> InspectRemoteThreeMfAsync(Guid deviceId, string filePath);

    Task<PrinterCameraInfoDto> GetCameraInfoAsync(Guid deviceId);
    Task<IRemoteStreamContent> GetCameraSnapshotAsync(Guid deviceId);
}

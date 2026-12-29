using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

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
    public bool SupportsDualExtruder { get; set; }
    public int? ActiveExtruderIndex { get; set; }

    public string FirmwareVersion { get; set; } = string.Empty;
    public int? WifiSignalDbm { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? LastReportAtUtc { get; set; }

    public float NozzleTemp { get; set; }
    public float? NozzleTargetTemp { get; set; }
    public float? LeftNozzleTemp { get; set; }
    public float? LeftNozzleTargetTemp { get; set; }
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
    public float? LeftNozzleDiameter { get; set; }
    public string? LeftNozzleType { get; set; }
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

using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

public sealed record PrintableObjectInfo(int Id, string Name);

public sealed record HmsErrorEntry(int Attribute, int Code, string FormattedCode, int Module, int Severity);

public sealed record DeviceInfoState(
    string Serial,
    PrinterModel Model,
    string FirmwareVersion,
    string HardwareVersion,
    int? WifiSignalDbm,
    bool IsOnline,
    DateTimeOffset UpdatedAtUtc,
    PrinterCapabilities Capabilities,
    DateTimeOffset? LastReportAtUtc = null);

public sealed record TemperatureState(
    float NozzleTemp,
    float? NozzleTargetTemp,
    float? SecondaryNozzleTemp,
    float? SecondaryNozzleTargetTemp,
    float BedTemp,
    float? BedTargetTemp,
    float? ChamberTemp,
    float? ChamberTargetTemp);

public sealed record FanState(
    int PartCoolingPercent,
    int AuxiliaryPercent,
    int ChamberPercent,
    int HeatbreakPercent);

public sealed record PrintJobState(
    GcodeStateEnum GcodeState,
    PrintStatusEnum CurrentStage,
    int? ProgressPercent,
    int? RemainingMinutes,
    int CurrentLayer,
    int TotalLayers,
    int? GcodeFilePreparePercent,
    string? FileName,
    string? SubtaskName,
    string? TaskId,
    int? PlateNumber,
    PrintSpeedEnum SpeedLevel,
    int? SpeedMagnitudePercent,
    float NozzleDiameter,
    NozzleTypeEnum NozzleType,
    IReadOnlyList<PrintableObjectInfo> PrintableObjects,
    IReadOnlyList<int> SkippedObjectIds);

public sealed record AmsState(
    IReadOnlyList<AMS> Units,
    FilamentTray? ExternalSpool,
    int? ActiveTrayId,
    int? TargetTrayId);

public sealed record LightAndCameraState(
    LightStateEnum ChamberLight,
    LightStateEnum WorkLight,
    bool IsRecording,
    bool IsTimelapseEnabled,
    string? RtspUrl);

public sealed record HealthState(
    IReadOnlyList<HmsErrorEntry> HmsErrors,
    int PrintErrorCode,
    long HomeFlag,
    bool IsDoorOpen,
    bool HasSdCard,
    bool IsLanOnlyMode,
    bool WriteControlRejected,
    string? LastCommandErrorReason,
    bool MqttSignatureRequired = false);

public sealed record PrinterStateSnapshot(
    DeviceInfoState Info,
    TemperatureState Temperatures,
    FanState Fans,
    PrintJobState PrintJob,
    AmsState Ams,
    LightAndCameraState LightsAndCamera,
    HealthState Health)
{
    public static PrinterStateSnapshot CreateInitial(string serial, PrinterModel? knownModel = null)
    {
        var model = knownModel is null or PrinterModel.Unknown
            ? PrinterModelDetector.Detect(serial)
            : knownModel.Value;

        var capabilities = PrinterModelDetector.GetCapabilities(model);

        return new PrinterStateSnapshot(
            new DeviceInfoState(
                serial,
                model,
                string.Empty,
                string.Empty,
                null,
                false,
                DateTimeOffset.UtcNow,
                capabilities),
            new TemperatureState(0f, null, null, null, 0f, null, null, null),
            new FanState(0, 0, 0, 0),
            new PrintJobState(
                GcodeStateEnum.UNKNOWN,
                PrintStatusEnum.UNKNOWN,
                null,
                null,
                0,
                0,
                null,
                null,
                null,
                null,
                null,
                PrintSpeedEnum.Standard,
                null,
                0.4f,
                NozzleTypeEnum.Unknown,
                Array.Empty<PrintableObjectInfo>(),
                Array.Empty<int>()),
            new AmsState(Array.Empty<AMS>(), null, null, null),
            new LightAndCameraState(LightStateEnum.Unknown, LightStateEnum.Unknown, false, false, null),
            new HealthState(Array.Empty<HmsErrorEntry>(), 0, 0, false, false, false, false, null));
    }
}

using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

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
    IReadOnlyList<int> SkippedObjectIds,
    float? SecondaryNozzleDiameter = null,
    NozzleTypeEnum? SecondaryNozzleType = null)
{
    public float RightNozzleDiameter => NozzleDiameter;
    public NozzleTypeEnum RightNozzleType => NozzleType;
    public float? LeftNozzleDiameter => SecondaryNozzleDiameter;
    public NozzleTypeEnum? LeftNozzleType => SecondaryNozzleType;
}

using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

/// <summary>
/// Thermal snapshot of the printer.
/// On dual-extruder models (H2D, H2D Pro, H2C, X2D), Bambu firmware reports extruder <c>id = 0</c>
/// (Right hotend / T0) in <see cref="NozzleTemp"/> / <see cref="NozzleTargetTemp"/> and extruder <c>id = 1</c>
/// (Left hotend / T1) in <see cref="SecondaryNozzleTemp"/> / <see cref="SecondaryNozzleTargetTemp"/>.
/// </summary>
public sealed record TemperatureState(
    float NozzleTemp,
    float? NozzleTargetTemp,
    float? SecondaryNozzleTemp,
    float? SecondaryNozzleTargetTemp,
    float BedTemp,
    float? BedTargetTemp,
    float? ChamberTemp,
    float? ChamberTargetTemp,
    int? ActiveExtruderIndex = null)
{
    public float RightNozzleTemp => NozzleTemp;
    public float? RightNozzleTargetTemp => NozzleTargetTemp;
    public float? LeftNozzleTemp => SecondaryNozzleTemp;
    public float? LeftNozzleTargetTemp => SecondaryNozzleTargetTemp;
}

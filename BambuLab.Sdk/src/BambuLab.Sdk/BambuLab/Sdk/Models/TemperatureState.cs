using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

public sealed record TemperatureState(
    float NozzleTemp,
    float? NozzleTargetTemp,
    float? SecondaryNozzleTemp,
    float? SecondaryNozzleTargetTemp,
    float BedTemp,
    float? BedTargetTemp,
    float? ChamberTemp,
    float? ChamberTargetTemp);

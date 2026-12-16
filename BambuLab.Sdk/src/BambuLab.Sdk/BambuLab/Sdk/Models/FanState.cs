using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

public sealed record FanState(
    int PartCoolingPercent,
    int AuxiliaryPercent,
    int ChamberPercent,
    int HeatbreakPercent);

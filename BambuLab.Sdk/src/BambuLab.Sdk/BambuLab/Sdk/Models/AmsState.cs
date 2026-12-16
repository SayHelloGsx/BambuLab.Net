using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

public sealed record AmsState(
    IReadOnlyList<AMS> Units,
    FilamentTray? ExternalSpool,
    int? ActiveTrayId,
    int? TargetTrayId);

using System;
using System.Collections.Generic;

namespace BambuLab.Sdk;

public sealed record FilamentCatalogEntry(
    FilamentEnum Filament,
    string TrayInfoIdx,
    string Name,
    string TrayType,
    int NozzleTempMin,
    int NozzleTempMax);

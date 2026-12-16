using System;

namespace BambuLab.Sdk;

public sealed record PrinterCapabilities(
    PrinterModel Model,
    CameraStreamType CameraType,
    bool SupportsChamberTempSensor,
    bool SupportsActiveChamberHeater,
    bool SupportsAuxFan,
    bool SupportsChamberFan,
    bool SupportsDualExtruder,
    bool RequiresPushAllThrottle,
    bool SupportsSecondaryChamberLight = false);

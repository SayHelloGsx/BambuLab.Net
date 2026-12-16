using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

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

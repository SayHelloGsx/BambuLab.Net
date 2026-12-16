using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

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

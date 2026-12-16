using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

public sealed class SetupRuntimeStatusModel
{
    public bool IsInitialized { get; set; }

    public DateTime? InitializedAtUtc { get; set; }

    public DateTime? LastUpdatedAtUtc { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;

    public bool IsDegradedSafeMode { get; set; }

    public string? SafeModeReason { get; set; }

    public string? ApplicationName { get; set; }

    public int HostProcessId { get; set; }

    public bool PendingHostReload { get; set; }
}

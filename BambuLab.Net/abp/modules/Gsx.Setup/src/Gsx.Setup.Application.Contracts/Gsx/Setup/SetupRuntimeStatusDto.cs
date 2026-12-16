using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.Setup;

public class SetupRuntimeStatusDto : IHasConcurrencyStamp
{
    public bool IsInitialized { get; set; }

    public DateTime? InitializedAtUtc { get; set; }

    public DateTime? LastUpdatedAtUtc { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;

    public bool IsDegradedSafeMode { get; set; }

    public string? SafeModeReason { get; set; }

    public string? ApplicationName { get; set; }

    public bool PendingHostReload { get; set; }
}

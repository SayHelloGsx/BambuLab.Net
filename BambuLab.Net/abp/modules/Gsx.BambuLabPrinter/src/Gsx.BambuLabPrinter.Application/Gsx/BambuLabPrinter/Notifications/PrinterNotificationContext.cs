using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Microsoft.Extensions.Localization;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Notifications;

public sealed class PrinterNotificationContext
{
    public Guid? TenantId { get; init; }
    public Guid DeviceId { get; init; }
    public Guid OwnerId { get; init; }
    public string DeviceName { get; init; } = string.Empty;
    public string Serial { get; init; } = string.Empty;
    public PrinterNotificationTriggerState TriggerState { get; init; }
    public string TriggerStateDisplayName { get; init; } = string.Empty;
    public string PreviousState { get; init; } = string.Empty;
    public string CurrentState { get; init; } = string.Empty;
    public string CurrentStage { get; init; } = string.Empty;
    public string? FileName { get; init; }
    public int? ProgressPercent { get; init; }
    public IReadOnlyList<string> FaultCodes { get; init; } = Array.Empty<string>();
    public DateTime OccurredAtUtc { get; init; }
    public bool IsTest { get; init; }
    public string? CultureName { get; init; }
    public string? CustomTemplate { get; init; }
    public string? RenderedContent { get; init; }
    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();
}

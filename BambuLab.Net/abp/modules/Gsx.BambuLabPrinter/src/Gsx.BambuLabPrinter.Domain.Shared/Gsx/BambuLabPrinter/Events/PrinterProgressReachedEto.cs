using System;
using Volo.Abp.EventBus;
using Volo.Abp.MultiTenancy;

namespace Gsx.BambuLabPrinter.Events;

[Serializable]
[EventName("Gsx.BambuLabPrinter.PrinterProgressReached")]
public class PrinterProgressReachedEto : IMultiTenant
{
    public Guid DeviceId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid OwnerId { get; set; }
    public string Serial { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string CurrentGcodeState { get; set; } = string.Empty;
    public string CurrentStage { get; set; } = string.Empty;
    public int PreviousProgressPercent { get; set; }
    public int ProgressPercent { get; set; }
    public string? FileName { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

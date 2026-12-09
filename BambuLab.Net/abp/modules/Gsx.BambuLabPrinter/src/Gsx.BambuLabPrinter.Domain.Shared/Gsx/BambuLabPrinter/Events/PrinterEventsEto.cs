using System;
using System.Collections.Generic;
using Volo.Abp.EventBus;
using Volo.Abp.MultiTenancy;

namespace Gsx.BambuLabPrinter.Events;

[Serializable]
[EventName("Gsx.BambuLabPrinter.PrinterStatusChanged")]
public class PrinterStatusChangedEto : IMultiTenant
{
    public Guid DeviceId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid OwnerId { get; set; }
    public string Serial { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string PreviousGcodeState { get; set; } = string.Empty;
    public string CurrentGcodeState { get; set; } = string.Empty;
    public string CurrentStage { get; set; } = string.Empty;
    public int? ProgressPercent { get; set; }
    public string? FileName { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

[Serializable]
[EventName("Gsx.BambuLabPrinter.PrinterOnlineStateChanged")]
public class PrinterOnlineStateChangedEto : IMultiTenant
{
    public Guid DeviceId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid OwnerId { get; set; }
    public string Serial { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

[Serializable]
[EventName("Gsx.BambuLabPrinter.PrintJobFinished")]
public class PrintJobFinishedEto : IMultiTenant
{
    public Guid DeviceId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid OwnerId { get; set; }
    public string Serial { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public bool IsSucceeded { get; set; }
    public string FinalGcodeState { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

[Serializable]
[EventName("Gsx.BambuLabPrinter.PrinterHmsFault")]
public class PrinterHmsFaultEto : IMultiTenant
{
    public Guid DeviceId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid OwnerId { get; set; }
    public string Serial { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public List<string> FaultCodes { get; set; } = new();
    public DateTime OccurredAtUtc { get; set; }
}

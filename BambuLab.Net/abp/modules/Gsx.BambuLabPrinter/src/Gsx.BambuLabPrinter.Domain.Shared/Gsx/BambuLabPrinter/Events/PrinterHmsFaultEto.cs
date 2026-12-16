using System;
using System.Collections.Generic;
using Volo.Abp.EventBus;
using Volo.Abp.MultiTenancy;

namespace Gsx.BambuLabPrinter.Events;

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

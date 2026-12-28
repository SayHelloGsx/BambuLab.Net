using System;
using System.Threading.Tasks;
using BambuLab.Sdk;
using Gsx.BambuLabPrinter.Events;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterLedAutoOffEventHandler :
    IDistributedEventHandler<PrintJobFinishedEto>,
    IDistributedEventHandler<PrinterStatusChangedEto>,
    ITransientDependency
{
    private readonly IPrinterLedAutoOffScheduler _scheduler;

    public PrinterLedAutoOffEventHandler(IPrinterLedAutoOffScheduler scheduler)
    {
        _scheduler = scheduler;
    }

    public virtual async Task HandleEventAsync(PrintJobFinishedEto eventData)
    {
        await _scheduler.ScheduleOnJobFinishedAsync(
            eventData.TenantId,
            eventData.DeviceId,
            eventData.Serial);
    }

    public virtual Task HandleEventAsync(PrinterStatusChangedEto eventData)
    {
        if (!string.IsNullOrWhiteSpace(eventData.CurrentGcodeState) &&
            Enum.TryParse<GcodeStateEnum>(eventData.CurrentGcodeState, ignoreCase: true, out var parsed) &&
            parsed is GcodeStateEnum.PREPARE or GcodeStateEnum.RUNNING or GcodeStateEnum.PAUSE)
        {
            _scheduler.CancelDevicePending(eventData.TenantId, eventData.DeviceId);
        }

        return Task.CompletedTask;
    }
}

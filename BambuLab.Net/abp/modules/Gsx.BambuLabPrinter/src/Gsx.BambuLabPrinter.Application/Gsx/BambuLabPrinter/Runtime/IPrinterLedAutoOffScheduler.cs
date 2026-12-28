using System;
using System.Threading;
using System.Threading.Tasks;

namespace Gsx.BambuLabPrinter.Runtime;

public interface IPrinterLedAutoOffScheduler
{
    Task ScheduleOnJobFinishedAsync(
        Guid? tenantId,
        Guid deviceId,
        string serial,
        CancellationToken cancellationToken = default);

    void CancelDevicePending(Guid? tenantId, Guid deviceId);

    Task CancelTenantPendingAsync(Guid? tenantId);

    Task CancelAllAsync();

    bool HasPendingTurnOff(Guid? tenantId, Guid deviceId);

    Task WaitForPendingTasksAsync(CancellationToken cancellationToken = default);
}

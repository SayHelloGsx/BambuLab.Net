using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Repositories;

namespace Gsx.BambuLabPrinter.Devices;

public interface IDeviceRepository : IRepository<Device, Guid>
{
    Task<bool> ExistsAsync(string serial, Guid? excludeId = null, CancellationToken cancellationToken = default);

    Task<List<Device>> GetAutoConnectDevicesAsync(CancellationToken cancellationToken = default);

    Task<List<DeviceNotificationRule>> GetEnabledNotificationRulesAsync(
        Guid deviceId,
        PrinterNotificationTriggerState triggerState,
        CancellationToken cancellationToken = default);

    Task<List<Device>> GetListAsync(
        Guid? ownerId = null,
        Guid? accountId = null,
        PrinterConnectionMode? connectionMode = null,
        string? filter = null,
        string? sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default);

    Task<long> GetCountAsync(
        Guid? ownerId = null,
        Guid? accountId = null,
        PrinterConnectionMode? connectionMode = null,
        string? filter = null,
        CancellationToken cancellationToken = default);
}

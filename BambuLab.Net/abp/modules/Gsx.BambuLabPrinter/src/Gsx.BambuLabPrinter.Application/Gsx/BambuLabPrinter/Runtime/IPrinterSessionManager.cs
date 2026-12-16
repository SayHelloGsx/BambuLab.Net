using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Http;
using BambuLab.Sdk.Models;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Events;
using Gsx.BambuLabPrinter.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Gsx.BambuLabPrinter.Runtime;

public interface IPrinterSessionManager
{
    Task<IPrinter> GetOrConnectAsync(Device device, CancellationToken cancellationToken = default);
    IPrinter? TryGetActiveClient(Guid? tenantId, Guid deviceId);
    BambuSessionState GetSessionState(Guid? tenantId, Guid deviceId);
    Task<PrinterTelemetryDto> GetLatestTelemetryAsync(Device device, bool connectIfIdle = false, CancellationToken cancellationToken = default);
    Task DisconnectDeviceAsync(Guid? tenantId, Guid deviceId, CancellationToken cancellationToken = default);
    Task DisconnectAccountDevicesAsync(Guid? tenantId, Guid accountId, CancellationToken cancellationToken = default);
    Task ReconcileSessionsAsync(CancellationToken cancellationToken = default);
    Task DisconnectAllAsync(CancellationToken cancellationToken = default);
}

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

public class PrinterSessionReconcileWorker : AsyncPeriodicBackgroundWorkerBase
{
    public PrinterSessionReconcileWorker(
        AbpAsyncTimer timer,
        IServiceScopeFactory serviceScopeFactory,
        IOptions<BambuLabPrinterOptions> options)
        : base(timer, serviceScopeFactory)
    {
        Timer.Period = Math.Max(5_000, options.Value.ReconcilePeriodMilliseconds);
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var sessionManager = workerContext.ServiceProvider.GetRequiredService<IPrinterSessionManager>();
        await sessionManager.ReconcileSessionsAsync(workerContext.CancellationToken);
    }
}

using System;
using System.Reflection;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Application;
using Volo.Abp.Application.Services;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Mapperly;
using Volo.Abp.Modularity;

namespace Gsx.BambuLabPrinter;

public class BambuLabPrinterOptions
{
    public bool EnableBackgroundWorker { get; set; } = true;
    public int ReconcilePeriodMilliseconds { get; set; } = 30_000;
    public int IdleSessionTimeoutMinutes { get; set; } = 5;
    public bool EnableHttpLogging { get; set; } = true;
    public int MaxHttpLogBodyLength { get; set; } = 16_384;
}

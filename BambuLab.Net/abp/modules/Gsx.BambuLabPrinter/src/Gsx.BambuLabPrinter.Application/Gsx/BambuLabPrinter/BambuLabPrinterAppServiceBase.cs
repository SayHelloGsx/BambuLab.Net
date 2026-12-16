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

public abstract class BambuLabPrinterAppServiceBase : ApplicationService
{
    protected Volo.Abp.Threading.ICancellationTokenProvider CancellationTokenProvider =>
        LazyServiceProvider.LazyGetRequiredService<Volo.Abp.Threading.ICancellationTokenProvider>();

    protected BambuLabPrinterAppServiceBase()
    {
        LocalizationResource = typeof(BambuLabPrinterResource);
        ObjectMapperContext = typeof(BambuLabPrinterApplicationModule);
    }
}

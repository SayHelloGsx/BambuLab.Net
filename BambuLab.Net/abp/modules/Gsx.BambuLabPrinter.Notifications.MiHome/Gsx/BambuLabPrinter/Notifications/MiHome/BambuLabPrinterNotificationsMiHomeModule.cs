using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.MiHome;
using Gsx.MiHome.Integration;
using Gsx.MiHome.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;

namespace Gsx.BambuLabPrinter.Notifications.MiHome;

[DependsOn(
    typeof(BambuLabPrinterApplicationModule),
    typeof(MiHomeApplicationContractsModule)
)]
public class BambuLabPrinterNotificationsMiHomeModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.TryAddEnumerable(
            ServiceDescriptor.Transient<IBambuNotificationProvider, XiaoAiNotificationProvider>());
    }
}

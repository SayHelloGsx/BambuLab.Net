using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Runtime;
using Gsx.BambuLabPrinter.Settings;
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
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;

namespace Gsx.BambuLabPrinter;

[DependsOn(
    typeof(BambuLabPrinterDomainModule),
    typeof(BambuLabPrinterApplicationContractsModule),
    typeof(AbpDddApplicationModule),
    typeof(AbpSettingManagementDomainModule),
    typeof(AbpMapperlyModule),
    typeof(AbpCachingModule),
    typeof(AbpDistributedLockingAbstractionsModule),
    typeof(AbpBackgroundWorkersModule)
)]
public class BambuLabPrinterApplicationModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddConventionalRegistrar(new BambuNotificationProviderConventionalRegistrar());
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddMapperlyObjectMapper<BambuLabPrinterApplicationModule>();
        context.Services.TryAddSingleton(TimeProvider.System);
        context.Services.TryAddEnumerable(
            ServiceDescriptor.Transient<IBambuNotificationProvider, ConsoleNotificationProvider>());
        context.Services
            .AddHttpClient("BambuLabCloud")
            .AddHttpMessageHandler<BambuCloudHttpLoggingHandler>();

        Configure<Volo.Abp.Security.Encryption.AbpStringEncryptionOptions>(options =>
        {
            if (string.IsNullOrEmpty(options.DefaultPassPhrase))
            {
                options.DefaultPassPhrase = "GsxBambuLabPrinterDefaultKey2026!";
            }
        });
    }

    public override void PostConfigureServices(ServiceConfigurationContext context)
    {
        if (context.Services.All(d => d.ServiceType != typeof(ISettingRepository)))
        {
            Configure<SettingManagementOptions>(options =>
            {
                options.SaveStaticSettingsToDatabase = false;
                options.IsDynamicSettingStoreEnabled = false;
            });

            context.Services.Replace(
                ServiceDescriptor.Singleton<ISettingManagementStore, InMemorySettingManagementStore>());
            context.Services.Replace(
                ServiceDescriptor.Singleton<IDynamicSettingDefinitionStore, NullDynamicSettingDefinitionStore>());
        }
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        var options = context.ServiceProvider.GetRequiredService<IOptions<BambuLabPrinterOptions>>().Value;
        if (options.EnableBackgroundWorker)
        {
            await context.AddBackgroundWorkerAsync<PrinterSessionReconcileWorker>();
        }
    }

    public override async Task OnApplicationShutdownAsync(ApplicationShutdownContext context)
    {
        var ledScheduler = context.ServiceProvider.GetService<IPrinterLedAutoOffScheduler>();
        if (ledScheduler != null)
        {
            await ledScheduler.CancelAllAsync();
        }

        var sessionManager = context.ServiceProvider.GetService<IPrinterSessionManager>();
        if (sessionManager != null)
        {
            await sessionManager.DisconnectAllAsync();
        }
    }
}

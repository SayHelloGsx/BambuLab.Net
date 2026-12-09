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

[DependsOn(
    typeof(BambuLabPrinterDomainModule),
    typeof(BambuLabPrinterApplicationContractsModule),
    typeof(AbpDddApplicationModule),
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
        var sessionManager = context.ServiceProvider.GetService<IPrinterSessionManager>();
        if (sessionManager != null)
        {
            await sessionManager.DisconnectAllAsync();
        }
    }
}

/// <summary>
/// Automatically exposes any concrete class implementing <see cref="IBambuNotificationProvider"/>
/// as <see cref="IBambuNotificationProvider"/> in DI, regardless of class naming suffix.
/// </summary>
public class BambuNotificationProviderConventionalRegistrar : ConventionalRegistrarBase
{
    public override void AddType(IServiceCollection services, Type type)
    {
        if (IsConventionalRegistrationDisabled(type) ||
            type.IsAbstract ||
            type.IsGenericTypeDefinition ||
            !typeof(IBambuNotificationProvider).IsAssignableFrom(type))
        {
            return;
        }

        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IBambuNotificationProvider), type));
    }
}

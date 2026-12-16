using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Settings;

namespace Gsx.Setup.Hosting;

[DependsOn(
    typeof(SetupDomainModule)
)]
public class SetupHostingModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.TryAddSingleton<SetupIpcEndpointOptions>();
        context.Services.TryAddSingleton<SetupIpcRequestDispatcher>();
        context.Services.AddHostedService<SetupIpcHostedService>();
    }

    public override void PostConfigureServices(ServiceConfigurationContext context)
    {
        var existingDescriptor = context.Services.LastOrDefault(d => d.ServiceType == typeof(ISettingStore));
        if (existingDescriptor == null)
        {
            return;
        }

        context.Services.Replace(ServiceDescriptor.Describe(
            typeof(ISettingStore),
            sp =>
            {
                var inner = InstantiateDescriptor<ISettingStore>(sp, existingDescriptor);
                return new SetupSafeSettingStoreDecorator(
                    inner,
                    sp.GetRequiredService<ISetupStateStore>(),
                    sp.GetRequiredService<ISetupRuntimeDiagnostics>());
            },
            existingDescriptor.Lifetime));
    }

    private static T InstantiateDescriptor<T>(IServiceProvider sp, ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationInstance is T instance)
        {
            return instance;
        }

        if (descriptor.ImplementationFactory != null)
        {
            return (T)descriptor.ImplementationFactory(sp);
        }

        return (T)ActivatorUtilities.GetServiceOrCreateInstance(sp, descriptor.ImplementationType!);
    }
}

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

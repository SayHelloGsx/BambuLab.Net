using System;
using Gsx.Setup.Contributors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain;
using Volo.Abp.Modularity;
using Volo.Abp.Security;

namespace Gsx.Setup;

[DependsOn(
    typeof(SetupDomainSharedModule),
    typeof(AbpDddDomainModule),
    typeof(AbpSecurityModule),
    typeof(AbpDistributedLockingAbstractionsModule)
)]
public class SetupDomainModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddConventionalRegistrar(new SetupStepContributorConventionalRegistrar());
    }
}

public class SetupStepContributorConventionalRegistrar : ConventionalRegistrarBase
{
    public override void AddType(IServiceCollection services, Type type)
    {
        if (IsConventionalRegistrationDisabled(type) ||
            type.IsAbstract ||
            type.IsGenericTypeDefinition ||
            !typeof(ISetupStepContributor).IsAssignableFrom(type))
        {
            return;
        }

        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(ISetupStepContributor), type));
    }
}

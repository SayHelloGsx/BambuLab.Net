using Volo.Abp.Application;
using Volo.Abp.Authorization;
using Volo.Abp.Modularity;

namespace Gsx.Setup;

[DependsOn(
    typeof(SetupDomainSharedModule),
    typeof(AbpDddApplicationContractsModule),
    typeof(AbpAuthorizationModule)
)]
public class SetupApplicationContractsModule : AbpModule
{
}

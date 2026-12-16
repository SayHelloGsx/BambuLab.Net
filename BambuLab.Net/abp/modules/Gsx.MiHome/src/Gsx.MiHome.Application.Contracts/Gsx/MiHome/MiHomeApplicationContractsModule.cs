using Gsx.MiHome.Localization;
using Volo.Abp.Application;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.Reflection;

namespace Gsx.MiHome
{
    [DependsOn(
        typeof(MiHomeDomainSharedModule),
        typeof(AbpDddApplicationContractsModule),
        typeof(AbpAuthorizationModule)
    )]
    public class MiHomeApplicationContractsModule : AbpModule
    {
    }
}

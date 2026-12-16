using Volo.Abp.Domain;
using Volo.Abp.Modularity;

namespace Gsx.MiHome;

[DependsOn(
    typeof(AbpDddDomainModule),
    typeof(MiHomeDomainSharedModule)
)]
public class MiHomeDomainModule : AbpModule
{
}

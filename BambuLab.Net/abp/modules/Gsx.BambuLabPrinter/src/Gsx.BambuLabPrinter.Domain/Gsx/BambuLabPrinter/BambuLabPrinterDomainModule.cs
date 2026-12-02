using Volo.Abp.Domain;
using Volo.Abp.Modularity;
using Volo.Abp.Users;

namespace Gsx.BambuLabPrinter;

[DependsOn(
    typeof(AbpDddDomainModule),
    typeof(AbpUsersDomainModule),
    typeof(BambuLabPrinterDomainSharedModule)
)]
public class BambuLabPrinterDomainModule : AbpModule
{
}

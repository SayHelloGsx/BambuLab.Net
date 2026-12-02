using Volo.Abp.Autofac;
using Volo.Abp.Http.Client.IdentityModel;
using Volo.Abp.Modularity;

namespace Gsx.BambuLabPrinter;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(BambuLabPrinterHttpApiClientModule),
    typeof(AbpHttpClientIdentityModelModule)
)]
public class BambuLabPrinterConsoleApiClientModule : AbpModule
{
}

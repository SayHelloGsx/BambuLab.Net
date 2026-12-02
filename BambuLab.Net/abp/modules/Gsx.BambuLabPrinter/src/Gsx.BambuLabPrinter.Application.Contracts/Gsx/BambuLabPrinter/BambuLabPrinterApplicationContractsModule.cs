using Volo.Abp.Application;
using Volo.Abp.Authorization;
using Volo.Abp.Modularity;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.BambuLabPrinter;

public static class BambuLabPrinterRemoteServiceConsts
{
    public const string RemoteServiceName = "BambuLabPrinter";
    public const string ModuleName = "bambuLabPrinter";
}

[DependsOn(
    typeof(BambuLabPrinterDomainSharedModule),
    typeof(AbpDddApplicationContractsModule),
    typeof(AbpAuthorizationModule)
)]
public class BambuLabPrinterApplicationContractsModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpVirtualFileSystemOptions>(options =>
        {
            options.FileSets.AddEmbedded<BambuLabPrinterApplicationContractsModule>();
        });
    }
}

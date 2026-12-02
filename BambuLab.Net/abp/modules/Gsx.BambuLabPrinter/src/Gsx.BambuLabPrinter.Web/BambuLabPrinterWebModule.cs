using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Permissions;
using Gsx.BambuLabPrinter.Web.Menus;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared;
using Volo.Abp.Modularity;
using Volo.Abp.UI.Navigation;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.BambuLabPrinter.Web;

[DependsOn(
    typeof(BambuLabPrinterApplicationContractsModule),
    typeof(BambuLabPrinterHttpApiModule),
    typeof(AbpAspNetCoreMvcUiThemeSharedModule)
)]
public class BambuLabPrinterWebModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.PreConfigure<AbpMvcDataAnnotationsLocalizationOptions>(options =>
        {
            options.AddAssemblyResource(typeof(BambuLabPrinterResource), typeof(BambuLabPrinterWebModule).Assembly);
        });

        PreConfigure<IMvcBuilder>(mvcBuilder =>
        {
            mvcBuilder.AddApplicationPartIfNotExists(typeof(BambuLabPrinterWebModule).Assembly);
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpNavigationOptions>(options =>
        {
            options.MenuContributors.Add(new BambuLabPrinterMenuContributor());
        });

        Configure<AbpVirtualFileSystemOptions>(options =>
        {
            options.FileSets.AddEmbedded<BambuLabPrinterWebModule>();
        });

        Configure<RazorPagesOptions>(options =>
        {
            options.Conventions.AuthorizePage("/BambuLabPrinter/Accounts/Index", BambuLabPrinterPermissions.Accounts.Default);
            options.Conventions.AuthorizePage("/BambuLabPrinter/Devices/Index", BambuLabPrinterPermissions.Devices.Default);
            options.Conventions.AuthorizePage("/BambuLabPrinter/Devices/Console", BambuLabPrinterPermissions.Devices.Default);
        });
    }
}

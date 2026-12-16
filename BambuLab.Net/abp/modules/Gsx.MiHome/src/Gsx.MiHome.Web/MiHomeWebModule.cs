using System.Threading.Tasks;
using Gsx.MiHome.Localization;
using Gsx.MiHome.Permissions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.RazorPages;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Modularity;
using Volo.Abp.UI.Navigation;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.MiHome.Web;

[DependsOn(
    typeof(MiHomeApplicationContractsModule),
    typeof(MiHomeHttpApiModule),
    typeof(AbpAspNetCoreMvcUiThemeSharedModule)
)]
public class MiHomeWebModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.PreConfigure<AbpMvcDataAnnotationsLocalizationOptions>(options =>
        {
            options.AddAssemblyResource(typeof(MiHomeResource), typeof(MiHomeWebModule).Assembly);
        });

        PreConfigure<IMvcBuilder>(mvcBuilder =>
        {
            mvcBuilder.AddApplicationPartIfNotExists(typeof(MiHomeWebModule).Assembly);
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpNavigationOptions>(options =>
        {
            options.MenuContributors.Add(new MiHomeMenuContributor());
        });

        Configure<AbpVirtualFileSystemOptions>(options =>
        {
            options.FileSets.AddEmbedded<MiHomeWebModule>();
        });

        Configure<RazorPagesOptions>(options =>
        {
            options.Conventions.AuthorizePage("/MiHome/Accounts/Index", MiHomePermissions.Accounts.Default);
            options.Conventions.AuthorizePage("/MiHome/Speakers/Index", MiHomePermissions.Speakers.Default);
        });
    }
}

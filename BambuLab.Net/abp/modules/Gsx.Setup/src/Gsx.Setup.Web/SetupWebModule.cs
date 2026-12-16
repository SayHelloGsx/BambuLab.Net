using Gsx.Setup.Localization;
using Gsx.Setup.Web.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared;
using Volo.Abp.Modularity;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.Setup.Web;

[DependsOn(
    typeof(SetupApplicationContractsModule),
    typeof(SetupHttpApiModule),
    typeof(AbpAspNetCoreMvcUiThemeSharedModule)
)]
public class SetupWebModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.PreConfigure<AbpMvcDataAnnotationsLocalizationOptions>(options =>
        {
            options.AddAssemblyResource(typeof(SetupResource), typeof(SetupWebModule).Assembly);
        });

        PreConfigure<IMvcBuilder>(mvcBuilder =>
        {
            mvcBuilder.AddApplicationPartIfNotExists(typeof(SetupWebModule).Assembly);
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpVirtualFileSystemOptions>(options =>
        {
            options.FileSets.AddEmbedded<SetupWebModule>();
        });
    }
}

public static class SetupApplicationBuilderExtensions
{
    public static IApplicationBuilder UseSetupEnforcement(this IApplicationBuilder app)
    {
        return app.UseMiddleware<SetupEnforcementMiddleware>();
    }
}

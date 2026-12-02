using Gsx.BambuLabPrinter.Localization;
using Localization.Resources.AbpUi;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;

namespace Gsx.BambuLabPrinter;

public abstract class BambuLabPrinterController : AbpControllerBase
{
    protected BambuLabPrinterController()
    {
        LocalizationResource = typeof(BambuLabPrinterResource);
    }
}

[DependsOn(
    typeof(BambuLabPrinterApplicationContractsModule),
    typeof(AbpAspNetCoreMvcModule)
)]
public class BambuLabPrinterHttpApiModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<IMvcBuilder>(mvcBuilder =>
        {
            mvcBuilder.AddApplicationPartIfNotExists(typeof(BambuLabPrinterHttpApiModule).Assembly);
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpLocalizationOptions>(options =>
        {
            options.Resources
                .Get<BambuLabPrinterResource>()
                .AddBaseTypes(typeof(AbpUiResource));
        });
    }
}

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

using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Settings;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;

namespace Gsx.BambuLabPrinter.Web.Components.BambuLabPrinterSettingGroup;

public class BambuLabPrinterSettingGroupViewComponent : AbpViewComponent
{
    private readonly IBambuLabPrinterSettingsAppService _settingsAppService;

    public BambuLabPrinterSettingGroupViewComponent(IBambuLabPrinterSettingsAppService settingsAppService)
    {
        _settingsAppService = settingsAppService;
    }

    public virtual async Task<IViewComponentResult> InvokeAsync()
    {
        var model = await _settingsAppService.GetAsync();
        return View("~/Components/BambuLabPrinterSettingGroup/Default.cshtml", model);
    }
}

using System.Threading.Tasks;
using Gsx.Setup.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc.UI.RazorPages;
using Volo.Abp.Auditing;

namespace Gsx.Setup.Web.Pages.Setup;

[AllowAnonymous]
[DisableAuditing]
public class IndexModel : AbpPageModel
{
    private readonly ISetupWizardAppService _wizardAppService;

    public IndexModel(ISetupWizardAppService wizardAppService)
    {
        _wizardAppService = wizardAppService;
        LocalizationResourceType = typeof(SetupResource);
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var status = await _wizardAppService.GetStatusAsync(HttpContext.RequestAborted);
        if (status.IsInitialized)
        {
            return Forbid();
        }

        return Page();
    }
}

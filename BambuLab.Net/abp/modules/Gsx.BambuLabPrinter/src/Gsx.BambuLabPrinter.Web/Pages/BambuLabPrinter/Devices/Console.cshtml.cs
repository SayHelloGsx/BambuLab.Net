using System;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gsx.BambuLabPrinter.Web.Pages.BambuLabPrinter.Devices;

public class ConsoleModel : BambuLabPrinterPageModel
{
    private readonly IDeviceAppService _deviceAppService;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public DeviceDto Device { get; set; } = new();
    public bool CanUpdate { get; set; }
    public bool CanControl { get; set; }
    public bool CanManageFiles { get; set; }
    public bool CanViewCamera { get; set; }

    public ConsoleModel(IDeviceAppService deviceAppService)
    {
        _deviceAppService = deviceAppService;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (Id == Guid.Empty)
        {
            return RedirectToPage("/BambuLabPrinter/Devices/Index");
        }

        Device = await _deviceAppService.GetAsync(Id);
        CanUpdate = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.Update);
        CanControl = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.Control);
        CanManageFiles = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.ManageFiles);
        CanViewCamera = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.ViewCamera);
        return Page();
    }
}

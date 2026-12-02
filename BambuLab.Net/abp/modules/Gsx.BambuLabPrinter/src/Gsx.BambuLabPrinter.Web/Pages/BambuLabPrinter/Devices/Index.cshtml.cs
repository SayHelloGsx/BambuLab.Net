using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Permissions;
using Microsoft.AspNetCore.Authorization;

namespace Gsx.BambuLabPrinter.Web.Pages.BambuLabPrinter.Devices;

public class IndexModel : BambuLabPrinterPageModel
{
    public bool CanCreate { get; set; }
    public bool CanUpdate { get; set; }
    public bool CanDelete { get; set; }

    public async Task OnGetAsync()
    {
        CanCreate = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.Create);
        CanUpdate = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.Update);
        CanDelete = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.Delete);
    }
}

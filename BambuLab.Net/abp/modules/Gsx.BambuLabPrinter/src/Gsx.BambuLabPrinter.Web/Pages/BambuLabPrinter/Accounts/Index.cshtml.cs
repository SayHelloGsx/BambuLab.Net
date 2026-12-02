using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Permissions;
using Microsoft.AspNetCore.Authorization;

namespace Gsx.BambuLabPrinter.Web.Pages.BambuLabPrinter.Accounts;

public class IndexModel : BambuLabPrinterPageModel
{
    public bool CanCreate { get; set; }
    public bool CanUpdate { get; set; }
    public bool CanDelete { get; set; }
    public bool CanManageAll { get; set; }

    public async Task OnGetAsync()
    {
        CanCreate = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Accounts.Create);
        CanUpdate = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Accounts.Update);
        CanDelete = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Accounts.Delete);
        CanManageAll = await AuthorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Accounts.ManageAll);
    }
}

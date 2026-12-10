using System.Threading.Tasks;
using Gsx.MiHome.Permissions;
using Microsoft.AspNetCore.Authorization;

namespace Gsx.MiHome.Web.Pages.MiHome.Accounts;

public class IndexModel : MiHomePageModel
{
    public bool CanCreate { get; private set; }
    public bool CanUpdate { get; private set; }
    public bool CanDelete { get; private set; }
    public bool CanSyncSpeakers { get; private set; }

    public async Task OnGetAsync()
    {
        CanCreate = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Accounts.Create);
        CanUpdate = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Accounts.Update);
        CanDelete = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Accounts.Delete);
        CanSyncSpeakers = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Speakers.Sync);
    }
}

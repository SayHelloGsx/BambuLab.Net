using System;
using System.Threading.Tasks;
using Gsx.MiHome.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gsx.MiHome.Web.Pages.MiHome.Speakers;

public class IndexModel : MiHomePageModel
{
    [BindProperty(SupportsGet = true)]
    public Guid? AccountId { get; set; }

    public bool CanSync { get; private set; }
    public bool CanUpdate { get; private set; }
    public bool CanDelete { get; private set; }
    public bool CanSpeak { get; private set; }

    public async Task OnGetAsync()
    {
        CanSync = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Speakers.Sync);
        CanUpdate = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Speakers.Update);
        CanDelete = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Speakers.Delete);
        CanSpeak = await AuthorizationService.IsGrantedAsync(MiHomePermissions.Speakers.Speak);
    }
}

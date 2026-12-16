using System.Threading.Tasks;
using Gsx.MiHome.Localization;
using Gsx.MiHome.Permissions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.RazorPages;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Modularity;
using Volo.Abp.UI.Navigation;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.MiHome.Web;

public class MiHomeMenuContributor : IMenuContributor
{
    public Task ConfigureMenuAsync(MenuConfigurationContext context)
    {
        if (context.Menu.Name != StandardMenus.Main)
        {
            return Task.CompletedTask;
        }

        var l = context.GetLocalizer<MiHomeResource>();

        var groupMenu = new ApplicationMenuItem(
            MiHomeMenus.Prefix,
            l["Menu:MiHome"],
            icon: "fa fa-volume-up");

        groupMenu.AddItem(new ApplicationMenuItem(
            MiHomeMenus.Speakers,
            l["Menu:MiHomeSpeakers"],
            url: "/MiHome/Speakers",
            icon: "fa fa-bullhorn")
            .RequirePermissions(MiHomePermissions.Speakers.Default));

        groupMenu.AddItem(new ApplicationMenuItem(
            MiHomeMenus.Accounts,
            l["Menu:MiHomeAccounts"],
            url: "/MiHome/Accounts",
            icon: "fa fa-qrcode")
            .RequirePermissions(MiHomePermissions.Accounts.Default));

        context.Menu.AddItem(groupMenu);
        return Task.CompletedTask;
    }
}

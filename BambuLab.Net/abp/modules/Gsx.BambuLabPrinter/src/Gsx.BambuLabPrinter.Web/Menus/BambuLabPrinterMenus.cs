using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Permissions;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.UI.Navigation;

namespace Gsx.BambuLabPrinter.Web.Menus;

public static class BambuLabPrinterMenus
{
    public const string Prefix = "BambuLabPrinter";
    public const string Accounts = Prefix + ".Accounts";
    public const string Devices = Prefix + ".Devices";
}

public class BambuLabPrinterMenuContributor : IMenuContributor
{
    public Task ConfigureMenuAsync(MenuConfigurationContext context)
    {
        if (context.Menu.Name != StandardMenus.Main)
        {
            return Task.CompletedTask;
        }

        var l = context.GetLocalizer<BambuLabPrinterResource>();

        var groupMenu = new ApplicationMenuItem(
            BambuLabPrinterMenus.Prefix,
            l["Menu:BambuLabPrinter"],
            icon: "fa fa-cube");

        groupMenu.AddItem(new ApplicationMenuItem(
            BambuLabPrinterMenus.Devices,
            l["Menu:Devices"],
            url: "/BambuLabPrinter/Devices",
            icon: "fa fa-print")
            .RequirePermissions(BambuLabPrinterPermissions.Devices.Default));

        groupMenu.AddItem(new ApplicationMenuItem(
            BambuLabPrinterMenus.Accounts,
            l["Menu:BambuLabAccounts"],
            url: "/BambuLabPrinter/Accounts",
            icon: "fa fa-cloud")
            .RequirePermissions(BambuLabPrinterPermissions.Accounts.Default));

        context.Menu.AddItem(groupMenu);
        return Task.CompletedTask;
    }
}

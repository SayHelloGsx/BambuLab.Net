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

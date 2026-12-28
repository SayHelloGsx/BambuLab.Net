using Gsx.BambuLabPrinter.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.Reflection;

namespace Gsx.BambuLabPrinter.Permissions;

public class BambuLabPrinterPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var group = context.AddGroup(BambuLabPrinterPermissions.GroupName, L("Permission:BambuLabPrinter"));

        var accounts = group.AddPermission(BambuLabPrinterPermissions.Accounts.Default, L("Permission:Accounts"));
        accounts.AddChild(BambuLabPrinterPermissions.Accounts.Create, L("Permission:Accounts.Create"));
        accounts.AddChild(BambuLabPrinterPermissions.Accounts.Update, L("Permission:Accounts.Update"));
        accounts.AddChild(BambuLabPrinterPermissions.Accounts.Delete, L("Permission:Accounts.Delete"));
        accounts.AddChild(BambuLabPrinterPermissions.Accounts.ManageAll, L("Permission:Accounts.ManageAll"));

        var devices = group.AddPermission(BambuLabPrinterPermissions.Devices.Default, L("Permission:Devices"));
        devices.AddChild(BambuLabPrinterPermissions.Devices.Create, L("Permission:Devices.Create"));
        devices.AddChild(BambuLabPrinterPermissions.Devices.Update, L("Permission:Devices.Update"));
        devices.AddChild(BambuLabPrinterPermissions.Devices.Delete, L("Permission:Devices.Delete"));
        devices.AddChild(BambuLabPrinterPermissions.Devices.Control, L("Permission:Devices.Control"));
        devices.AddChild(BambuLabPrinterPermissions.Devices.ManageFiles, L("Permission:Devices.ManageFiles"));
        devices.AddChild(BambuLabPrinterPermissions.Devices.ViewCamera, L("Permission:Devices.ViewCamera"));
        devices.AddChild(BambuLabPrinterPermissions.Devices.ManageAll, L("Permission:Devices.ManageAll"));

        group.AddPermission(BambuLabPrinterPermissions.Settings.Default, L("Permission:Settings"));
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<BambuLabPrinterResource>(name);
    }
}

using Gsx.BambuLabPrinter.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.Reflection;

namespace Gsx.BambuLabPrinter.Permissions;

public static class BambuLabPrinterPermissions
{
    public const string GroupName = "BambuLabPrinter";

    public static class Accounts
    {
        public const string Default = GroupName + ".Accounts";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
        public const string ManageAll = Default + ".ManageAll";
    }

    public static class Devices
    {
        public const string Default = GroupName + ".Devices";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
        public const string Control = Default + ".Control";
        public const string ManageFiles = Default + ".ManageFiles";
        public const string ViewCamera = Default + ".ViewCamera";
        public const string ManageAll = Default + ".ManageAll";
    }

    public static string[] GetAll()
    {
        return ReflectionHelper.GetPublicConstantsRecursively(typeof(BambuLabPrinterPermissions));
    }
}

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
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<BambuLabPrinterResource>(name);
    }
}

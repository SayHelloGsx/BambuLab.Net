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

    public static class Settings
    {
        public const string Default = GroupName + ".Settings";
    }

    public static string[] GetAll()
    {
        return ReflectionHelper.GetPublicConstantsRecursively(typeof(BambuLabPrinterPermissions));
    }
}

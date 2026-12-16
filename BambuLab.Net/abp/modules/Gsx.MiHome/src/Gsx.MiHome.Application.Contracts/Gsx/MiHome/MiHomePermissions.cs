using Gsx.MiHome.Localization;
using Volo.Abp.Application;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.Reflection;

namespace Gsx.MiHome.Permissions
{
    public static class MiHomePermissions
    {
        public const string GroupName = "MiHome";

        public static class Accounts
        {
            public const string Default = GroupName + ".Accounts";
            public const string Create = Default + ".Create";
            public const string Update = Default + ".Update";
            public const string Delete = Default + ".Delete";
            public const string ManageAll = Default + ".ManageAll";
        }

        public static class Speakers
        {
            public const string Default = GroupName + ".Speakers";
            public const string Sync = Default + ".Sync";
            public const string Update = Default + ".Update";
            public const string Delete = Default + ".Delete";
            public const string Speak = Default + ".Speak";
            public const string ManageAll = Default + ".ManageAll";
        }

        public static string[] GetAll() => ReflectionHelper.GetPublicConstantsRecursively(typeof(MiHomePermissions));
    }
}

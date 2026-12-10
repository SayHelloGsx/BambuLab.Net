using Gsx.MiHome.Localization;
using Volo.Abp.Application;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.Reflection;

namespace Gsx.MiHome
{
    public static class MiHomeRemoteServiceConsts
    {
        public const string RemoteServiceName = "MiHome";
        public const string ModuleName = "mihome";
    }

    [DependsOn(
        typeof(MiHomeDomainSharedModule),
        typeof(AbpDddApplicationContractsModule),
        typeof(AbpAuthorizationModule)
    )]
    public class MiHomeApplicationContractsModule : AbpModule
    {
    }
}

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

    public class MiHomePermissionDefinitionProvider : PermissionDefinitionProvider
    {
        public override void Define(IPermissionDefinitionContext context)
        {
            var group = context.AddGroup(MiHomePermissions.GroupName, L("Permission:MiHome"));

            var accounts = group.AddPermission(MiHomePermissions.Accounts.Default, L("Permission:Accounts"));
            accounts.AddChild(MiHomePermissions.Accounts.Create, L("Permission:Accounts.Create"));
            accounts.AddChild(MiHomePermissions.Accounts.Update, L("Permission:Accounts.Update"));
            accounts.AddChild(MiHomePermissions.Accounts.Delete, L("Permission:Accounts.Delete"));
            accounts.AddChild(MiHomePermissions.Accounts.ManageAll, L("Permission:Accounts.ManageAll"));

            var speakers = group.AddPermission(MiHomePermissions.Speakers.Default, L("Permission:Speakers"));
            speakers.AddChild(MiHomePermissions.Speakers.Sync, L("Permission:Speakers.Sync"));
            speakers.AddChild(MiHomePermissions.Speakers.Update, L("Permission:Speakers.Update"));
            speakers.AddChild(MiHomePermissions.Speakers.Delete, L("Permission:Speakers.Delete"));
            speakers.AddChild(MiHomePermissions.Speakers.Speak, L("Permission:Speakers.Speak"));
            speakers.AddChild(MiHomePermissions.Speakers.ManageAll, L("Permission:Speakers.ManageAll"));
        }

        private static LocalizableString L(string name) => LocalizableString.Create<MiHomeResource>(name);
    }
}

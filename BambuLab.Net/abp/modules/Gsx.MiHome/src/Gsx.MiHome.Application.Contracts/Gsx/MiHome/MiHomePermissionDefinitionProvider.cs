using Gsx.MiHome.Localization;
using Volo.Abp.Application;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.Reflection;

namespace Gsx.MiHome.Permissions
{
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

using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Permissions;
using Gsx.BambuLabPrinter.Web.Components.BambuLabPrinterSettingGroup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Volo.Abp.SettingManagement.Web.Pages.SettingManagement;

namespace Gsx.BambuLabPrinter.Web.Settings;

public class BambuLabPrinterSettingPageContributor : SettingPageContributorBase
{
    public BambuLabPrinterSettingPageContributor()
    {
        RequiredPermissions(BambuLabPrinterPermissions.Settings.Default);
    }

    public override Task ConfigureAsync(SettingPageCreationContext context)
    {
        var l = context.ServiceProvider.GetRequiredService<IStringLocalizer<BambuLabPrinterResource>>();
        context.Groups.Add(
            new SettingPageGroup(
                "Gsx.BambuLabPrinter",
                l["Menu:BambuLabPrinterSettings"],
                typeof(BambuLabPrinterSettingGroupViewComponent)));

        return Task.CompletedTask;
    }
}

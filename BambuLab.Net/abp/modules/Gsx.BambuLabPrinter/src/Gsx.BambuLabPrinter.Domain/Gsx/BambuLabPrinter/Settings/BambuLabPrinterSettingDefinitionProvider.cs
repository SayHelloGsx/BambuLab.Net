using System.Globalization;
using Gsx.BambuLabPrinter.Localization;
using Volo.Abp.Localization;
using Volo.Abp.Settings;

namespace Gsx.BambuLabPrinter.Settings;

public class BambuLabPrinterSettingDefinitionProvider : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        context.Add(
            new SettingDefinition(
                BambuLabPrinterSettings.AutoTurnOffLedAfterFinish,
                BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedAfterFinish.ToString().ToLowerInvariant(),
                L("DisplayName:BambuLabPrinter.AutoTurnOffLedAfterFinish"),
                L("Description:BambuLabPrinter.AutoTurnOffLedAfterFinish"),
                isVisibleToClients: true),
            new SettingDefinition(
                BambuLabPrinterSettings.AutoTurnOffLedDelayMinutes,
                BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedDelayMinutes.ToString(CultureInfo.InvariantCulture),
                L("DisplayName:BambuLabPrinter.AutoTurnOffLedDelayMinutes"),
                L("Description:BambuLabPrinter.AutoTurnOffLedDelayMinutes"),
                isVisibleToClients: true));
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<BambuLabPrinterResource>(name);
    }
}

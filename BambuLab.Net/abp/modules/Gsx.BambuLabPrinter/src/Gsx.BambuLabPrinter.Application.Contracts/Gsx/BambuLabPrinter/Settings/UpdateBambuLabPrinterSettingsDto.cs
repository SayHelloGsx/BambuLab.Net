using System.ComponentModel.DataAnnotations;

namespace Gsx.BambuLabPrinter.Settings;

public class UpdateBambuLabPrinterSettingsDto
{
    public bool AutoTurnOffLedAfterFinish { get; set; }

    [Range(
        BambuLabPrinterSettingConsts.MinAutoTurnOffLedDelayMinutes,
        BambuLabPrinterSettingConsts.MaxAutoTurnOffLedDelayMinutes)]
    public int AutoTurnOffLedDelayMinutes { get; set; } = BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedDelayMinutes;
}

using System;
using System.Globalization;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Permissions;
using Gsx.BambuLabPrinter.Runtime;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;

namespace Gsx.BambuLabPrinter.Settings;

[Authorize(BambuLabPrinterPermissions.Settings.Default)]
[RemoteService(false)]
public class BambuLabPrinterSettingsAppService : BambuLabPrinterAppServiceBase, IBambuLabPrinterSettingsAppService
{
    protected ISettingManager SettingManager { get; }
    protected IPrinterLedAutoOffScheduler LedAutoOffScheduler { get; }

    public BambuLabPrinterSettingsAppService(
        ISettingManager settingManager,
        IPrinterLedAutoOffScheduler ledAutoOffScheduler)
    {
        SettingManager = settingManager;
        LedAutoOffScheduler = ledAutoOffScheduler;
    }

    public virtual async Task<BambuLabPrinterSettingsDto> GetAsync()
    {
        var autoTurnOff = await SettingProvider.GetAsync(
            BambuLabPrinterSettings.AutoTurnOffLedAfterFinish,
            BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedAfterFinish);

        var rawDelayMinutes = await SettingProvider.GetAsync(
            BambuLabPrinterSettings.AutoTurnOffLedDelayMinutes,
            BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedDelayMinutes);

        var clampedDelayMinutes = Math.Clamp(
            rawDelayMinutes,
            BambuLabPrinterSettingConsts.MinAutoTurnOffLedDelayMinutes,
            BambuLabPrinterSettingConsts.MaxAutoTurnOffLedDelayMinutes);

        return new BambuLabPrinterSettingsDto
        {
            AutoTurnOffLedAfterFinish = autoTurnOff,
            AutoTurnOffLedDelayMinutes = clampedDelayMinutes
        };
    }

    public virtual async Task UpdateAsync(UpdateBambuLabPrinterSettingsDto input)
    {
        var clampedDelayMinutes = Math.Clamp(
            input.AutoTurnOffLedDelayMinutes,
            BambuLabPrinterSettingConsts.MinAutoTurnOffLedDelayMinutes,
            BambuLabPrinterSettingConsts.MaxAutoTurnOffLedDelayMinutes);

        await SettingManager.SetForTenantOrGlobalAsync(
            CurrentTenant.Id,
            BambuLabPrinterSettings.AutoTurnOffLedAfterFinish,
            input.AutoTurnOffLedAfterFinish.ToString().ToLowerInvariant());

        await SettingManager.SetForTenantOrGlobalAsync(
            CurrentTenant.Id,
            BambuLabPrinterSettings.AutoTurnOffLedDelayMinutes,
            clampedDelayMinutes.ToString(CultureInfo.InvariantCulture));

        if (!input.AutoTurnOffLedAfterFinish)
        {
            await LedAutoOffScheduler.CancelTenantPendingAsync(CurrentTenant.Id);
        }
    }
}

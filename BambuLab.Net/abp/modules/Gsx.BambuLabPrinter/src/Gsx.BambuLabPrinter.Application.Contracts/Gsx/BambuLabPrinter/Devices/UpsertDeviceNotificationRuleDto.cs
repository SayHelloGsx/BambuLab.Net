using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class UpsertDeviceNotificationRuleDto : IValidatableObject
{
    public PrinterNotificationTriggerState TriggerState { get; set; }

    [Required]
    [StringLength(DeviceNotificationConsts.MaxProviderNameLength)]
    public string ProviderName { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    [StringLength(DeviceNotificationConsts.MaxCustomTemplateLength)]
    public string? CustomTemplate { get; set; }

    [StringLength(DeviceNotificationConsts.MaxCultureNameLength)]
    public string? CultureName { get; set; }

    [StringLength(DeviceNotificationConsts.MaxActiveScheduleCronLength)]
    public string? ActiveScheduleCron { get; set; }

    [StringLength(DeviceNotificationConsts.MaxTimeZoneIdLength)]
    public string? TimeZoneId { get; set; }

    public List<int>? ProgressThresholds { get; set; }

    public Dictionary<string, string>? Parameters { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var localizer = validationContext.GetService<IStringLocalizer<BambuLabPrinterResource>>();

        if (!string.IsNullOrWhiteSpace(CultureName))
        {
            var candidate = CultureName.Trim();
            CultureInfo? culture = null;
            try
            {
                culture = CultureInfo.GetCultureInfo(candidate);
            }
            catch (CultureNotFoundException)
            {
            }

            if (culture == null || string.IsNullOrWhiteSpace(culture.Name))
            {
                var message = localizer != null
                    ? localizer["Notification:InvalidCultureName", candidate].Value
                    : $"Unsupported or invalid culture name: '{candidate}'.";
                yield return new ValidationResult(message, new[] { nameof(CultureName) });
            }
        }

        if (!string.IsNullOrWhiteSpace(ActiveScheduleCron))
        {
            var rawCron = ActiveScheduleCron.Trim();
            if (!NotificationScheduleCronHelper.TryParseSchedule(rawCron, out _, out _))
            {
                var message = localizer != null
                    ? localizer["Notification:InvalidScheduleCron", rawCron].Value
                    : $"Invalid 5-field Cron expression: '{rawCron}'.";
                yield return new ValidationResult(message, new[] { nameof(ActiveScheduleCron) });
            }
        }

        if (!string.IsNullOrWhiteSpace(TimeZoneId))
        {
            var rawTz = TimeZoneId.Trim();
            if (!NotificationScheduleCronHelper.IsValidTimeZoneId(rawTz, out _))
            {
                var message = localizer != null
                    ? localizer["Notification:InvalidTimeZoneId", rawTz].Value
                    : $"Unsupported or invalid timezone ID: '{rawTz}'.";
                yield return new ValidationResult(message, new[] { nameof(TimeZoneId) });
            }
        }

        if (TriggerState == PrinterNotificationTriggerState.PrintProgress)
        {
            if (ProgressThresholds is { Count: > 0 })
            {
                foreach (var pct in ProgressThresholds)
                {
                    if (pct < PrintProgressThresholdHelper.MinPercent || pct > PrintProgressThresholdHelper.MaxPercent)
                    {
                        var message = localizer != null
                            ? localizer["Notification:InvalidProgressThreshold", pct].Value
                            : $"Invalid print progress percentage '{pct}' (must be an integer between 1 and 100).";
                        yield return new ValidationResult(message, new[] { nameof(ProgressThresholds) });
                        yield break;
                    }
                }
            }

            if (IsEnabled && !PrintProgressThresholdHelper.TryNormalize(ProgressThresholds, out _, out _))
            {
                var message = localizer != null
                    ? localizer["Notification:ProgressThresholdsRequired"].Value
                    : "Please add at least one print progress percentage between 1% and 100%.";
                yield return new ValidationResult(message, new[] { nameof(ProgressThresholds) });
            }
        }
    }
}

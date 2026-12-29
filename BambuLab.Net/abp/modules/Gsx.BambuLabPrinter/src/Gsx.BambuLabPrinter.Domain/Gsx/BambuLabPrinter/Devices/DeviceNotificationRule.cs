using System;
using System.Collections.Generic;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class DeviceNotificationRule : Entity<Guid>
{
    public virtual Guid DeviceId { get; protected set; }
    public virtual PrinterNotificationTriggerState TriggerState { get; protected set; }
    public virtual string ProviderName { get; protected set; } = string.Empty;
    public virtual bool IsEnabled { get; protected set; } = true;
    public virtual string? CustomTemplate { get; protected set; }
    public virtual string? ParametersJson { get; protected set; }
    public virtual string? CultureName { get; protected set; }
    public virtual string? ActiveScheduleCron { get; protected set; }
    public virtual string? TimeZoneId { get; protected set; }
    public virtual string? ProgressThresholds { get; protected set; }

    public virtual bool IsAllDay => string.IsNullOrWhiteSpace(ActiveScheduleCron);

    protected DeviceNotificationRule()
    {
    }

    internal DeviceNotificationRule(
        Guid id,
        Guid deviceId,
        PrinterNotificationTriggerState triggerState,
        string providerName,
        bool isEnabled,
        string? customTemplate,
        string? parametersJson,
        string? cultureName = null,
        string? activeScheduleCron = null,
        string? timeZoneId = null,
        string? progressThresholds = null)
        : base(id)
    {
        DeviceId = deviceId;
        TriggerState = triggerState;
        ProviderName = Check.NotNullOrWhiteSpace(
            providerName?.Trim(),
            nameof(providerName),
            DeviceNotificationConsts.MaxProviderNameLength);
        Update(isEnabled, customTemplate, parametersJson, cultureName, activeScheduleCron, timeZoneId, progressThresholds);
    }

    internal void Update(
        bool isEnabled,
        string? customTemplate,
        string? parametersJson,
        string? cultureName = null,
        string? activeScheduleCron = null,
        string? timeZoneId = null,
        string? progressThresholds = null)
    {
        IsEnabled = isEnabled;
        CustomTemplate = string.IsNullOrWhiteSpace(customTemplate)
            ? null
            : Check.Length(customTemplate.Trim(), nameof(customTemplate), DeviceNotificationConsts.MaxCustomTemplateLength);
        ParametersJson = string.IsNullOrWhiteSpace(parametersJson)
            ? null
            : Check.Length(parametersJson.Trim(), nameof(parametersJson), DeviceNotificationConsts.MaxParametersJsonLength);
        CultureName = string.IsNullOrWhiteSpace(cultureName)
            ? null
            : Check.Length(cultureName.Trim(), nameof(cultureName), DeviceNotificationConsts.MaxCultureNameLength);
        SetActiveSchedule(activeScheduleCron, timeZoneId);
        SetProgressThresholds(progressThresholds);
    }

    public virtual void SetProgressThresholds(string? progressThresholds)
    {
        if (TriggerState != PrinterNotificationTriggerState.PrintProgress)
        {
            ProgressThresholds = null;
            return;
        }

        if (string.IsNullOrWhiteSpace(progressThresholds))
        {
            if (IsEnabled)
            {
                throw new BusinessException(BambuLabPrinterErrorCodes.Devices.InvalidNotificationProgressThresholds);
            }

            ProgressThresholds = null;
            return;
        }

        if (!PrintProgressThresholdHelper.TryParse(progressThresholds, out _, out var normalizedCsv) ||
            string.IsNullOrWhiteSpace(normalizedCsv))
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.InvalidNotificationProgressThresholds);
        }

        ProgressThresholds = Check.Length(normalizedCsv, nameof(progressThresholds), DeviceNotificationConsts.MaxProgressThresholdsLength);
    }

    public virtual IReadOnlyList<int> GetProgressThresholdPercentages() =>
        TriggerState == PrinterNotificationTriggerState.PrintProgress
            ? PrintProgressThresholdHelper.ParseOrEmpty(ProgressThresholds)
            : Array.Empty<int>();

    public virtual void SetActiveSchedule(string? activeScheduleCron, string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(activeScheduleCron))
        {
            ActiveScheduleCron = null;
            TimeZoneId = null;
            return;
        }

        if (!NotificationScheduleCronHelper.TryParseSchedule(activeScheduleCron, out _, out var normalizedCron))
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.InvalidNotificationScheduleCron);
        }

        string? resolvedTimeZone = null;
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            if (!NotificationScheduleCronHelper.IsValidTimeZoneId(timeZoneId, out var normalizedTz))
            {
                throw new BusinessException(BambuLabPrinterErrorCodes.Devices.InvalidNotificationTimeZone)
                    .WithData("TimeZoneId", timeZoneId.Trim());
            }

            resolvedTimeZone = Check.Length(normalizedTz, nameof(timeZoneId), DeviceNotificationConsts.MaxTimeZoneIdLength);
        }

        ActiveScheduleCron = Check.Length(normalizedCron, nameof(activeScheduleCron), DeviceNotificationConsts.MaxActiveScheduleCronLength);
        TimeZoneId = resolvedTimeZone;
    }

    public virtual bool IsActiveAt(DateTime localDateTime)
    {
        if (string.IsNullOrWhiteSpace(ActiveScheduleCron))
        {
            return true;
        }

        return NotificationScheduleCronHelper.IsMatch(ActiveScheduleCron, localDateTime);
    }
}

using System;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public sealed record DeviceNotificationRuleSpec(
    PrinterNotificationTriggerState TriggerState,
    string ProviderName,
    bool IsEnabled,
    string? CustomTemplate,
    string? ParametersJson);

public class DeviceNotificationRule : Entity<Guid>
{
    public virtual Guid DeviceId { get; protected set; }
    public virtual PrinterNotificationTriggerState TriggerState { get; protected set; }
    public virtual string ProviderName { get; protected set; } = string.Empty;
    public virtual bool IsEnabled { get; protected set; } = true;
    public virtual string? CustomTemplate { get; protected set; }
    public virtual string? ParametersJson { get; protected set; }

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
        string? parametersJson)
        : base(id)
    {
        DeviceId = deviceId;
        TriggerState = triggerState;
        ProviderName = Check.NotNullOrWhiteSpace(
            providerName?.Trim(),
            nameof(providerName),
            DeviceNotificationConsts.MaxProviderNameLength);
        Update(isEnabled, customTemplate, parametersJson);
    }

    internal void Update(bool isEnabled, string? customTemplate, string? parametersJson)
    {
        IsEnabled = isEnabled;
        CustomTemplate = string.IsNullOrWhiteSpace(customTemplate)
            ? null
            : Check.Length(customTemplate.Trim(), nameof(customTemplate), DeviceNotificationConsts.MaxCustomTemplateLength);
        ParametersJson = string.IsNullOrWhiteSpace(parametersJson)
            ? null
            : Check.Length(parametersJson.Trim(), nameof(parametersJson), DeviceNotificationConsts.MaxParametersJsonLength);
    }
}

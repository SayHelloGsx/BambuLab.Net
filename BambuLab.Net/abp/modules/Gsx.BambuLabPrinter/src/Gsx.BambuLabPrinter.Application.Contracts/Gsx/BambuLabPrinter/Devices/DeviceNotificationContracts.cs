using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class NotificationProviderParameterOptionDto
{
    public string Value { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}

public class NotificationProviderParameterDto
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Placeholder { get; set; }
    public bool IsRequired { get; set; }
    public bool IsSecret { get; set; }
    public string InputType { get; set; } = "text";
    public List<NotificationProviderParameterOptionDto> Options { get; set; } = new();
    public string? EmptyOptionsHint { get; set; }
}

public class NotificationProviderDto
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool SupportsCustomContent { get; set; }
    public List<NotificationProviderParameterDto> Parameters { get; set; } = new();
}

public class NotificationTriggerStateMetadataDto
{
    public PrinterNotificationTriggerState State { get; set; }
    public string StateCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string DefaultTemplate { get; set; } = string.Empty;
}

public class DeviceNotificationRuleDto
{
    public Guid Id { get; set; }
    public PrinterNotificationTriggerState TriggerState { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string? CustomTemplate { get; set; }
    public Dictionary<string, string> Parameters { get; set; } = new();
}

public class DeviceNotificationSettingsDto : IHasConcurrencyStamp
{
    public Guid DeviceId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string Serial { get; set; } = string.Empty;
    public bool IsDeviceEnabled { get; set; }
    public bool AutoConnect { get; set; }
    public string ConcurrencyStamp { get; set; } = string.Empty;

    public List<NotificationProviderDto> AvailableProviders { get; set; } = new();
    public List<NotificationTriggerStateMetadataDto> AvailableStates { get; set; } = new();
    public List<string> TemplatePlaceholders { get; set; } = new();
    public List<DeviceNotificationRuleDto> Rules { get; set; } = new();
}

public class UpsertDeviceNotificationRuleDto
{
    public PrinterNotificationTriggerState TriggerState { get; set; }

    [Required]
    [StringLength(DeviceNotificationConsts.MaxProviderNameLength)]
    public string ProviderName { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    [StringLength(DeviceNotificationConsts.MaxCustomTemplateLength)]
    public string? CustomTemplate { get; set; }

    public Dictionary<string, string>? Parameters { get; set; }
}

public class UpdateDeviceNotificationSettingsDto : IHasConcurrencyStamp
{
    public bool? EnableAutoConnect { get; set; }

    public List<UpsertDeviceNotificationRuleDto> Rules { get; set; } = new();

    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;
}

public class SendTestDeviceNotificationDto
{
    public PrinterNotificationTriggerState TriggerState { get; set; } = PrinterNotificationTriggerState.Finish;

    [Required]
    [StringLength(DeviceNotificationConsts.MaxProviderNameLength)]
    public string ProviderName { get; set; } = string.Empty;

    [StringLength(DeviceNotificationConsts.MaxCustomTemplateLength)]
    public string? CustomTemplate { get; set; }

    public Dictionary<string, string>? Parameters { get; set; }
}

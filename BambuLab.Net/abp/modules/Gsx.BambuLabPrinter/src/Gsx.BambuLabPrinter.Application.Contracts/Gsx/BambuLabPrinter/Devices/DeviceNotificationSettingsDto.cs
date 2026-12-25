using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class DeviceNotificationSettingsDto : IHasConcurrencyStamp
{
    public Guid DeviceId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string Serial { get; set; } = string.Empty;
    public bool IsDeviceEnabled { get; set; }
    public bool AutoConnect { get; set; }
    public string ServerTimeZoneId { get; set; } = string.Empty;
    public string ConcurrencyStamp { get; set; } = string.Empty;

    public List<NotificationProviderDto> AvailableProviders { get; set; } = new();
    public List<NotificationTriggerStateMetadataDto> AvailableStates { get; set; } = new();
    public List<string> TemplatePlaceholders { get; set; } = new();
    public List<DeviceNotificationRuleDto> Rules { get; set; } = new();
}

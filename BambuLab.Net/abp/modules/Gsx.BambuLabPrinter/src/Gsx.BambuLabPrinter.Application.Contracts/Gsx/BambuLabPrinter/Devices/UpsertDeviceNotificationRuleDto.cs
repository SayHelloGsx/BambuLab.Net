using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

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

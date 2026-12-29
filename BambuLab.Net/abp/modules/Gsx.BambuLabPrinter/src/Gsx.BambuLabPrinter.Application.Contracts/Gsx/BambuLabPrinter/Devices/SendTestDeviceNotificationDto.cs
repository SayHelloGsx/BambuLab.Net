using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class SendTestDeviceNotificationDto
{
    public PrinterNotificationTriggerState TriggerState { get; set; } = PrinterNotificationTriggerState.Finish;

    [Required]
    [StringLength(DeviceNotificationConsts.MaxProviderNameLength)]
    public string ProviderName { get; set; } = string.Empty;

    [StringLength(DeviceNotificationConsts.MaxCustomTemplateLength)]
    public string? CustomTemplate { get; set; }

    public List<int>? ProgressThresholds { get; set; }

    public Dictionary<string, string>? Parameters { get; set; }
}

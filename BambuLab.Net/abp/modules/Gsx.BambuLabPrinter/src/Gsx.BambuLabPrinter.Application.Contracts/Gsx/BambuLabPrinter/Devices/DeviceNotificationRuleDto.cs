using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class DeviceNotificationRuleDto
{
    public Guid Id { get; set; }
    public PrinterNotificationTriggerState TriggerState { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string? CustomTemplate { get; set; }
    public string? CultureName { get; set; }
    public string? ActiveScheduleCron { get; set; }
    public string? TimeZoneId { get; set; }
    public List<int> ProgressThresholds { get; set; } = new();
    public Dictionary<string, string> Parameters { get; set; } = new();
}

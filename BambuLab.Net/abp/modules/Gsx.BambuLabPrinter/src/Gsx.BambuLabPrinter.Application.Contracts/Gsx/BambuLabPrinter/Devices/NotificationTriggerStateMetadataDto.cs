using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class NotificationTriggerStateMetadataDto
{
    public PrinterNotificationTriggerState State { get; set; }
    public string StateCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string DefaultTemplate { get; set; } = string.Empty;
}

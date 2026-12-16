using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class UpdateDeviceNotificationSettingsDto : IHasConcurrencyStamp
{
    public bool? EnableAutoConnect { get; set; }

    public List<UpsertDeviceNotificationRuleDto> Rules { get; set; } = new();

    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;
}

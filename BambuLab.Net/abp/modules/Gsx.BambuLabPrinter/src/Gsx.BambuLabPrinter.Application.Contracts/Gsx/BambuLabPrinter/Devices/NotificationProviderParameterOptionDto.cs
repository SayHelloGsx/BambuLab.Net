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

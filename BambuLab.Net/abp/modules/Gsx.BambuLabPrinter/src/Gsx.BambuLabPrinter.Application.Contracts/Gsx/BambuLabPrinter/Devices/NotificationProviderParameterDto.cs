using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Gsx.BambuLabPrinter.Notifications;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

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

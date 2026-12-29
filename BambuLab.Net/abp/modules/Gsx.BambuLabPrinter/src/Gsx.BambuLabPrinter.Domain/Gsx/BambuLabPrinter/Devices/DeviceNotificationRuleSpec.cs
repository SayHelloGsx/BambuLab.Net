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
    string? ParametersJson,
    string? CultureName = null,
    string? ActiveScheduleCron = null,
    string? TimeZoneId = null,
    string? ProgressThresholds = null);

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class UpsertDeviceNotificationRuleDto : IValidatableObject
{
    public PrinterNotificationTriggerState TriggerState { get; set; }

    [Required]
    [StringLength(DeviceNotificationConsts.MaxProviderNameLength)]
    public string ProviderName { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    [StringLength(DeviceNotificationConsts.MaxCustomTemplateLength)]
    public string? CustomTemplate { get; set; }

    [StringLength(DeviceNotificationConsts.MaxCultureNameLength)]
    public string? CultureName { get; set; }

    public Dictionary<string, string>? Parameters { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(CultureName))
        {
            var candidate = CultureName.Trim();
            CultureInfo? culture = null;
            try
            {
                culture = CultureInfo.GetCultureInfo(candidate);
            }
            catch (CultureNotFoundException)
            {
            }

            if (culture == null || string.IsNullOrWhiteSpace(culture.Name))
            {
                var localizer = validationContext.GetService<IStringLocalizer<BambuLabPrinterResource>>();
                var message = localizer != null
                    ? localizer["Notification:InvalidCultureName", candidate].Value
                    : $"Unsupported or invalid culture name: '{candidate}'.";
                yield return new ValidationResult(message, new[] { nameof(CultureName) });
            }
        }
    }
}

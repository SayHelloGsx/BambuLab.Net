using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Microsoft.Extensions.Localization;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Notifications;

public interface IBambuNotificationProvider
{
    string Name { get; }
    bool SupportsCustomContent { get; }
    IReadOnlyList<NotificationProviderParameterDescriptor> ParameterDescriptors { get; }
    string GetDisplayName(IStringLocalizer localizer);
    string? GetDescription(IStringLocalizer localizer);

    Task<IReadOnlyList<NotificationProviderParameterDto>> GetParametersAsync(
        Guid ownerId,
        IStringLocalizer defaultLocalizer,
        CancellationToken cancellationToken = default)
    {
        var items = ParameterDescriptors.Select(d => new NotificationProviderParameterDto
        {
            Key = d.Key,
            DisplayName = defaultLocalizer[d.DisplayNameLocalizationKey].Value,
            Placeholder = string.IsNullOrWhiteSpace(d.PlaceholderLocalizationKey)
                ? null
                : defaultLocalizer[d.PlaceholderLocalizationKey!].Value,
            IsRequired = d.IsRequired,
            IsSecret = d.IsSecret,
            InputType = d.IsSecret ? "password" : "text"
        }).ToList();

        return Task.FromResult<IReadOnlyList<NotificationProviderParameterDto>>(items);
    }

    Task SendAsync(PrinterNotificationContext context, CancellationToken cancellationToken = default);
}

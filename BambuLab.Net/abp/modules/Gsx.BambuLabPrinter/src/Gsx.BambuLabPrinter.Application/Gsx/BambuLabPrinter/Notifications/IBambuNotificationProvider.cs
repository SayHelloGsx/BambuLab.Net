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

public sealed record NotificationProviderParameterDescriptor(
    string Key,
    string DisplayNameLocalizationKey,
    string? PlaceholderLocalizationKey = null,
    bool IsRequired = false,
    bool IsSecret = false);

public sealed class PrinterNotificationContext
{
    public Guid? TenantId { get; init; }
    public Guid DeviceId { get; init; }
    public Guid OwnerId { get; init; }
    public string DeviceName { get; init; } = string.Empty;
    public string Serial { get; init; } = string.Empty;
    public PrinterNotificationTriggerState TriggerState { get; init; }
    public string TriggerStateDisplayName { get; init; } = string.Empty;
    public string PreviousState { get; init; } = string.Empty;
    public string CurrentState { get; init; } = string.Empty;
    public string CurrentStage { get; init; } = string.Empty;
    public string? FileName { get; init; }
    public int? ProgressPercent { get; init; }
    public IReadOnlyList<string> FaultCodes { get; init; } = Array.Empty<string>();
    public DateTime OccurredAtUtc { get; init; }
    public bool IsTest { get; init; }
    public string? CustomTemplate { get; init; }
    public string? RenderedContent { get; init; }
    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();
}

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

[ExposeServices(typeof(IBambuNotificationProvider), typeof(ConsoleNotificationProvider))]
public class ConsoleNotificationProvider : IBambuNotificationProvider, ITransientDependency
{
    public virtual string Name => DeviceNotificationConsts.ConsoleProviderName;

    public virtual bool SupportsCustomContent => true;

    public virtual IReadOnlyList<NotificationProviderParameterDescriptor> ParameterDescriptors =>
        Array.Empty<NotificationProviderParameterDescriptor>();

    protected virtual TextWriter OutputWriter => Console.Out;

    public virtual string GetDisplayName(IStringLocalizer localizer) =>
        localizer["Notification:Provider:Console"];

    public virtual string? GetDescription(IStringLocalizer localizer) =>
        localizer["Notification:Provider:ConsoleDesc"];

    public virtual async Task SendAsync(PrinterNotificationContext context, CancellationToken cancellationToken = default)
    {
        var prefix = context.IsTest ? "[BambuLab Notification TEST]" : "[BambuLab Notification]";
        var localTimestamp = context.OccurredAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        var content = string.IsNullOrWhiteSpace(context.RenderedContent)
            ? $"{context.DeviceName} ({context.Serial}) -> {context.TriggerStateDisplayName}"
            : context.RenderedContent;

        var formatted = $"{prefix} [{localTimestamp}] {context.DeviceName} ({context.Serial}) | {context.TriggerState} | {content}";
        await OutputWriter.WriteLineAsync(formatted.AsMemory(), cancellationToken);
    }
}

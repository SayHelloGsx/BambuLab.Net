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

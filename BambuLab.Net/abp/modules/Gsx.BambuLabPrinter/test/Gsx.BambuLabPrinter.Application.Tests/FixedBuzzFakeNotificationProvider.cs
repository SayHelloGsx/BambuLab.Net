using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Camera;
using BambuLab.Sdk.Ftp;
using BambuLab.Sdk.Http;
using BambuLab.Sdk.Models;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.Modularity;

namespace Gsx.BambuLabPrinter;

public sealed class FixedBuzzFakeNotificationProvider : IBambuNotificationProvider
{
    private readonly CapturedPrinterNotificationSink _sink;

    public FixedBuzzFakeNotificationProvider(CapturedPrinterNotificationSink sink)
    {
        _sink = sink;
    }

    public string Name => "FixedBuzz";

    public bool SupportsCustomContent => false;

    public IReadOnlyList<NotificationProviderParameterDescriptor> ParameterDescriptors { get; } = new[]
    {
        new NotificationProviderParameterDescriptor("TargetRoom", "Device:Title")
    };

    public string GetDisplayName(IStringLocalizer localizer) => "Fixed Alarm Buzzer";

    public string? GetDescription(IStringLocalizer localizer) => "Triggers a fixed hardware alarm without custom text.";

    public Task SendAsync(PrinterNotificationContext context, CancellationToken cancellationToken = default)
    {
        _sink.Entries.Enqueue((Name, context, null));
        return Task.CompletedTask;
    }
}

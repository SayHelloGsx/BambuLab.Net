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

public sealed class CapturingBambuHttpLogger : ILogger<BambuCloudHttpLoggingHandler>
{
    private readonly CapturedBambuHttpLogSink _sink;
    private readonly ILogger<BambuCloudHttpLoggingHandler> _inner;

    public CapturingBambuHttpLogger(CapturedBambuHttpLogSink sink, ILoggerFactory loggerFactory)
    {
        _sink = sink;
        _inner = loggerFactory.CreateLogger<BambuCloudHttpLoggingHandler>();
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => _inner.BeginScope(state);

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        _sink.Entries.Enqueue((logLevel, formatter(state, exception)));
        _inner.Log(logLevel, eventId, state, exception, formatter);
    }
}

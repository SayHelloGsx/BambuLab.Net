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

[DependsOn(
    typeof(BambuLabPrinterApplicationModule),
    typeof(BambuLabPrinterDomainTestModule)
)]
public class BambuLabPrinterApplicationTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<BambuLabPrinterOptions>(options =>
        {
            options.EnableBackgroundWorker = false;
            options.IdleSessionTimeoutMinutes = 5;
        });

        context.Services.AddSingleton<CapturedBambuHttpLogSink>();
        context.Services.AddSingleton<CapturedPrinterNotificationSink>();
        context.Services.AddTransient<IBambuNotificationProvider, CapturingConsoleNotificationProvider>();
        context.Services.AddTransient<IBambuNotificationProvider, FixedBuzzFakeNotificationProvider>();
        context.Services.Replace(ServiceDescriptor.Singleton<IBambuCloudClientFactory, FakeBambuCloudClientFactory>());
        context.Services.Replace(ServiceDescriptor.Singleton<IBambuPrinterClientFactory, FakeBambuPrinterClientFactory>());
    }
}

public sealed class CapturedPrinterNotificationSink
{
    public ConcurrentQueue<(string ProviderName, PrinterNotificationContext Context, string? ConsoleLine)> Entries { get; } = new();

    public void Clear()
    {
        while (Entries.TryDequeue(out _))
        {
        }
    }
}

public sealed class CapturingConsoleNotificationProvider : ConsoleNotificationProvider
{
    private readonly CapturedPrinterNotificationSink _sink;
    private readonly StringWriter _writer = new();

    public CapturingConsoleNotificationProvider(CapturedPrinterNotificationSink sink)
    {
        _sink = sink;
    }

    protected override TextWriter OutputWriter => _writer;

    public override async Task SendAsync(PrinterNotificationContext context, CancellationToken cancellationToken = default)
    {
        _writer.GetStringBuilder().Clear();
        await base.SendAsync(context, cancellationToken);
        _sink.Entries.Enqueue((Name, context, _writer.ToString().Trim()));
    }
}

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

public sealed class CapturedBambuHttpLogSink
{
    public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

    public void Clear()
    {
        while (Entries.TryDequeue(out _))
        {
        }
    }
}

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

public class FakeBambuCloudClientFactory : IBambuCloudClientFactory
{
    private readonly CapturedBambuHttpLogSink _logSink;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IOptions<BambuLabPrinterOptions> _options;

    public FakeBambuCloudClientFactory(
        CapturedBambuHttpLogSink logSink,
        ILoggerFactory loggerFactory,
        IOptions<BambuLabPrinterOptions> options)
    {
        _logSink = logSink;
        _loggerFactory = loggerFactory;
        _options = options;
    }

    public BambuLabCloudRequester Create(BambuLabCloudTypeEnum cloudType)
    {
        var loggingHandler = new BambuCloudHttpLoggingHandler(
            new CapturingBambuHttpLogger(_logSink, _loggerFactory),
            _options)
        {
            InnerHandler = new FakeBambuCloudHttpHandler()
        };
        var client = new HttpClient(loggingHandler);
        return cloudType == BambuLabCloudTypeEnum.China
            ? new ChinaBambuLabCloudRequester(client)
            : new PublicBambuLabCloudRequester(client);
    }

    private sealed class FakeBambuCloudHttpHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);

            if (path.EndsWith("v1/user-service/user/sendemail/code"))
            {
                return Json("""{"message":"success"}""");
            }

            if (path.EndsWith("v1/user-service/user/login"))
            {
                if (body.Contains("challenge@bambulab.cn") && !body.Contains("\"code\""))
                {
                    return Json("""{"accessToken":"","loginType":"verifyCode"}""");
                }

                if (body.Contains("wrong-password"))
                {
                    return new HttpResponseMessage(HttpStatusCode.Unauthorized);
                }

                return Json("""{"accessToken":"fake-cloud-access-token","refreshToken":"fake-refresh-token","expiresIn":7200}""");
            }

            if (path.EndsWith("v1/design-user-service/my/preference"))
            {
                return Json("""{"uid":88001122,"name":"TestMaker"}""");
            }

            if (path.EndsWith("v1/iot-service/api/user/bind"))
            {
                return Json("""
                {
                  "message": "success",
                  "devices": [
                    {
                      "dev_id": "00M09A35018888",
                      "name": "Studio X1C",
                      "online": true,
                      "print_status": "IDLE",
                      "dev_model_name": "BL-P001",
                      "dev_product_name": "X1 Carbon",
                      "dev_access_code": "13572468",
                      "nozzle_diameter": 0.4
                    }
                  ]
                }
                """);
            }

            return Json("""{"hits":[]}""");
        }

        private static HttpResponseMessage Json(string content) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            };
    }
}

public class FakeBambuPrinterClientFactory : IBambuPrinterClientFactory
{
    public ConcurrentFakePrinter LastCreatedPrinter { get; private set; } = null!;

    public IPrinter Create(BambuPrinterOptions options)
    {
        LastCreatedPrinter = new ConcurrentFakePrinter(options);
        return LastCreatedPrinter;
    }
}

public sealed class ConcurrentFakePrinter : IPrinter
{
    private readonly BambuPrinterOptions _options;
    private PrinterStateSnapshot _state;
    public List<string> ExecutedActions { get; } = new();

    public ConcurrentFakePrinter(BambuPrinterOptions options)
    {
        _options = options;
        _state = PrinterStateSnapshot.CreateInitial(options.Serial, options.KnownModel) with
        {
            Temperatures = new TemperatureState(215.5f, 220f, null, null, 60f, 60f, 38f, null),
            PrintJob = new PrintJobState(
                GcodeStateEnum.RUNNING,
                PrintStatusEnum.PRINTING,
                55,
                40,
                110,
                200,
                100,
                "benchy.3mf",
                "Benchy",
                "task-1",
                1,
                PrintSpeedEnum.Standard,
                100,
                0.4f,
                NozzleTypeEnum.HardenedSteel,
                Array.Empty<PrintableObjectInfo>(),
                Array.Empty<int>())
        };
    }

    public event Func<PrintStatusEnum, GcodeStateEnum, Task>? OnPrintStatusChanged;
    public event Func<PrinterStateSnapshot, Task>? OnStateChanged;
    public event Func<bool, Task>? OnConnectionStateChanged;
    public event Func<bool, Task>? OnPrinterOnlineStateChanged;
    public event Func<IReadOnlyList<HmsErrorEntry>, Task>? OnHmsErrorsChanged;

    public bool IsMqttConnected { get; private set; }
    public bool IsPrinterOnline => IsMqttConnected && _state.Info.IsOnline;
    public bool SimulatePoweredOff { get; set; }
    public BambuConnectionMode ConnectionMode => _options.Mode;
    public bool CanUseLocalFtps => !string.IsNullOrWhiteSpace(_options.LanIpAddress);
    public bool CanUseLocalCamera => !string.IsNullOrWhiteSpace(_options.LanIpAddress);
    public PrinterStateSnapshot CurrentState => _state;

    public async Task SetSimulatedOnlineAsync(bool isOnline)
    {
        var now = DateTimeOffset.UtcNow;
        _state = _state with
        {
            Info = _state.Info with
            {
                IsOnline = isOnline,
                UpdatedAtUtc = now,
                LastReportAtUtc = isOnline ? now : _state.Info.LastReportAtUtc
            }
        };
        if (OnPrinterOnlineStateChanged != null)
        {
            await OnPrinterOnlineStateChanged(isOnline);
        }
        if (OnStateChanged != null)
        {
            await OnStateChanged(_state);
        }
    }

    public async Task TriggerFinishEventAsync()
    {
        if (OnPrintStatusChanged != null)
        {
            // First mark RUNNING, then FINISH
            await OnPrintStatusChanged.Invoke(PrintStatusEnum.PRINTING, GcodeStateEnum.RUNNING);
            _state = _state with { PrintJob = _state.PrintJob with { GcodeState = GcodeStateEnum.FINISH, CurrentStage = PrintStatusEnum.IDLE } };
            await OnPrintStatusChanged.Invoke(PrintStatusEnum.IDLE, GcodeStateEnum.FINISH);
        }
        if (OnStateChanged != null)
        {
            await OnStateChanged.Invoke(_state);
        }
        if (OnHmsErrorsChanged != null)
        {
            await OnHmsErrorsChanged.Invoke(Array.Empty<HmsErrorEntry>());
        }
    }

    public async Task TriggerStatusTransitionAsync(PrintStatusEnum stage, GcodeStateEnum gcodeState)
    {
        _state = _state with
        {
            PrintJob = _state.PrintJob with
            {
                CurrentStage = stage,
                GcodeState = gcodeState
            }
        };

        if (OnStateChanged != null)
        {
            await OnStateChanged.Invoke(_state);
        }

        if (OnPrintStatusChanged != null)
        {
            await OnPrintStatusChanged.Invoke(stage, gcodeState);
        }
    }

    public async Task TriggerHmsErrorsAsync(IReadOnlyList<HmsErrorEntry> errors)
    {
        _state = _state with
        {
            Health = _state.Health with
            {
                HmsErrors = errors
            }
        };

        if (OnHmsErrorsChanged != null)
        {
            await OnHmsErrorsChanged.Invoke(errors);
        }
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        IsMqttConnected = true;
        ExecutedActions.Add("Connect");
        if (!SimulatePoweredOff)
        {
            var now = DateTimeOffset.UtcNow;
            _state = _state with { Info = _state.Info with { IsOnline = true, UpdatedAtUtc = now, LastReportAtUtc = now } };
        }
        if (OnConnectionStateChanged != null) await OnConnectionStateChanged(true);
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        IsMqttConnected = false;
        _state = _state with { Info = _state.Info with { IsOnline = false, UpdatedAtUtc = DateTimeOffset.UtcNow } };
        ExecutedActions.Add("Disconnect");
        if (OnConnectionStateChanged != null) await OnConnectionStateChanged(false);
    }

    public Task<bool> WaitForPrinterReportAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        Task.FromResult(IsPrinterOnline);

    public Task<bool> RequestRefreshAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        ExecutedActions.Add("Refresh");
        return Task.FromResult(true);
    }

    public Task<int?> GetRemainingTimeAsync() => Task.FromResult(_state.PrintJob.RemainingMinutes);
    public Task<int?> GetPercentageAsync() => Task.FromResult(_state.PrintJob.ProgressPercent);
    public Task<GcodeStateEnum> GetPrinterStateAsync() => Task.FromResult(_state.PrintJob.GcodeState);
    public Task<int?> GetPrintSpeedAsync() => Task.FromResult(_state.PrintJob.SpeedMagnitudePercent);
    public Task<float> GetBedTemperature() => Task.FromResult(_state.Temperatures.BedTemp);
    public Task<float> GetNozzleTemperatureAsync() => Task.FromResult(_state.Temperatures.NozzleTemp);
    public Task<float?> GetNozzleTemperatureTargetAsync() => Task.FromResult(_state.Temperatures.NozzleTargetTemp);
    public Task<int> CurrentLayerNumAsync() => Task.FromResult(_state.PrintJob.CurrentLayer);
    public Task<int> TotalLayerNumAsync() => Task.FromResult(_state.PrintJob.TotalLayers);
    public Task<int?> GetGcodeFilePreparePercentageAsync() => Task.FromResult(_state.PrintJob.GcodeFilePreparePercent);
    public Task<float> GetNozzleDiameterAsync() => Task.FromResult(_state.PrintJob.NozzleDiameter);
    public Task<NozzleTypeEnum> GetNozzleTypeAsync() => Task.FromResult(_state.PrintJob.NozzleType);
    public Task<string?> GetFileNameAsync() => Task.FromResult(_state.PrintJob.FileName);
    public Task<LightStateEnum> GetLightStateAsync() => Task.FromResult(_state.LightsAndCamera.ChamberLight);
    public Task<PrintStatusEnum> GetCurrentStateAsync() => Task.FromResult(_state.PrintJob.CurrentStage);

    public CameraStreamDescriptor GetCameraDescriptor() =>
        new(CameraStreamType.Port6000Jpeg, CanUseLocalCamera, null, 6000);

    public Task<byte[]> CaptureCameraSnapshotAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });

    public async IAsyncEnumerable<ReadOnlyMemory<byte>> StreamCameraFramesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        yield return new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
        await Task.CompletedTask;
    }

    public Task<IReadOnlyList<FtpFileEntry>> ListFilesAsync(string remoteDirectory = "/", CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<FtpFileEntry>>(new[]
        {
            new FtpFileEntry("benchy.3mf", "/benchy.3mf", 102400, false, DateTime.UtcNow)
        });

    public Task<bool> TurnLightOnAsync(CancellationToken cancellationToken = default) => SetChamberLightAsync(true, cancellationToken);
    public Task<bool> TurnLightOffAsync(CancellationToken cancellationToken = default) => SetChamberLightAsync(false, cancellationToken);
    public Task<bool> SetChamberLightAsync(bool turnOn, CancellationToken cancellationToken = default)
    {
        ExecutedActions.Add($"Light:{turnOn}");
        return Task.FromResult(true);
    }

    public Task<bool> StartPrintAsync(string filename, int plateNumber = 1, bool useAms = true, List<int>? amsMapping = null, bool bedLeveling = true, bool flowCalibration = false, bool vibrationCalibration = false, bool timelapse = false, CancellationToken cancellationToken = default)
    {
        ExecutedActions.Add($"StartPrint:{filename}:Plate{plateNumber}");
        return Task.FromResult(true);
    }

    public Task<bool> StartGcodeFilePrintAsync(string gcodeFilePath, CancellationToken cancellationToken = default)
    {
        ExecutedActions.Add($"StartGcode:{gcodeFilePath}");
        return Task.FromResult(true);
    }

    public Task<bool> PausePrintAsync(CancellationToken cancellationToken = default) { ExecutedActions.Add("Pause"); return Task.FromResult(true); }
    public Task<bool> ResumePrintAsync(CancellationToken cancellationToken = default) { ExecutedActions.Add("Resume"); return Task.FromResult(true); }
    public Task<bool> StopPrintAsync(CancellationToken cancellationToken = default) { ExecutedActions.Add("Stop"); return Task.FromResult(true); }
    public Task<bool> SkipObjectsAsync(IEnumerable<int> objectIds, CancellationToken cancellationToken = default)
    {
        ExecutedActions.Add("Skip:" + string.Join(",", objectIds));
        return Task.FromResult(true);
    }

    public Task<bool> SetBedTemperatureAsync(int temperature, CancellationToken cancellationToken = default) { ExecutedActions.Add($"BedTemp:{temperature}"); return Task.FromResult(true); }
    public Task<bool> SetNozzleTemperatureAsync(int temperature, CancellationToken cancellationToken = default) { ExecutedActions.Add($"NozzleTemp:{temperature}"); return Task.FromResult(true); }
    public Task<bool> SetChamberTemperatureAsync(int temperature, CancellationToken cancellationToken = default) { ExecutedActions.Add($"ChamberTemp:{temperature}"); return Task.FromResult(true); }
    public Task<bool> SetFanSpeedAsync(FanType fanType, int percent, CancellationToken cancellationToken = default) { ExecutedActions.Add($"Fan:{fanType}:{percent}"); return Task.FromResult(true); }
    public Task<bool> SetPrintSpeedAsync(PrintSpeedEnum speedLevel, CancellationToken cancellationToken = default) { ExecutedActions.Add($"Speed:{speedLevel}"); return Task.FromResult(true); }
    public Task<bool> HomePrinterAsync(CancellationToken cancellationToken = default) { ExecutedActions.Add("Home"); return Task.FromResult(true); }
    public Task<bool> MoveAxisAsync(AxisType axis, float deltaMillimeters, int feedrateMmPerMin = 3000, CancellationToken cancellationToken = default) { ExecutedActions.Add($"Move:{axis}:{deltaMillimeters}"); return Task.FromResult(true); }
    public Task<bool> CalibrateAsync(bool bedLeveling = true, bool vibrationCompensation = true, bool motorNoiseCancellation = true, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> SetFilamentTrayAsync(int amsId, int trayId, FilamentEnum filamentMaterial, string hexColorRgb, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> LoadFilamentSpoolAsync(int targetTray = 254, int targetTemp = 215, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> UnloadFilamentSpoolAsync(int targetTemp = 215, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> ResumeFilamentActionAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> SendGcodeAsync(string gcodeLines, CancellationToken cancellationToken = default) { ExecutedActions.Add($"Gcode:{gcodeLines.Trim()}"); return Task.FromResult(true); }

    public Task<string> UploadFileAsync(Stream fileStream, string remotePath = "ftp_upload.gcode", Action<double>? progressCallback = null, CancellationToken cancellationToken = default) => Task.FromResult(remotePath);
    public Task<byte[]> DownloadFileBytesAsync(string remotePath, CancellationToken cancellationToken = default) => Task.FromResult(new byte[] { 1, 2, 3 });
    public Task DownloadFileToStreamAsync(string remotePath, Stream destination, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<string> DeleteFileAsync(string filePath, CancellationToken cancellationToken = default) => Task.FromResult(filePath);

    public ValueTask DisposeAsync()
    {
        IsMqttConnected = false;
        return ValueTask.CompletedTask;
    }
}

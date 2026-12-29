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

public sealed class ConcurrentFakePrinter : IPrinter
{
    private readonly BambuPrinterOptions _options;
    private PrinterStateSnapshot _state;
    public List<string> ExecutedActions { get; } = new();

    public ConcurrentFakePrinter(BambuPrinterOptions options)
    {
        _options = options;
        var initial = PrinterStateSnapshot.CreateInitial(options.Serial, options.KnownModel);
        var isDual = initial.Info.Capabilities.SupportsDualExtruder;
        _state = initial with
        {
            Temperatures = new TemperatureState(
                215.5f,
                220f,
                isDual ? 240.5f : null,
                isDual ? 245f : null,
                60f,
                60f,
                38f,
                null,
                isDual ? 1 : null),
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
                Array.Empty<int>(),
                isDual ? 0.2f : null,
                isDual ? NozzleTypeEnum.StainlessSteel : null)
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

    public async Task TriggerProgressUpdateAsync(
        int? progressPercent,
        GcodeStateEnum gcodeState = GcodeStateEnum.RUNNING,
        PrintStatusEnum stage = PrintStatusEnum.PRINTING,
        string? fileName = null,
        string? subtaskName = null,
        string? taskId = null)
    {
        var prevState = _state.PrintJob.GcodeState;
        var prevStage = _state.PrintJob.CurrentStage;

        _state = _state with
        {
            PrintJob = _state.PrintJob with
            {
                ProgressPercent = progressPercent,
                GcodeState = gcodeState,
                CurrentStage = stage,
                FileName = fileName ?? _state.PrintJob.FileName,
                SubtaskName = subtaskName ?? _state.PrintJob.SubtaskName,
                TaskId = taskId ?? _state.PrintJob.TaskId
            }
        };

        if (OnStateChanged != null)
        {
            await OnStateChanged.Invoke(_state);
        }

        if ((prevState != gcodeState || prevStage != stage) && OnPrintStatusChanged != null)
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
    public Task<float?> GetSecondaryNozzleTemperatureAsync() => Task.FromResult(_state.Temperatures.SecondaryNozzleTemp);
    public Task<float?> GetSecondaryNozzleTemperatureTargetAsync() => Task.FromResult(_state.Temperatures.SecondaryNozzleTargetTemp);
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
    public Task<bool> SetNozzleTemperatureAsync(int temperature, int? extruderIndex, CancellationToken cancellationToken = default)
    {
        ExecutedActions.Add(extruderIndex.HasValue ? $"NozzleTemp:T{extruderIndex.Value}:{temperature}" : $"NozzleTemp:{temperature}");
        return Task.FromResult(true);
    }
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

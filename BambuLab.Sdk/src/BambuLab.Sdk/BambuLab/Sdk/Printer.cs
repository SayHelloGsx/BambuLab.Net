using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Camera;
using BambuLab.Sdk.Exceptions;
using BambuLab.Sdk.Ftp;
using BambuLab.Sdk.Models;
using BambuLab.Sdk.Mqtt;

namespace BambuLab.Sdk;

public class Printer : IPrinter
{
    private string _lastHmsSignature = string.Empty;

    protected virtual BambuPrinterOptions Options { get; }
    protected virtual BambuLabMqttClient BambuLabMqttClient { get; }
    protected virtual BambuLabFtpClient? BambuLabFtpClient { get; }
    protected virtual BambuPort6000CameraClient? Port6000CameraClient { get; }

    protected virtual PrintStatusEnum LastPrintStatus { get; set; } = PrintStatusEnum.UNKNOWN;
    protected virtual GcodeStateEnum LastGcodeState { get; set; } = GcodeStateEnum.UNKNOWN;

    public event Func<PrintStatusEnum, GcodeStateEnum, Task>? OnPrintStatusChanged;
    public event Func<PrinterStateSnapshot, Task>? OnStateChanged;
    public event Func<bool, Task>? OnConnectionStateChanged;
    public event Func<bool, Task>? OnPrinterOnlineStateChanged;
    public event Func<IReadOnlyList<HmsErrorEntry>, Task>? OnHmsErrorsChanged;

    public bool IsMqttConnected => BambuLabMqttClient.IsConnected;
    public bool IsPrinterOnline => BambuLabMqttClient.IsPrinterOnline;
    public BambuConnectionMode ConnectionMode => Options.Mode;
    public bool CanUseLocalFtps => BambuLabFtpClient != null;
    public bool CanUseLocalCamera => !string.IsNullOrWhiteSpace(Options.LanIpAddress) && !string.IsNullOrWhiteSpace(Options.LanAccessCode);
    public PrinterStateSnapshot CurrentState => BambuLabMqttClient.CurrentSnapshot;

    public Printer(BambuPrinterOptions options)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));

        BambuLabMqttClient = new BambuLabMqttClient(
            options.MqttHost,
            options.MqttAccessSecret,
            options.Serial,
            options.MqttUserName,
            options.MqttPort,
            options.TimeoutSeconds,
            options.AutoReconnect,
            options.KnownModel,
            options.Logger,
            options.WatchdogOfflineTimeoutSeconds);

        BambuLabMqttClient.OnStateSnapshotUpdatedAsync += HandleSnapshotUpdatedAsync;
        BambuLabMqttClient.OnConnectionStateChangedAsync += HandleConnectionChangedAsync;
        BambuLabMqttClient.OnPrinterOnlineStateChangedAsync += HandlePrinterOnlineStateChangedAsync;

        if (!string.IsNullOrWhiteSpace(options.LanIpAddress) && !string.IsNullOrWhiteSpace(options.LanAccessCode))
        {
            BambuLabFtpClient = new BambuLabFtpClient(options.LanIpAddress!, options.LanAccessCode!, "bblp", options.FtpPort);
            Port6000CameraClient = new BambuPort6000CameraClient(options.LanIpAddress!, options.LanAccessCode!, "bblp", options.CameraPort);
        }
    }

    public virtual Task ConnectAsync(CancellationToken cancellationToken = default)
        => BambuLabMqttClient.ConnectAsync(cancellationToken);

    public virtual Task DisconnectAsync(CancellationToken cancellationToken = default)
        => BambuLabMqttClient.DisconnectAsync(cancellationToken);

    public virtual Task<bool> WaitForPrinterReportAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
        => BambuLabMqttClient.WaitForFirstReportAsync(timeout, cancellationToken);

    public virtual Task<bool> RequestRefreshAsync(bool force = false, CancellationToken cancellationToken = default)
        => BambuLabMqttClient.RequestFullRefreshAsync(force, cancellationToken);

    #region State Readers (Zero-Roundtrip In-Memory Snapshot Reads)

    public virtual Task<int?> GetRemainingTimeAsync() => Task.FromResult(CurrentState.PrintJob.RemainingMinutes);
    public virtual Task<int?> GetPercentageAsync() => Task.FromResult(CurrentState.PrintJob.ProgressPercent);
    public virtual Task<GcodeStateEnum> GetPrinterStateAsync() => Task.FromResult(CurrentState.PrintJob.GcodeState);
    public virtual Task<int?> GetPrintSpeedAsync() => Task.FromResult(CurrentState.PrintJob.SpeedMagnitudePercent);
    public virtual Task<float> GetBedTemperature() => Task.FromResult(CurrentState.Temperatures.BedTemp);
    public virtual Task<float> GetNozzleTemperatureAsync() => Task.FromResult(CurrentState.Temperatures.NozzleTemp);
    public virtual Task<float?> GetNozzleTemperatureTargetAsync() => Task.FromResult(CurrentState.Temperatures.NozzleTargetTemp);
    public virtual Task<float?> GetSecondaryNozzleTemperatureAsync() => Task.FromResult(CurrentState.Temperatures.SecondaryNozzleTemp);
    public virtual Task<float?> GetSecondaryNozzleTemperatureTargetAsync() => Task.FromResult(CurrentState.Temperatures.SecondaryNozzleTargetTemp);
    public virtual Task<int> CurrentLayerNumAsync() => Task.FromResult(CurrentState.PrintJob.CurrentLayer);
    public virtual Task<int> TotalLayerNumAsync() => Task.FromResult(CurrentState.PrintJob.TotalLayers);
    public virtual Task<int?> GetGcodeFilePreparePercentageAsync() => Task.FromResult(CurrentState.PrintJob.GcodeFilePreparePercent);
    public virtual Task<float> GetNozzleDiameterAsync() => Task.FromResult(CurrentState.PrintJob.NozzleDiameter);
    public virtual Task<NozzleTypeEnum> GetNozzleTypeAsync() => Task.FromResult(CurrentState.PrintJob.NozzleType);
    public virtual Task<string?> GetFileNameAsync() => Task.FromResult(CurrentState.PrintJob.FileName);
    public virtual Task<LightStateEnum> GetLightStateAsync() => Task.FromResult(CurrentState.LightsAndCamera.ChamberLight);
    public virtual Task<PrintStatusEnum> GetCurrentStateAsync() => Task.FromResult(CurrentState.PrintJob.CurrentStage);

    #endregion

    #region Controls & Commands

    private void EnsureWriteControlAllowed()
    {
        if (CurrentState.Health.MqttSignatureRequired)
        {
            throw new BambuLabMQTTException(
                ErrorCodes.MQTTClient.CommandRejectedByAuthorizationControl,
                "Printer firmware requires signed MQTT commands (Authorization Control enabled). Only lighting and telemetry reading are allowed unless LAN Developer Mode is enabled on the printer.");
        }
    }

    public virtual Task<bool> TurnLightOnAsync(CancellationToken cancellationToken = default)
        => SetChamberLightAsync(true, cancellationToken);

    public virtual Task<bool> TurnLightOffAsync(CancellationToken cancellationToken = default)
        => SetChamberLightAsync(false, cancellationToken);

    public virtual async Task<bool> SetChamberLightAsync(bool turnOn, CancellationToken cancellationToken = default)
    {
        var primarySent = await BambuLabMqttClient.PublishCommandAsync(Commands.BuildChamberLight(turnOn, 0, "chamber_light"), cancellationToken);
        if (CurrentState.Info.Capabilities.SupportsSecondaryChamberLight)
        {
            await BambuLabMqttClient.PublishCommandAsync(Commands.BuildChamberLight(turnOn, 0, "chamber_light2"), cancellationToken);
        }
        return primarySent;
    }

    public virtual Task<bool> StartPrintAsync(
        string filename,
        int plateNumber = 1,
        bool useAms = true,
        List<int>? amsMapping = null,
        bool bedLeveling = true,
        bool flowCalibration = false,
        bool vibrationCalibration = false,
        bool timelapse = false,
        CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        var payload = Commands.BuildStartProjectFile(
            filename,
            plateNumber,
            useAms,
            amsMapping,
            bedLeveling,
            flowCalibration,
            vibrationCalibration,
            layerInspect: false,
            timelapse: timelapse,
            model: CurrentState.Info.Model,
            sequenceId: 0);

        return BambuLabMqttClient.PublishCommandAsync(payload, cancellationToken);
    }

    public virtual Task<bool> StartGcodeFilePrintAsync(string gcodeFilePath, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(Commands.BuildStartGcodeFile(gcodeFilePath, 0), cancellationToken);
    }

    public virtual Task<bool> PausePrintAsync(CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        if (CurrentState.PrintJob.GcodeState == GcodeStateEnum.PAUSE)
        {
            return Task.FromResult(true);
        }

        return BambuLabMqttClient.PublishCommandAsync(Commands.BuildPrintAction("pause", 0), cancellationToken);
    }

    public virtual Task<bool> ResumePrintAsync(CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        if (CurrentState.PrintJob.GcodeState == GcodeStateEnum.RUNNING)
        {
            return Task.FromResult(true);
        }

        return BambuLabMqttClient.PublishCommandAsync(Commands.BuildPrintAction("resume", 0), cancellationToken);
    }

    public virtual Task<bool> StopPrintAsync(CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(Commands.BuildPrintAction("stop", 0), cancellationToken);
    }

    public virtual Task<bool> SkipObjectsAsync(IEnumerable<int> objectIds, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(Commands.BuildSkipObjects(objectIds, 0), cancellationToken);
    }

    public virtual Task<bool> SetBedTemperatureAsync(int temperature, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        var clamped = Math.Clamp(temperature, 0, 125);
        return BambuLabMqttClient.SendGcodeLineAsync($"M140 S{clamped}\n", cancellationToken);
    }

    public virtual Task<bool> SetNozzleTemperatureAsync(int temperature, CancellationToken cancellationToken = default)
        => SetNozzleTemperatureAsync(temperature, extruderIndex: null, cancellationToken);

    public virtual Task<bool> SetNozzleTemperatureAsync(int temperature, int? extruderIndex, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        var clamped = Math.Clamp(temperature, 0, 350);
        if (extruderIndex is 0 or 1 && CurrentState.Info.Capabilities.SupportsDualExtruder)
        {
            return BambuLabMqttClient.SendGcodeLineAsync($"M104 T{extruderIndex.Value} S{clamped}\n", cancellationToken);
        }

        return BambuLabMqttClient.SendGcodeLineAsync($"M104 S{clamped}\n", cancellationToken);
    }

    public virtual Task<bool> SetChamberTemperatureAsync(int temperature, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        var clamped = Math.Clamp(temperature, 0, 70);
        var model = CurrentState.Info.Model;
        string gcode;
        if (model == PrinterModel.X1E)
        {
            gcode = $"M141 S{clamped}\n";
        }
        else if (clamped > 40)
        {
            gcode = $"M145 P1\nM141 S{clamped}\n";
        }
        else
        {
            gcode = $"M141 S{clamped}\nM145 P0\n";
        }
        return BambuLabMqttClient.SendGcodeLineAsync(gcode, cancellationToken);
    }

    public virtual Task<bool> SetFanSpeedAsync(FanType fanType, int percent, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        var clamped = Math.Clamp(percent, 0, 100);
        var roundedPct = (int)Math.Round(clamped / 10.0) * 10;
        var pwm = (int)Math.Ceiling(255.0 * roundedPct / 100.0);
        var fanIndex = (int)fanType;
        return BambuLabMqttClient.SendGcodeLineAsync($"M106 P{fanIndex} S{pwm}\n", cancellationToken);
    }

    public virtual Task<bool> SetPrintSpeedAsync(PrintSpeedEnum speedLevel, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(Commands.BuildPrintSpeed(speedLevel, 0), cancellationToken);
    }

    public virtual Task<bool> HomePrinterAsync(CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.SendGcodeLineAsync("G28\n", cancellationToken);
    }

    public virtual Task<bool> MoveAxisAsync(AxisType axis, float deltaMillimeters, int feedrateMmPerMin = 3000, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        var effectiveSpeed = axis == AxisType.Z && feedrateMmPerMin == 3000 ? 900 : feedrateMmPerMin;
        var gcode = Commands.BuildMoveAxisGcode(axis, deltaMillimeters, CurrentState.Info.Model, effectiveSpeed);
        return BambuLabMqttClient.SendGcodeLineAsync(gcode, cancellationToken);
    }

    public virtual Task<bool> CalibrateAsync(
        bool bedLeveling = true,
        bool vibrationCompensation = true,
        bool motorNoiseCancellation = true,
        CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(
            Commands.BuildCalibration(bedLeveling, vibrationCompensation, motorNoiseCancellation, 0),
            cancellationToken);
    }

    public virtual Task<bool> SetFilamentTrayAsync(
        int amsId,
        int trayId,
        FilamentEnum filamentMaterial,
        string hexColorRgb,
        CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        var info = filamentMaterial.GetAttribute<FilamentInfoAttribute>()
                   ?? new FilamentInfoAttribute("GFL99", 190, 240, "PLA");

        var payload = Commands.BuildAmsFilamentSetting(
            amsId,
            trayId,
            info.TrayInfoIdx,
            info.TrayType,
            hexColorRgb,
            info.NozzleTempMin,
            info.NozzleTempMax,
            0);

        return BambuLabMqttClient.PublishCommandAsync(payload, cancellationToken);
    }

    public virtual Task<bool> LoadFilamentSpoolAsync(int targetTray = 254, int targetTemp = 215, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(
            Commands.BuildChangeFilament(targetTray, 0, targetTemp, 0),
            cancellationToken);
    }

    public virtual Task<bool> UnloadFilamentSpoolAsync(int targetTemp = 215, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(
            Commands.BuildChangeFilament(255, 0, 0, 0),
            cancellationToken);
    }

    public virtual Task<bool> ResumeFilamentActionAsync(CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.PublishCommandAsync(Commands.BuildAmsControl("resume", 0), cancellationToken);
    }

    public virtual Task<bool> SendGcodeAsync(string gcodeLines, CancellationToken cancellationToken = default)
    {
        EnsureWriteControlAllowed();
        return BambuLabMqttClient.SendGcodeLineAsync(gcodeLines.EndsWith('\n') ? gcodeLines : gcodeLines + "\n", cancellationToken);
    }

    #endregion

    #region FTPS & Camera

    public virtual Task<IReadOnlyList<FtpFileEntry>> ListFilesAsync(string remoteDirectory = "/", CancellationToken cancellationToken = default)
    {
        EnsureLocalFtpConfigured();
        return BambuLabFtpClient!.ListFilesAsync(remoteDirectory, cancellationToken);
    }

    public virtual Task<string> UploadFileAsync(
        Stream fileStream,
        string remotePath = "ftp_upload.gcode",
        Action<double>? progressCallback = null,
        CancellationToken cancellationToken = default)
    {
        EnsureLocalFtpConfigured();
        return BambuLabFtpClient!.UploadFileAsync(fileStream, remotePath, progressCallback, cancellationToken);
    }

    public virtual Task<byte[]> DownloadFileBytesAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        EnsureLocalFtpConfigured();
        return BambuLabFtpClient!.DownloadBytesAsync(remotePath, cancellationToken);
    }

    public virtual Task DownloadFileToStreamAsync(string remotePath, Stream destination, CancellationToken cancellationToken = default)
    {
        EnsureLocalFtpConfigured();
        return BambuLabFtpClient!.DownloadToStreamAsync(remotePath, destination, cancellationToken);
    }

    public virtual Task<string> DeleteFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        EnsureLocalFtpConfigured();
        return BambuLabFtpClient!.DeleteFileAsync(filePath, cancellationToken);
    }

    public virtual CameraStreamDescriptor GetCameraDescriptor()
    {
        var caps = CurrentState.Info.Capabilities;
        var hasLan = !string.IsNullOrWhiteSpace(Options.LanIpAddress) && !string.IsNullOrWhiteSpace(Options.LanAccessCode);

        if (caps.CameraType == CameraStreamType.Rtsps)
        {
            var reportedRtsp = CurrentState.LightsAndCamera.RtspUrl;
            if (!string.IsNullOrWhiteSpace(reportedRtsp))
            {
                return new CameraStreamDescriptor(CameraStreamType.Rtsps, true, reportedRtsp, 322);
            }

            if (hasLan)
            {
                var url = $"rtsps://bblp:{Uri.EscapeDataString(Options.LanAccessCode!)}@{Options.LanIpAddress}:322/streaming/live/1";
                return new CameraStreamDescriptor(CameraStreamType.Rtsps, true, url, 322);
            }

            return new CameraStreamDescriptor(CameraStreamType.Rtsps, false);
        }

        return new CameraStreamDescriptor(CameraStreamType.Port6000Jpeg, hasLan, null, Options.CameraPort);
    }

    public virtual Task<byte[]> CaptureCameraSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var descriptor = GetCameraDescriptor();
        if (descriptor.StreamType != CameraStreamType.Port6000Jpeg)
        {
            throw new BambuLabCameraException(
                ErrorCodes.Camera.UnsupportedStreamType,
                $"Model {CurrentState.Info.Model} uses RTSPS streaming ({descriptor.RtspsUrl ?? "port 322"}) rather than Port 6000 JPEG frames.");
        }

        if (Port6000CameraClient == null)
        {
            throw new BambuLabCameraException(
                ErrorCodes.Camera.LanConfigurationRequired,
                "LAN IP address and LAN access code are required to capture camera snapshots.");
        }

        return Port6000CameraClient.CaptureSnapshotAsync(cancellationToken);
    }

    public virtual IAsyncEnumerable<ReadOnlyMemory<byte>> StreamCameraFramesAsync(CancellationToken cancellationToken = default)
    {
        if (Port6000CameraClient == null)
        {
            throw new BambuLabCameraException(
                ErrorCodes.Camera.LanConfigurationRequired,
                "LAN IP address and LAN access code are required to stream Port 6000 camera frames.");
        }

        return Port6000CameraClient.ReadFramesAsync(cancellationToken);
    }

    private void EnsureLocalFtpConfigured()
    {
        if (BambuLabFtpClient == null)
        {
            throw new BambuLabFtpException(
                ErrorCodes.Ftp.LanConfigurationRequired,
                "FTPS requires LAN IP address and LAN access code (configure Lan or Hybrid mode).");
        }
    }

    #endregion

    protected virtual async Task HandleSnapshotUpdatedAsync(PrinterStateSnapshot snapshot)
    {
        if (OnStateChanged != null)
        {
            await OnStateChanged.Invoke(snapshot);
        }

        var currentStatus = snapshot.PrintJob.CurrentStage;
        var currentGcode = snapshot.PrintJob.GcodeState;

        if (LastPrintStatus != currentStatus || LastGcodeState != currentGcode)
        {
            LastPrintStatus = currentStatus;
            LastGcodeState = currentGcode;
            if (OnPrintStatusChanged != null)
            {
                await OnPrintStatusChanged.Invoke(currentStatus, currentGcode);
            }
        }

        var hmsSig = snapshot.Health.HmsErrors.Count == 0
            ? string.Empty
            : string.Join(",", snapshot.Health.HmsErrors.Select(h => h.FormattedCode));

        if (!string.Equals(_lastHmsSignature, hmsSig, StringComparison.Ordinal))
        {
            _lastHmsSignature = hmsSig;
            if (OnHmsErrorsChanged != null)
            {
                await OnHmsErrorsChanged.Invoke(snapshot.Health.HmsErrors);
            }
        }
    }

    protected virtual async Task HandleConnectionChangedAsync(bool connected)
    {
        if (OnConnectionStateChanged != null)
        {
            await OnConnectionStateChanged.Invoke(connected);
        }
    }

    protected virtual async Task HandlePrinterOnlineStateChangedAsync(bool isOnline)
    {
        if (OnPrinterOnlineStateChanged != null)
        {
            await OnPrinterOnlineStateChanged.Invoke(isOnline);
        }
    }

    public virtual async ValueTask DisposeAsync()
    {
        await BambuLabMqttClient.DisposeAsync();
        if (BambuLabFtpClient != null)
        {
            await BambuLabFtpClient.DisposeAsync();
        }
    }
}

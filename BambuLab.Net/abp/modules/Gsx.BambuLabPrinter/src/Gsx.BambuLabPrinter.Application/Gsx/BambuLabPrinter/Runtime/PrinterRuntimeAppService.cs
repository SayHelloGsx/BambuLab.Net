using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Exceptions;
using BambuLab.Sdk.Http;
using BambuLab.Sdk.Packaging;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Permissions;
using Gsx.BambuLabPrinter.Security;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

[Authorize(BambuLabPrinterPermissions.Devices.Default)]
[RemoteService(false)]
public class PrinterRuntimeAppService : BambuLabPrinterAppServiceBase, IPrinterRuntimeAppService
{
    protected IDeviceRepository DeviceRepository { get; }
    protected IBambuLabAccountRepository AccountRepository { get; }
    protected IBambuCredentialProtector CredentialProtector { get; }
    protected BambuResourceAccessChecker AccessChecker { get; }
    protected IPrinterSessionManager SessionManager { get; }
    protected IBambuCloudClientFactory CloudClientFactory { get; }

    public PrinterRuntimeAppService(
        IDeviceRepository deviceRepository,
        IBambuLabAccountRepository accountRepository,
        IBambuCredentialProtector credentialProtector,
        BambuResourceAccessChecker accessChecker,
        IPrinterSessionManager sessionManager,
        IBambuCloudClientFactory cloudClientFactory)
    {
        DeviceRepository = deviceRepository;
        AccountRepository = accountRepository;
        CredentialProtector = credentialProtector;
        AccessChecker = accessChecker;
        SessionManager = sessionManager;
        CloudClientFactory = cloudClientFactory;
    }

    public virtual async Task<PrinterTelemetryDto> GetTelemetryAsync(Guid deviceId, bool connectIfIdle = false)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await GetAuthorizedDeviceAsync(deviceId);
        return await SessionManager.GetLatestTelemetryAsync(device, connectIfIdle, ct);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task<PrinterTelemetryDto> ConnectAsync(Guid deviceId)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await GetAuthorizedDeviceAsync(deviceId);
        var printer = await SessionManager.GetOrConnectAsync(device, ct);
        await printer.WaitForPrinterReportAsync(TimeSpan.FromMilliseconds(1500), ct);
        return await SessionManager.GetLatestTelemetryAsync(device, connectIfIdle: false, ct);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task DisconnectAsync(Guid deviceId)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await GetAuthorizedDeviceAsync(deviceId);
        await SessionManager.DisconnectDeviceAsync(device.TenantId, device.Id, ct);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task<PrinterTelemetryDto> RefreshTelemetryAsync(Guid deviceId)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await GetAuthorizedDeviceAsync(deviceId);
        var printer = await SessionManager.GetOrConnectAsync(device, ct);
        await printer.RequestRefreshAsync(force: true, ct);
        await printer.WaitForPrinterReportAsync(TimeSpan.FromMilliseconds(1200), ct);
        return await SessionManager.GetLatestTelemetryAsync(device, connectIfIdle: false, ct);
    }

    public virtual async Task<List<CloudTaskItemDto>> GetCloudTasksAsync(Guid deviceId)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await GetAuthorizedDeviceAsync(deviceId);
        if (!device.AccountId.HasValue)
        {
            return new List<CloudTaskItemDto>();
        }

        var account = await AccountRepository.GetAsync(device.AccountId.Value, cancellationToken: ct);
        var accessToken = CredentialProtector.Decrypt(account.EncryptedAccessToken);
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return new List<CloudTaskItemDto>();
        }

        using var cloud = CloudClientFactory.Create(account.CloudType);
        await cloud.TryLoginAsync(new AccessTokenData
        {
            AccessToken = accessToken!,
            RefreshToken = CredentialProtector.Decrypt(account.EncryptedRefreshToken) ?? string.Empty,
            MqttUserName = account.UserName,
            ExpiresAtUtc = account.TokenExpiresAtUtc.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(account.TokenExpiresAtUtc.Value, DateTimeKind.Utc))
                : null
        });

        var tasks = await cloud.GetPrintTasksAsync(device.Serial, limit: 15, ct);
        return tasks.Select(t => new CloudTaskItemDto
        {
            Id = t.Id,
            Title = string.IsNullOrWhiteSpace(t.Title) ? t.DesignTitle : t.Title,
            CoverUrl = t.CoverUrl,
            Status = t.Status,
            WeightGrams = t.WeightGrams,
            CostTimeSeconds = t.CostTimeSeconds,
            StartTime = t.StartTime,
            EndTime = t.EndTime
        }).ToList();
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task SetChamberLightAsync(Guid deviceId, SetChamberLightInput input)
    {
        var printer = await GetConnectedPrinterForControlAsync(deviceId);
        await printer.SetChamberLightAsync(input.TurnOn, CancellationTokenProvider.Token);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task StartPrintAsync(Guid deviceId, StartPrintJobInput input)
    {
        var ct = CancellationTokenProvider.Token;
        await ExecuteSignedControlAsync(deviceId, async printer =>
        {
            if (input.FileName.EndsWith(".gcode", StringComparison.OrdinalIgnoreCase))
            {
                await printer.StartGcodeFilePrintAsync(input.FileName, ct);
                return;
            }

            await printer.StartPrintAsync(
                input.FileName,
                input.PlateNumber,
                input.UseAms,
                input.AmsMapping,
                input.BedLeveling,
                input.FlowCalibration,
                input.VibrationCalibration,
                input.Timelapse,
                ct);
        });
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task PausePrintAsync(Guid deviceId)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.PausePrintAsync(CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task ResumePrintAsync(Guid deviceId)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.ResumePrintAsync(CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task StopPrintAsync(Guid deviceId)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.StopPrintAsync(CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task SkipObjectsAsync(Guid deviceId, SkipObjectsInput input)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.SkipObjectsAsync(input.ObjectIds, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task SetPrintSpeedAsync(Guid deviceId, SetPrintSpeedInput input)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.SetPrintSpeedAsync((PrintSpeedEnum)input.SpeedLevel, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task SetTemperatureAsync(Guid deviceId, SetTemperatureInput input)
    {
        var ct = CancellationTokenProvider.Token;
        await ExecuteSignedControlAsync(deviceId, async printer =>
        {
            switch (input.Target.Trim().ToLowerInvariant())
            {
                case "nozzle":
                    await printer.SetNozzleTemperatureAsync(input.Temperature, ct);
                    break;
                case "rightnozzle":
                case "nozzle0":
                    await printer.SetNozzleTemperatureAsync(input.Temperature, extruderIndex: 0, ct);
                    break;
                case "leftnozzle":
                case "nozzle1":
                    await printer.SetNozzleTemperatureAsync(input.Temperature, extruderIndex: 1, ct);
                    break;
                case "chamber":
                    await printer.SetChamberTemperatureAsync(input.Temperature, ct);
                    break;
                default:
                    await printer.SetBedTemperatureAsync(input.Temperature, ct);
                    break;
            }
        });
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task SetFanSpeedAsync(Guid deviceId, SetFanSpeedInput input)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.SetFanSpeedAsync((FanType)input.FanType, input.Percent, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task HomeAxesAsync(Guid deviceId)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.HomePrinterAsync(CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task MoveAxisAsync(Guid deviceId, MoveAxisInput input)
    {
        var axis = input.Axis.Trim().ToUpperInvariant() switch
        {
            "X" => AxisType.X,
            "Y" => AxisType.Y,
            _ => AxisType.Z
        };
        await ExecuteSignedControlAsync(deviceId, printer => printer.MoveAxisAsync(axis, input.DeltaMillimeters, input.FeedrateMmPerMin, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task SetFilamentTrayAsync(Guid deviceId, SetFilamentTrayInput input)
    {
        var material = Enum.TryParse<FilamentEnum>(input.FilamentCode, true, out var parsed)
            ? parsed
            : FilamentEnum.PLA;

        await ExecuteSignedControlAsync(deviceId, printer => printer.SetFilamentTrayAsync(input.AmsId, input.TrayId, material, input.ColorHex, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task LoadFilamentAsync(Guid deviceId, int targetTray = 254, int targetTemp = 215)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.LoadFilamentSpoolAsync(targetTray, targetTemp, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task UnloadFilamentAsync(Guid deviceId, int targetTemp = 215)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.UnloadFilamentSpoolAsync(targetTemp, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task ResumeFilamentActionAsync(Guid deviceId)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.ResumeFilamentActionAsync(CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Control)]
    public virtual async Task SendGcodeAsync(Guid deviceId, SendGcodeInput input)
    {
        await ExecuteSignedControlAsync(deviceId, printer => printer.SendGcodeAsync(input.Gcode, CancellationTokenProvider.Token));
    }

    [Authorize(BambuLabPrinterPermissions.Devices.ManageFiles)]
    public virtual async Task<List<FtpFileItemDto>> GetFtpFilesAsync(Guid deviceId, string directory = "/")
    {
        var ct = CancellationTokenProvider.Token;
        var printer = await GetConnectedPrinterForLocalIoAsync(deviceId);
        var files = await printer.ListFilesAsync(string.IsNullOrWhiteSpace(directory) ? "/" : directory, ct);

        return files
            .OrderByDescending(f => f.IsDirectory)
            .ThenByDescending(f => f.ModifiedTimeUtc)
            .Select(f => new FtpFileItemDto
            {
                Name = f.Name,
                FullPath = f.FullPath,
                SizeBytes = f.SizeBytes,
                IsDirectory = f.IsDirectory,
                ModifiedTimeUtc = f.ModifiedTimeUtc
            }).ToList();
    }

    [Authorize(BambuLabPrinterPermissions.Devices.ManageFiles)]
    public virtual async Task<string> UploadFtpFileAsync(Guid deviceId, IRemoteStreamContent file, string? targetPath = null)
    {
        Check.NotNull(file, nameof(file));
        var ct = CancellationTokenProvider.Token;
        var printer = await GetConnectedPrinterForLocalIoAsync(deviceId);

        var remotePath = string.IsNullOrWhiteSpace(targetPath)
            ? "/" + Path.GetFileName(string.IsNullOrWhiteSpace(file.FileName) ? "upload.3mf" : file.FileName)
            : targetPath!;

        await using var stream = file.GetStream();
        return await printer.UploadFileAsync(stream, remotePath, null, ct);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.ManageFiles)]
    public virtual async Task<IRemoteStreamContent> DownloadFtpFileAsync(Guid deviceId, string filePath)
    {
        var ct = CancellationTokenProvider.Token;
        var printer = await GetConnectedPrinterForLocalIoAsync(deviceId);
        var bytes = await printer.DownloadFileBytesAsync(filePath, ct);
        var fileName = Path.GetFileName(filePath);
        return new RemoteStreamContent(new MemoryStream(bytes), fileName, "application/octet-stream");
    }

    [Authorize(BambuLabPrinterPermissions.Devices.ManageFiles)]
    public virtual async Task DeleteFtpFileAsync(Guid deviceId, string filePath)
    {
        var ct = CancellationTokenProvider.Token;
        var printer = await GetConnectedPrinterForLocalIoAsync(deviceId);
        await printer.DeleteFileAsync(filePath, ct);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.ManageFiles)]
    public virtual async Task<List<ThreeMfPlateSummaryDto>> InspectRemoteThreeMfAsync(Guid deviceId, string filePath)
    {
        var ct = CancellationTokenProvider.Token;
        var printer = await GetConnectedPrinterForLocalIoAsync(deviceId);
        var bytes = await printer.DownloadFileBytesAsync(filePath, ct);

        using var ms = new MemoryStream(bytes);
        var summary = await ThreeMfPackageReader.ReadAsync(ms, ct);
        return summary.Plates.Select(p => new ThreeMfPlateSummaryDto
        {
            PlateNumber = p.PlateNumber,
            Name = p.Name,
            EstimatedTimeSeconds = p.EstimatedTimeSeconds,
            TotalWeightGrams = p.TotalWeightGrams,
            HasGcode = p.HasGcode,
            ThumbnailBase64Png = p.ThumbnailPng == null ? null : Convert.ToBase64String(p.ThumbnailPng)
        }).ToList();
    }

    [Authorize(BambuLabPrinterPermissions.Devices.ViewCamera)]
    public virtual async Task<PrinterCameraInfoDto> GetCameraInfoAsync(Guid deviceId)
    {
        var device = await GetAuthorizedDeviceAsync(deviceId);
        var active = SessionManager.TryGetActiveClient(device.TenantId, device.Id);
        if (active != null)
        {
            var desc = active.GetCameraDescriptor();
            return new PrinterCameraInfoDto
            {
                StreamType = desc.StreamType.ToString(),
                IsAvailable = desc.IsAvailable,
                RtspsUrl = desc.RtspsUrl,
                Port = desc.Port
            };
        }

        var telemetry = await SessionManager.GetLatestTelemetryAsync(device, connectIfIdle: false, CancellationTokenProvider.Token);
        return telemetry.Camera;
    }

    [Authorize(BambuLabPrinterPermissions.Devices.ViewCamera)]
    public virtual async Task<IRemoteStreamContent> GetCameraSnapshotAsync(Guid deviceId)
    {
        var ct = CancellationTokenProvider.Token;
        var printer = await GetConnectedPrinterForLocalIoAsync(deviceId);
        var jpegBytes = await printer.CaptureCameraSnapshotAsync(ct);
        return new RemoteStreamContent(new MemoryStream(jpegBytes), $"chamber-{deviceId:N}.jpg", "image/jpeg");
    }

    private async Task<Device> GetAuthorizedDeviceAsync(Guid deviceId)
    {
        var device = await DeviceRepository.GetAsync(deviceId, cancellationToken: CancellationTokenProvider.Token);
        await AccessChecker.EnsureDeviceAccessAsync(device);
        return device;
    }

    private async Task<IPrinter> GetConnectedPrinterForControlAsync(Guid deviceId)
    {
        var device = await GetAuthorizedDeviceAsync(deviceId);
        return await SessionManager.GetOrConnectAsync(device, CancellationTokenProvider.Token);
    }

    private async Task ExecuteSignedControlAsync(Guid deviceId, Func<IPrinter, Task> action)
    {
        var printer = await GetConnectedPrinterForControlAsync(deviceId);
        try
        {
            await action(printer);
        }
        catch (BambuLabMQTTException ex) when (ex.ErrorCode == ErrorCodes.MQTTClient.CommandRejectedByAuthorizationControl)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.WriteControlRejected);
        }
    }

    private async Task<IPrinter> GetConnectedPrinterForLocalIoAsync(Guid deviceId)
    {
        var device = await GetAuthorizedDeviceAsync(deviceId);
        if (device.ConnectionMode == PrinterConnectionMode.Cloud)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.LanConfigurationRequired);
        }

        return await SessionManager.GetOrConnectAsync(device, CancellationTokenProvider.Token);
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public interface IPrinterRuntimeAppService : IApplicationService
{
    Task<PrinterTelemetryDto> GetTelemetryAsync(Guid deviceId, bool connectIfIdle = false);
    Task<PrinterTelemetryDto> ConnectAsync(Guid deviceId);
    Task DisconnectAsync(Guid deviceId);
    Task<PrinterTelemetryDto> RefreshTelemetryAsync(Guid deviceId);
    Task<List<CloudTaskItemDto>> GetCloudTasksAsync(Guid deviceId);

    Task SetChamberLightAsync(Guid deviceId, SetChamberLightInput input);
    Task StartPrintAsync(Guid deviceId, StartPrintJobInput input);
    Task PausePrintAsync(Guid deviceId);
    Task ResumePrintAsync(Guid deviceId);
    Task StopPrintAsync(Guid deviceId);
    Task SkipObjectsAsync(Guid deviceId, SkipObjectsInput input);
    Task SetPrintSpeedAsync(Guid deviceId, SetPrintSpeedInput input);
    Task SetTemperatureAsync(Guid deviceId, SetTemperatureInput input);
    Task SetFanSpeedAsync(Guid deviceId, SetFanSpeedInput input);
    Task HomeAxesAsync(Guid deviceId);
    Task MoveAxisAsync(Guid deviceId, MoveAxisInput input);
    Task SetFilamentTrayAsync(Guid deviceId, SetFilamentTrayInput input);
    Task LoadFilamentAsync(Guid deviceId, int targetTray = 254, int targetTemp = 215);
    Task UnloadFilamentAsync(Guid deviceId, int targetTemp = 215);
    Task ResumeFilamentActionAsync(Guid deviceId);
    Task SendGcodeAsync(Guid deviceId, SendGcodeInput input);

    Task<List<FtpFileItemDto>> GetFtpFilesAsync(Guid deviceId, string directory = "/");
    Task<string> UploadFtpFileAsync(Guid deviceId, IRemoteStreamContent file, string? targetPath = null);
    Task<IRemoteStreamContent> DownloadFtpFileAsync(Guid deviceId, string filePath);
    Task DeleteFtpFileAsync(Guid deviceId, string filePath);
    Task<List<ThreeMfPlateSummaryDto>> InspectRemoteThreeMfAsync(Guid deviceId, string filePath);

    Task<PrinterCameraInfoDto> GetCameraInfoAsync(Guid deviceId);
    Task<IRemoteStreamContent> GetCameraSnapshotAsync(Guid deviceId);
}

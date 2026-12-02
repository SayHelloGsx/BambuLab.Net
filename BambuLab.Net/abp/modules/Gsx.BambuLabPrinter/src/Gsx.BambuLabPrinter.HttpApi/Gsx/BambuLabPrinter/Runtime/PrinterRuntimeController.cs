using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

[Area(BambuLabPrinterRemoteServiceConsts.ModuleName)]
[RemoteService(Name = BambuLabPrinterRemoteServiceConsts.RemoteServiceName)]
[Route("api/bambulab-printer/runtime")]
public class PrinterRuntimeController : BambuLabPrinterController, IPrinterRuntimeAppService
{
    private readonly IPrinterRuntimeAppService _runtimeAppService;

    public PrinterRuntimeController(IPrinterRuntimeAppService runtimeAppService)
    {
        _runtimeAppService = runtimeAppService;
    }

    [HttpGet("{deviceId:guid}/telemetry")]
    public Task<PrinterTelemetryDto> GetTelemetryAsync(Guid deviceId, [FromQuery] bool connectIfIdle = false)
        => _runtimeAppService.GetTelemetryAsync(deviceId, connectIfIdle);

    [HttpPost("{deviceId:guid}/connect")]
    public Task<PrinterTelemetryDto> ConnectAsync(Guid deviceId)
        => _runtimeAppService.ConnectAsync(deviceId);

    [HttpPost("{deviceId:guid}/disconnect")]
    public Task DisconnectAsync(Guid deviceId)
        => _runtimeAppService.DisconnectAsync(deviceId);

    [HttpPost("{deviceId:guid}/refresh")]
    public Task<PrinterTelemetryDto> RefreshTelemetryAsync(Guid deviceId)
        => _runtimeAppService.RefreshTelemetryAsync(deviceId);

    [HttpGet("{deviceId:guid}/cloud-tasks")]
    public Task<List<CloudTaskItemDto>> GetCloudTasksAsync(Guid deviceId)
        => _runtimeAppService.GetCloudTasksAsync(deviceId);

    [HttpPost("{deviceId:guid}/light")]
    public Task SetChamberLightAsync(Guid deviceId, [FromBody] SetChamberLightInput input)
        => _runtimeAppService.SetChamberLightAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/print/start")]
    public Task StartPrintAsync(Guid deviceId, [FromBody] StartPrintJobInput input)
        => _runtimeAppService.StartPrintAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/print/pause")]
    public Task PausePrintAsync(Guid deviceId)
        => _runtimeAppService.PausePrintAsync(deviceId);

    [HttpPost("{deviceId:guid}/print/resume")]
    public Task ResumePrintAsync(Guid deviceId)
        => _runtimeAppService.ResumePrintAsync(deviceId);

    [HttpPost("{deviceId:guid}/print/stop")]
    public Task StopPrintAsync(Guid deviceId)
        => _runtimeAppService.StopPrintAsync(deviceId);

    [HttpPost("{deviceId:guid}/print/skip-objects")]
    public Task SkipObjectsAsync(Guid deviceId, [FromBody] SkipObjectsInput input)
        => _runtimeAppService.SkipObjectsAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/speed")]
    public Task SetPrintSpeedAsync(Guid deviceId, [FromBody] SetPrintSpeedInput input)
        => _runtimeAppService.SetPrintSpeedAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/temperature")]
    public Task SetTemperatureAsync(Guid deviceId, [FromBody] SetTemperatureInput input)
        => _runtimeAppService.SetTemperatureAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/fan")]
    public Task SetFanSpeedAsync(Guid deviceId, [FromBody] SetFanSpeedInput input)
        => _runtimeAppService.SetFanSpeedAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/motion/home")]
    public Task HomeAxesAsync(Guid deviceId)
        => _runtimeAppService.HomeAxesAsync(deviceId);

    [HttpPost("{deviceId:guid}/motion/move")]
    public Task MoveAxisAsync(Guid deviceId, [FromBody] MoveAxisInput input)
        => _runtimeAppService.MoveAxisAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/filament/tray")]
    public Task SetFilamentTrayAsync(Guid deviceId, [FromBody] SetFilamentTrayInput input)
        => _runtimeAppService.SetFilamentTrayAsync(deviceId, input);

    [HttpPost("{deviceId:guid}/filament/load")]
    public Task LoadFilamentAsync(Guid deviceId, [FromQuery] int targetTray = 254, [FromQuery] int targetTemp = 215)
        => _runtimeAppService.LoadFilamentAsync(deviceId, targetTray, targetTemp);

    [HttpPost("{deviceId:guid}/filament/unload")]
    public Task UnloadFilamentAsync(Guid deviceId, [FromQuery] int targetTemp = 215)
        => _runtimeAppService.UnloadFilamentAsync(deviceId, targetTemp);

    [HttpPost("{deviceId:guid}/filament/resume")]
    public Task ResumeFilamentActionAsync(Guid deviceId)
        => _runtimeAppService.ResumeFilamentActionAsync(deviceId);

    [HttpPost("{deviceId:guid}/gcode")]
    public Task SendGcodeAsync(Guid deviceId, [FromBody] SendGcodeInput input)
        => _runtimeAppService.SendGcodeAsync(deviceId, input);

    [HttpGet("{deviceId:guid}/files")]
    public Task<List<FtpFileItemDto>> GetFtpFilesAsync(Guid deviceId, [FromQuery] string directory = "/")
        => _runtimeAppService.GetFtpFilesAsync(deviceId, directory);

    [HttpPost("{deviceId:guid}/files/upload")]
    public Task<string> UploadFtpFileAsync(Guid deviceId, IRemoteStreamContent file, [FromQuery] string? targetPath = null)
        => _runtimeAppService.UploadFtpFileAsync(deviceId, file, targetPath);

    [HttpGet("{deviceId:guid}/files/download")]
    public Task<IRemoteStreamContent> DownloadFtpFileAsync(Guid deviceId, [FromQuery] string filePath)
        => _runtimeAppService.DownloadFtpFileAsync(deviceId, filePath);

    [HttpDelete("{deviceId:guid}/files")]
    public Task DeleteFtpFileAsync(Guid deviceId, [FromQuery] string filePath)
        => _runtimeAppService.DeleteFtpFileAsync(deviceId, filePath);

    [HttpGet("{deviceId:guid}/files/inspect-3mf")]
    public Task<List<ThreeMfPlateSummaryDto>> InspectRemoteThreeMfAsync(Guid deviceId, [FromQuery] string filePath)
        => _runtimeAppService.InspectRemoteThreeMfAsync(deviceId, filePath);

    [HttpGet("{deviceId:guid}/camera/info")]
    public Task<PrinterCameraInfoDto> GetCameraInfoAsync(Guid deviceId)
        => _runtimeAppService.GetCameraInfoAsync(deviceId);

    [HttpGet("{deviceId:guid}/camera/snapshot")]
    public Task<IRemoteStreamContent> GetCameraSnapshotAsync(Guid deviceId)
        => _runtimeAppService.GetCameraSnapshotAsync(deviceId);
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Camera;
using BambuLab.Sdk.Ftp;
using BambuLab.Sdk.Models;

namespace BambuLab.Sdk;

public interface IPrinterReader : IAsyncDisposable
{
    bool IsMqttConnected { get; }
    bool IsPrinterOnline { get; }
    BambuConnectionMode ConnectionMode { get; }
    bool CanUseLocalFtps { get; }
    bool CanUseLocalCamera { get; }
    PrinterStateSnapshot CurrentState { get; }

    Task<bool> WaitForPrinterReportAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<bool> RequestRefreshAsync(bool force = false, CancellationToken cancellationToken = default);
    Task<int?> GetRemainingTimeAsync();
    Task<int?> GetPercentageAsync();
    Task<GcodeStateEnum> GetPrinterStateAsync();
    Task<int?> GetPrintSpeedAsync();
    Task<float> GetBedTemperature();
    Task<float> GetNozzleTemperatureAsync();
    Task<float?> GetNozzleTemperatureTargetAsync();
    Task<float?> GetSecondaryNozzleTemperatureAsync();
    Task<float?> GetSecondaryNozzleTemperatureTargetAsync();
    Task<int> CurrentLayerNumAsync();
    Task<int> TotalLayerNumAsync();
    Task<int?> GetGcodeFilePreparePercentageAsync();
    Task<float> GetNozzleDiameterAsync();
    Task<NozzleTypeEnum> GetNozzleTypeAsync();
    Task<string?> GetFileNameAsync();
    Task<LightStateEnum> GetLightStateAsync();
    Task<PrintStatusEnum> GetCurrentStateAsync();

    CameraStreamDescriptor GetCameraDescriptor();
    Task<byte[]> CaptureCameraSnapshotAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<ReadOnlyMemory<byte>> StreamCameraFramesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FtpFileEntry>> ListFilesAsync(string remoteDirectory = "/", CancellationToken cancellationToken = default);
}

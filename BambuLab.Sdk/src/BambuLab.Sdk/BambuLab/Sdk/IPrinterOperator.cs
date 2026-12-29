using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace BambuLab.Sdk;

public interface IPrinterOperator : IAsyncDisposable
{
    Task ConnectAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    Task<bool> TurnLightOnAsync(CancellationToken cancellationToken = default);
    Task<bool> TurnLightOffAsync(CancellationToken cancellationToken = default);
    Task<bool> SetChamberLightAsync(bool turnOn, CancellationToken cancellationToken = default);

    Task<bool> StartPrintAsync(
        string filename,
        int plateNumber = 1,
        bool useAms = true,
        List<int>? amsMapping = null,
        bool bedLeveling = true,
        bool flowCalibration = false,
        bool vibrationCalibration = false,
        bool timelapse = false,
        CancellationToken cancellationToken = default);

    Task<bool> StartGcodeFilePrintAsync(string gcodeFilePath, CancellationToken cancellationToken = default);
    Task<bool> PausePrintAsync(CancellationToken cancellationToken = default);
    Task<bool> ResumePrintAsync(CancellationToken cancellationToken = default);
    Task<bool> StopPrintAsync(CancellationToken cancellationToken = default);
    Task<bool> SkipObjectsAsync(IEnumerable<int> objectIds, CancellationToken cancellationToken = default);

    Task<bool> SetBedTemperatureAsync(int temperature, CancellationToken cancellationToken = default);
    Task<bool> SetNozzleTemperatureAsync(int temperature, CancellationToken cancellationToken = default);
    Task<bool> SetNozzleTemperatureAsync(int temperature, int? extruderIndex, CancellationToken cancellationToken = default);
    Task<bool> SetChamberTemperatureAsync(int temperature, CancellationToken cancellationToken = default);
    Task<bool> SetFanSpeedAsync(FanType fanType, int percent, CancellationToken cancellationToken = default);
    Task<bool> SetPrintSpeedAsync(PrintSpeedEnum speedLevel, CancellationToken cancellationToken = default);

    Task<bool> HomePrinterAsync(CancellationToken cancellationToken = default);
    Task<bool> MoveAxisAsync(AxisType axis, float deltaMillimeters, int feedrateMmPerMin = 3000, CancellationToken cancellationToken = default);
    Task<bool> CalibrateAsync(bool bedLeveling = true, bool vibrationCompensation = true, bool motorNoiseCancellation = true, CancellationToken cancellationToken = default);

    Task<bool> SetFilamentTrayAsync(
        int amsId,
        int trayId,
        FilamentEnum filamentMaterial,
        string hexColorRgb,
        CancellationToken cancellationToken = default);

    Task<bool> LoadFilamentSpoolAsync(int targetTray = 254, int targetTemp = 215, CancellationToken cancellationToken = default);
    Task<bool> UnloadFilamentSpoolAsync(int targetTemp = 215, CancellationToken cancellationToken = default);
    Task<bool> ResumeFilamentActionAsync(CancellationToken cancellationToken = default);
    Task<bool> SendGcodeAsync(string gcodeLines, CancellationToken cancellationToken = default);

    Task<string> UploadFileAsync(Stream fileStream, string remotePath = "ftp_upload.gcode", Action<double>? progressCallback = null, CancellationToken cancellationToken = default);
    Task<byte[]> DownloadFileBytesAsync(string remotePath, CancellationToken cancellationToken = default);
    Task DownloadFileToStreamAsync(string remotePath, Stream destination, CancellationToken cancellationToken = default);
    Task<string> DeleteFileAsync(string filePath, CancellationToken cancellationToken = default);
}

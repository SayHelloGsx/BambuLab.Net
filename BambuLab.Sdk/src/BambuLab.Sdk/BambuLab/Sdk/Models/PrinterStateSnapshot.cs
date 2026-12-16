using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

public sealed record PrinterStateSnapshot(
    DeviceInfoState Info,
    TemperatureState Temperatures,
    FanState Fans,
    PrintJobState PrintJob,
    AmsState Ams,
    LightAndCameraState LightsAndCamera,
    HealthState Health)
{
    public static PrinterStateSnapshot CreateInitial(string serial, PrinterModel? knownModel = null)
    {
        var model = knownModel is null or PrinterModel.Unknown
            ? PrinterModelDetector.Detect(serial)
            : knownModel.Value;

        var capabilities = PrinterModelDetector.GetCapabilities(model);

        return new PrinterStateSnapshot(
            new DeviceInfoState(
                serial,
                model,
                string.Empty,
                string.Empty,
                null,
                false,
                DateTimeOffset.UtcNow,
                capabilities),
            new TemperatureState(0f, null, null, null, 0f, null, null, null),
            new FanState(0, 0, 0, 0),
            new PrintJobState(
                GcodeStateEnum.UNKNOWN,
                PrintStatusEnum.UNKNOWN,
                null,
                null,
                0,
                0,
                null,
                null,
                null,
                null,
                null,
                PrintSpeedEnum.Standard,
                null,
                0.4f,
                NozzleTypeEnum.Unknown,
                Array.Empty<PrintableObjectInfo>(),
                Array.Empty<int>()),
            new AmsState(Array.Empty<AMS>(), null, null, null),
            new LightAndCameraState(LightStateEnum.Unknown, LightStateEnum.Unknown, false, false, null),
            new HealthState(Array.Empty<HmsErrorEntry>(), 0, 0, false, false, false, false, null));
    }
}

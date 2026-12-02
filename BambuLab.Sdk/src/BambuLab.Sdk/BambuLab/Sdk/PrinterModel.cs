using System;

namespace BambuLab.Sdk;

public enum PrinterModel
{
    Unknown = 0,
    X1 = 1,
    X1C = 2,
    X1E = 3,
    P1P = 4,
    P1S = 5,
    P2S = 6,
    A1 = 7,
    A1Mini = 8,
    H2D = 9,
    H2DPro = 10,
    H2S = 11,
    H2C = 12
}

public sealed record PrinterCapabilities(
    PrinterModel Model,
    CameraStreamType CameraType,
    bool SupportsChamberTempSensor,
    bool SupportsActiveChamberHeater,
    bool SupportsAuxFan,
    bool SupportsChamberFan,
    bool SupportsDualExtruder,
    bool RequiresPushAllThrottle,
    bool SupportsSecondaryChamberLight = false);

public static class PrinterModelDetector
{
    public static PrinterModel Detect(string? serial, string? modelCode = null, string? productName = null)
    {
        if (!string.IsNullOrWhiteSpace(serial) && serial.Length >= 3)
        {
            var prefix = serial.Substring(0, 3).ToUpperInvariant();
            switch (prefix)
            {
                case "00M": return PrinterModel.X1C;
                case "00W": return PrinterModel.X1;
                case "03W": return PrinterModel.X1E;
                case "01S": return PrinterModel.P1P;
                case "01P": return PrinterModel.P1S;
                case "22E": return PrinterModel.P2S;
                case "030": return PrinterModel.A1Mini;
                case "039": return PrinterModel.A1;
                case "094": return PrinterModel.H2D;
                case "239": return PrinterModel.H2DPro;
                case "093": return PrinterModel.H2S;
                case "31B": return PrinterModel.H2C;
            }
        }

        if (!string.IsNullOrWhiteSpace(modelCode))
        {
            switch (modelCode.Trim().ToUpperInvariant())
            {
                case "BL-P001": return PrinterModel.X1C;
                case "BL-P002": return PrinterModel.X1;
                case "C13": return PrinterModel.X1E;
                case "C11": return PrinterModel.P1P;
                case "C12": return PrinterModel.P1S;
                case "N7":
                case "P2S": return PrinterModel.P2S;
                case "N1": return PrinterModel.A1Mini;
                case "N2S": return PrinterModel.A1;
                case "O1D":
                case "H2D": return PrinterModel.H2D;
                case "O1E":
                case "H2D_PRO": return PrinterModel.H2DPro;
                case "O1S":
                case "H2S": return PrinterModel.H2S;
                case "O1C":
                case "O1C2":
                case "H2C": return PrinterModel.H2C;
            }
        }

        if (!string.IsNullOrWhiteSpace(productName))
        {
            var normalized = productName.Trim().ToUpperInvariant();
            if (normalized.Contains("H2D PRO") || normalized.Contains("H2D_PRO") || normalized.Contains("H2DPRO")) return PrinterModel.H2DPro;
            if (normalized.Contains("H2D")) return PrinterModel.H2D;
            if (normalized.Contains("H2S")) return PrinterModel.H2S;
            if (normalized.Contains("H2C")) return PrinterModel.H2C;
            if (normalized.Contains("X1E")) return PrinterModel.X1E;
            if (normalized.Contains("X1C") || normalized.Contains("X1 CARBON") || normalized.Contains("X1-CARBON")) return PrinterModel.X1C;
            if (normalized.Contains("X1")) return PrinterModel.X1;
            if (normalized.Contains("P2S")) return PrinterModel.P2S;
            if (normalized.Contains("P1S")) return PrinterModel.P1S;
            if (normalized.Contains("P1P")) return PrinterModel.P1P;
            if (normalized.Contains("A1 MINI")) return PrinterModel.A1Mini;
            if (normalized.Contains("A1")) return PrinterModel.A1;
        }

        return PrinterModel.Unknown;
    }

    public static PrinterCapabilities GetCapabilities(PrinterModel model) => model switch
    {
        PrinterModel.X1 => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, false, true, true, false, false),
        PrinterModel.X1C => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, false, true, true, false, false),
        PrinterModel.X1E => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, true, true, true, false, false),
        PrinterModel.H2D => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, true, true, true, true, false, true),
        PrinterModel.H2DPro => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, true, true, true, true, false, true),
        PrinterModel.H2S => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, true, true, true, false, false, true),
        PrinterModel.H2C => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, true, true, true, true, false, true),
        PrinterModel.P2S => new PrinterCapabilities(model, CameraStreamType.Rtsps, true, false, true, true, false, false),
        PrinterModel.P1S => new PrinterCapabilities(model, CameraStreamType.Port6000Jpeg, false, false, true, true, false, true),
        PrinterModel.P1P => new PrinterCapabilities(model, CameraStreamType.Port6000Jpeg, false, false, false, false, false, true),
        PrinterModel.A1 => new PrinterCapabilities(model, CameraStreamType.Port6000Jpeg, false, false, false, false, false, true),
        PrinterModel.A1Mini => new PrinterCapabilities(model, CameraStreamType.Port6000Jpeg, false, false, false, false, false, true),
        _ => new PrinterCapabilities(model, CameraStreamType.Port6000Jpeg, false, false, true, true, false, true)
    };
}

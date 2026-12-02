using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace BambuLab.Sdk;

public class FilamentTray
{
    public int Id { get; set; }
    public float K { get; set; }
    public int N { get; set; }
    public string TagUid { get; set; } = string.Empty;
    public string TrayIdName { get; set; } = string.Empty;
    public string TrayInfoIdx { get; set; } = string.Empty;
    public string TrayType { get; set; } = string.Empty;
    public string TraySubBrands { get; set; } = string.Empty;
    public string TrayColor { get; set; } = string.Empty;
    public string TrayWeight { get; set; } = string.Empty;
    public string TrayDiameter { get; set; } = string.Empty;
    public string TrayTemp { get; set; } = string.Empty;
    public string TrayTime { get; set; } = string.Empty;
    public string BedTempType { get; set; } = string.Empty;
    public string BedTemp { get; set; } = string.Empty;
    public int NozzleTempMax { get; set; }
    public int NozzleTempMin { get; set; }
    public string XCamInfo { get; set; } = string.Empty;
    public string TrayUuid { get; set; } = string.Empty;
    public int? RemainPercent { get; set; }
    public bool IsEmpty => string.IsNullOrWhiteSpace(TrayType) && string.IsNullOrWhiteSpace(TrayInfoIdx);

    public FilamentEnum Filament => FilamentCatalog.Resolve(TrayInfoIdx, TrayType, NozzleTempMin, NozzleTempMax).Filament;

    public string FilamentDisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(TraySubBrands))
            {
                return TraySubBrands;
            }

            var resolved = FilamentCatalog.Resolve(TrayInfoIdx, TrayType, NozzleTempMin, NozzleTempMax);
            return resolved.Filament != FilamentEnum.Unknown
                ? resolved.Name
                : (string.IsNullOrWhiteSpace(TrayType) ? "Empty" : TrayType);
        }
    }

    public static FilamentTray FromJsonElement(JsonElement el)
    {
        var tray = new FilamentTray
        {
            Id = ReadInt(el, "id") ?? 0,
            K = ReadFloat(el, "k") ?? 0f,
            N = ReadInt(el, "n") ?? 0,
            TagUid = ReadString(el, "tag_uid"),
            TrayIdName = ReadString(el, "tray_id_name"),
            TrayInfoIdx = ReadString(el, "tray_info_idx"),
            TrayType = ReadString(el, "tray_type"),
            TraySubBrands = ReadString(el, "tray_sub_brands"),
            TrayColor = ReadString(el, "tray_color"),
            TrayWeight = ReadString(el, "tray_weight"),
            TrayDiameter = ReadString(el, "tray_diameter"),
            TrayTemp = ReadString(el, "tray_temp"),
            TrayTime = ReadString(el, "tray_time"),
            BedTempType = ReadString(el, "bed_temp_type"),
            BedTemp = ReadString(el, "bed_temp"),
            NozzleTempMax = ReadInt(el, "nozzle_temp_max") ?? 0,
            NozzleTempMin = ReadInt(el, "nozzle_temp_min") ?? 0,
            XCamInfo = ReadString(el, "xcam_info"),
            TrayUuid = ReadString(el, "tray_uuid"),
            RemainPercent = ReadInt(el, "remain")
        };

        if (tray.RemainPercent < 0)
        {
            tray.RemainPercent = null;
        }

        return tray;
    }

    private static string ReadString(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return string.Empty;
        }

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() ?? string.Empty : prop.ToString();
    }

    private static int? ReadInt(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var num))
        {
            return num;
        }

        if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static float? ReadFloat(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetSingle(out var num))
        {
            return num;
        }

        if (prop.ValueKind == JsonValueKind.String && float.TryParse(prop.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BambuLab.Sdk;

/// <summary>
/// MQTT command payload builders aligned strictly with greghesp/ha-bambulab (pybambu/commands.py &amp; utils.py).
/// </summary>
public static class Commands
{
    /// <summary>
    /// Matches pybambu PUSH_ALL: {"pushing": {"sequence_id": "0", "command": "pushall"}}
    /// </summary>
    public static string BuildPushAll(long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            pushing = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "pushall"
            }
        });

    /// <summary>
    /// Matches pybambu START_PUSH: {"pushing": {"sequence_id": "0", "command": "start"}}
    /// </summary>
    public static string BuildStartPush(long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            pushing = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "start"
            }
        });

    /// <summary>
    /// Matches pybambu GET_VERSION: {"info": {"sequence_id": "0", "command": "get_version"}}
    /// </summary>
    public static string BuildGetVersion(long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            info = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "get_version"
            }
        });

    /// <summary>
    /// Matches pybambu CHAMBER_LIGHT_ON/OFF and CHAMBER_LIGHT_2_ON/OFF.
    /// </summary>
    public static string BuildChamberLight(bool turnOn, long sequenceId = 0, string ledNode = "chamber_light") =>
        JsonSerializer.Serialize(new
        {
            system = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "ledctrl",
                led_node = ledNode,
                led_mode = turnOn ? "on" : "off",
                led_on_time = 500,
                led_off_time = 500,
                loop_times = 0,
                interval_time = 0
            }
        });

    public static string BuildPrintAction(string actionCommand, long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = actionCommand
            }
        });

    public static string BuildPrintSpeed(PrintSpeedEnum speedLevel, long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "print_speed",
                param = ((int)speedLevel).ToString(CultureInfo.InvariantCulture)
            }
        });

    public static string BuildSkipObjects(IEnumerable<int> objectIds, long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "skip_objects",
                obj_list = objectIds.Distinct().OrderBy(x => x).ToArray()
            }
        });

    /// <summary>
    /// Matches pybambu build_print_project_file_command (PRINT_PROJECT_FILE_TEMPLATE):
    /// Legacy printers (X1, X1C, X1E, P1P, P1S, A1, A1Mini) use file:///sdcard/{filepath};
    /// newer printers (H2D, H2DPro, H2S, H2C, X2D, P2S) use ftp:///{filepath} plus auto_bed_leveling &amp; extrude_cali_flag.
    /// </summary>
    public static string BuildStartProjectFile(
        string fileName,
        int plateNumber = 1,
        bool useAms = true,
        IReadOnlyList<int>? amsMapping = null,
        bool bedLeveling = true,
        bool flowCalibration = false,
        bool vibrationCalibration = false,
        bool layerInspect = false,
        bool timelapse = false,
        PrinterModel model = PrinterModel.Unknown,
        long sequenceId = 0)
    {
        var cleanFile = fileName.TrimStart('/');
        var isLegacySdcardPrinter = model is PrinterModel.X1 or PrinterModel.X1C or PrinterModel.X1E
            or PrinterModel.P1P or PrinterModel.P1S
            or PrinterModel.A1 or PrinterModel.A1Mini;

        var url = cleanFile.Contains("//", StringComparison.Ordinal)
            ? cleanFile
            : (isLegacySdcardPrinter
                ? $"file:///sdcard/{cleanFile}"
                : $"ftp:///{cleanFile}");

        var subtask = Path.GetFileName(cleanFile);

        return JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = (int)sequenceId,
                command = "project_file",
                param = $"Metadata/plate_{Math.Max(1, plateNumber)}.gcode",
                url,
                bed_type = "auto",
                timelapse,
                bed_leveling = bedLeveling,
                auto_bed_leveling = bedLeveling ? 1 : 0,
                flow_cali = flowCalibration,
                extrude_cali_flag = flowCalibration ? 1 : 0,
                vibration_cali = vibrationCalibration,
                layer_inspect = layerInspect,
                use_ams = useAms,
                ams_mapping = amsMapping is { Count: > 0 } ? amsMapping.ToArray() : new[] { 0 },
                subtask_name = subtask,
                profile_id = "0",
                project_id = "0",
                subtask_id = "0",
                task_id = "0"
            }
        });
    }

    public static string BuildStartGcodeFile(string fileName, long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "gcode_file",
                param = fileName.StartsWith('/') ? fileName : $"/{fileName}"
            }
        });

    /// <summary>
    /// Matches pybambu AMS_FILAMENT_SETTING_TEMPLATE (including slot_id = 0 when ams_id == 255).
    /// </summary>
    public static string BuildAmsFilamentSetting(
        int amsId,
        int trayId,
        string trayInfoIdx,
        string trayType,
        string hexColorRgb6,
        int nozzleTempMin,
        int nozzleTempMax,
        long sequenceId = 0)
    {
        var cleanHex = hexColorRgb6.Trim().TrimStart('#').ToUpperInvariant();
        if (cleanHex.Length == 6)
        {
            cleanHex += "FF";
        }
        else if (cleanHex.Length != 8)
        {
            throw new ArgumentException("Filament color must be a 6-character RGB or 8-character RGBA hex string.", nameof(hexColorRgb6));
        }

        if (amsId == 255)
        {
            return JsonSerializer.Serialize(new
            {
                print = new
                {
                    sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                    command = "ams_filament_setting",
                    ams_id = amsId,
                    tray_id = trayId,
                    slot_id = 0,
                    tray_info_idx = trayInfoIdx,
                    tray_color = cleanHex,
                    nozzle_temp_min = nozzleTempMin,
                    nozzle_temp_max = nozzleTempMax,
                    tray_type = trayType
                }
            });
        }

        return JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "ams_filament_setting",
                ams_id = amsId,
                tray_id = trayId,
                tray_info_idx = trayInfoIdx,
                tray_color = cleanHex,
                nozzle_temp_min = nozzleTempMin,
                nozzle_temp_max = nozzleTempMax,
                tray_type = trayType
            }
        });
    }

    /// <summary>
    /// Matches pybambu SWITCH_AMS_TEMPLATE (ams_change_filament with ams_id and slot_id).
    /// </summary>
    public static string BuildChangeFilament(int targetTray, int currentTemp = 0, int targetTemp = 215, long sequenceId = 0)
    {
        int amsId;
        int slotId;
        if (targetTray == 255)
        {
            amsId = 255;
            slotId = 255;
            targetTemp = 0;
        }
        else if (targetTray >= 254)
        {
            amsId = 255;
            slotId = 0;
        }
        else
        {
            amsId = Math.Max(0, targetTray / 4);
            slotId = Math.Max(0, targetTray % 4);
        }

        return JsonSerializer.Serialize(new
        {
            print = new
            {
                command = "ams_change_filament",
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                ams_id = amsId,
                slot_id = slotId,
                target = targetTray,
                curr_temp = currentTemp,
                tar_temp = targetTemp
            }
        });
    }

    public static string BuildAmsControl(string actionParam, long sequenceId = 0) =>
        JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "ams_control",
                param = actionParam
            }
        });

    public static string BuildMoveAxisGcode(AxisType axis, float deltaMillimeters, PrinterModel model = PrinterModel.Unknown, int? feedrateMmPerMin = null)
    {
        var axisChar = axis switch
        {
            AxisType.X => "X",
            AxisType.Y => "Y",
            _ => "Z"
        };

        var isBedSlinger = model is PrinterModel.A1 or PrinterModel.A1Mini;
        var adjustedDelta = isBedSlinger && axis is AxisType.Y or AxisType.Z
            ? -deltaMillimeters
            : deltaMillimeters;

        var speed = feedrateMmPerMin ?? (axis == AxisType.Z ? 900 : 3000);
        var distStr = adjustedDelta % 1 == 0
            ? ((int)adjustedDelta).ToString("0.0", CultureInfo.InvariantCulture)
            : adjustedDelta.ToString("0.##", CultureInfo.InvariantCulture);

        return $"M211 S\nM211 X1 Y1 Z1\nM1002 push_ref_mode\nG91 \nG1 {axisChar}{distStr} F{Math.Max(100, speed)}\nM1002 pop_ref_mode\nM211 R\n";
    }

    public static string BuildCalibration(bool bedLeveling, bool vibrationCompensation, bool motorNoiseCancellation, long sequenceId = 0)
    {
        var bitmask = 0;
        if (bedLeveling) bitmask |= 1 << 1;
        if (vibrationCompensation) bitmask |= 1 << 2;
        if (motorNoiseCancellation) bitmask |= 1 << 3;

        return JsonSerializer.Serialize(new
        {
            print = new
            {
                sequence_id = sequenceId.ToString(CultureInfo.InvariantCulture),
                command = "calibration",
                option = bitmask
            }
        });
    }
}

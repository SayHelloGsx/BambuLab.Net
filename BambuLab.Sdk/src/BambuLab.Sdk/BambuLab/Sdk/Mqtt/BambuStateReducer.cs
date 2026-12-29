using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using BambuLab.Sdk.Models;

namespace BambuLab.Sdk.Mqtt;

/// <summary>
/// Thread-safe incremental MQTT JSON reducer modeled after greghesp/ha-bambulab (pybambu).
/// Merges partial 'print', 'info', and 'system' JSON messages into an immutable <see cref="PrinterStateSnapshot"/>.
/// </summary>
public sealed class BambuStateReducer
{
    private readonly object _sync = new();
    private readonly Dictionary<string, string> _flatRawCache = new(StringComparer.OrdinalIgnoreCase);
    private PrinterStateSnapshot _snapshot;
    private string _funHexValue = string.Empty;
    private bool _flag3AuthControlEnabled;

    public BambuStateReducer(string serial, PrinterModel? knownModel = null)
    {
        _snapshot = PrinterStateSnapshot.CreateInitial(serial, knownModel);
    }

    public PrinterStateSnapshot Snapshot
    {
        get
        {
            lock (_sync)
            {
                return _snapshot;
            }
        }
    }

    public IReadOnlyDictionary<string, string> GetRawPrintValuesSnapshot()
    {
        lock (_sync)
        {
            return new Dictionary<string, string>(_flatRawCache, StringComparer.OrdinalIgnoreCase);
        }
    }

    public bool TryGetRawValue(string key, out string? value)
    {
        lock (_sync)
        {
            return _flatRawCache.TryGetValue(key, out value);
        }
    }

    public PrinterStateSnapshot SetOnline(bool isOnline)
    {
        lock (_sync)
        {
            _snapshot = _snapshot with
            {
                Info = _snapshot.Info with
                {
                    IsOnline = isOnline,
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                }
            };
            return _snapshot;
        }
    }

    public PrinterStateSnapshot ApplyMessage(JsonElement root, out IReadOnlyList<string> updatedKeys)
    {
        var changed = new List<string>();

        lock (_sync)
        {
            var current = _snapshot;

            if (root.TryGetProperty("info", out var infoEl) && infoEl.ValueKind == JsonValueKind.Object)
            {
                current = ApplyInfo(current, infoEl);
                changed.Add("info");
            }

            if (root.TryGetProperty("system", out var sysEl) && sysEl.ValueKind == JsonValueKind.Object)
            {
                current = ApplySystem(current, sysEl);
                changed.Add("system");
            }

            if (root.TryGetProperty("print", out var printEl) && printEl.ValueKind == JsonValueKind.Object)
            {
                current = ApplyPrint(current, printEl, changed);
            }

            var now = DateTimeOffset.UtcNow;
            _snapshot = current with
            {
                Info = current.Info with
                {
                    IsOnline = true,
                    UpdatedAtUtc = now,
                    LastReportAtUtc = now
                }
            };

            updatedKeys = changed;
            return _snapshot;
        }
    }

    private static PrinterStateSnapshot ApplyInfo(PrinterStateSnapshot state, JsonElement infoEl)
    {
        var info = state.Info;
        if (infoEl.TryGetProperty("module", out var modules) && modules.ValueKind == JsonValueKind.Array)
        {
            foreach (var mod in modules.EnumerateArray())
            {
                var name = ReadStr(mod, "name");
                var swVer = ReadStr(mod, "sw_ver");
                var hwVer = ReadStr(mod, "hw_ver");
                var productName = ReadStr(mod, "product_name");

                if (string.Equals(name, "ota", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "ap", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(swVer))
                    {
                        info = info with { FirmwareVersion = swVer };
                    }

                    if (!string.IsNullOrWhiteSpace(hwVer))
                    {
                        info = info with { HardwareVersion = hwVer };
                    }
                }

                if (info.Model == PrinterModel.Unknown && !string.IsNullOrWhiteSpace(productName))
                {
                    var detected = PrinterModelDetector.Detect(info.Serial, hwVer, productName);
                    if (detected != PrinterModel.Unknown)
                    {
                        info = info with
                        {
                            Model = detected,
                            Capabilities = PrinterModelDetector.GetCapabilities(detected)
                        };
                    }
                }
            }
        }

        return state with { Info = info };
    }

    private static PrinterStateSnapshot ApplySystem(PrinterStateSnapshot state, JsonElement sysEl)
    {
        var lights = state.LightsAndCamera;
        var health = state.Health;

        var cmd = ReadStr(sysEl, "command");
        if (string.Equals(cmd, "ledctrl", StringComparison.OrdinalIgnoreCase))
        {
            var node = ReadStr(sysEl, "led_node");
            var mode = ReadStr(sysEl, "led_mode");
            if (!string.IsNullOrWhiteSpace(mode))
            {
                var parsed = mode.GetEnumValueOrDefault(LightStateEnum.Unknown);
                if (string.Equals(node, "chamber_light", StringComparison.OrdinalIgnoreCase))
                {
                    lights = lights with { ChamberLight = parsed };
                }
                else if (string.Equals(node, "work_light", StringComparison.OrdinalIgnoreCase))
                {
                    lights = lights with { WorkLight = parsed };
                }
            }
        }

        health = CheckCommandFailure(health, sysEl);
        return state with { LightsAndCamera = lights, Health = health };
    }

    private PrinterStateSnapshot ApplyPrint(PrinterStateSnapshot state, JsonElement printEl, List<string> changedKeys)
    {
        foreach (var prop in printEl.EnumerateObject())
        {
            _flatRawCache[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                ? prop.Value.GetString() ?? string.Empty
                : prop.Value.GetRawText();
            changedKeys.Add(prop.Name);
        }

        var info = state.Info;
        var temps = state.Temperatures;
        var fans = state.Fans;
        var job = state.PrintJob;
        var ams = state.Ams;
        var lights = state.LightsAndCamera;
        var health = CheckCommandFailure(state.Health, printEl);

        if (TryReadWifiSignalDbm(printEl, out var rssi))
        {
            info = info with { WifiSignalDbm = rssi };
        }

        // Temperatures
        if (TryReadFloat(printEl, "bed_temper", out var bedTemp))
        {
            temps = temps with { BedTemp = bedTemp };
        }
        if (TryReadFloat(printEl, "bed_target_temper", out var bedTarget))
        {
            temps = temps with { BedTargetTemp = bedTarget };
        }
        if (TryReadFloat(printEl, "chamber_temper", out var chamberTemp))
        {
            temps = temps with { ChamberTemp = chamberTemp };
        }
        var deviceNode = printEl.TryGetProperty("device", out var devEl) && devEl.ValueKind == JsonValueKind.Object
            ? devEl
            : printEl;
        if (deviceNode.TryGetProperty("ctc", out var ctcEl) &&
            ctcEl.ValueKind == JsonValueKind.Object &&
            ctcEl.TryGetProperty("info", out var ctcInfo) &&
            ctcInfo.ValueKind == JsonValueKind.Object)
        {
            if (TryReadFloat(ctcInfo, "temp", out var ctcVal))
            {
                // On H2/X2D/X1E, device.ctc.info.temp packs current (low 16 bits) and target (high 16 bits) when integer
                var rawInt = (int)ctcVal;
                if (rawInt > 256)
                {
                    temps = temps with
                    {
                        ChamberTemp = rawInt & 0xFFFF,
                        ChamberTargetTemp = (rawInt >> 16) & 0xFFFF
                    };
                }
                else
                {
                    temps = temps with { ChamberTemp = ctcVal };
                }
            }
        }

        // Dual extruder support (H2D / H2D Pro / H2C / X2D):
        // id = 0 -> Right hotend (NozzleTemp / NozzleTargetTemp), id = 1 -> Left hotend (SecondaryNozzleTemp / SecondaryNozzleTargetTemp).
        var sawDualExtruderInfo = false;
        if (deviceNode.TryGetProperty("extruder", out var extEl) && extEl.ValueKind == JsonValueKind.Object)
        {
            if (TryReadInt(extEl, "state", out var extState))
            {
                var activeExtruder = (extState >> 4) & 0xF;
                // Index is 15 (0xF) while switching nozzles; preserve last known active side (0 = right, 1 = left).
                if (activeExtruder is 0 or 1)
                {
                    temps = temps with { ActiveExtruderIndex = activeExtruder };
                }
            }

            if (extEl.TryGetProperty("info", out var extArr) && extArr.ValueKind == JsonValueKind.Array)
            {
                sawDualExtruderInfo = true;
                var fallbackIndex = 0;
                foreach (var item in extArr.EnumerateArray())
                {
                    var extruderId = TryReadInt(item, "id", out var explicitId) ? explicitId : fallbackIndex;
                    if (extruderId is 0 or 1 && TryReadExtruderTemperatures(item, out var cur, out var tar))
                    {
                        if (extruderId == 0)
                        {
                            temps = temps with { NozzleTemp = cur, NozzleTargetTemp = tar };
                        }
                        else
                        {
                            temps = temps with { SecondaryNozzleTemp = cur, SecondaryNozzleTargetTemp = tar };
                        }
                    }
                    fallbackIndex++;
                }
            }
        }

        // Legacy single-extruder top-level nozzle keys: on dual-nozzle machines (H2D / H2D Pro / H2C / X2D)
        // top-level nozzle_temper reports whichever nozzle is currently active, so applying it to index 0
        // would overwrite the Right hotend's temperature with the Left hotend's.
        if (!sawDualExtruderInfo && !info.Capabilities.SupportsDualExtruder && !temps.SecondaryNozzleTemp.HasValue)
        {
            if (TryReadFloat(printEl, "nozzle_temper", out var nozzleTemp))
            {
                temps = temps with { NozzleTemp = nozzleTemp };
            }
            if (TryReadFloat(printEl, "nozzle_target_temper", out var nozzleTarget))
            {
                temps = temps with { NozzleTargetTemp = nozzleTarget };
            }
        }

        // Fans
        if (TryReadInt(printEl, "cooling_fan_speed", out var coolingGear))
        {
            fans = fans with { PartCoolingPercent = Extensions.FanGearToPercentage(coolingGear) };
        }
        if (TryReadInt(printEl, "big_fan1_speed", out var auxGear))
        {
            fans = fans with { AuxiliaryPercent = Extensions.FanGearToPercentage(auxGear) };
        }
        if (TryReadInt(printEl, "big_fan2_speed", out var chamberGear))
        {
            fans = fans with { ChamberPercent = Extensions.FanGearToPercentage(chamberGear) };
        }
        if (TryReadInt(printEl, "heatbreak_fan_speed", out var hbGear))
        {
            fans = fans with { HeatbreakPercent = Extensions.FanGearToPercentage(hbGear) };
        }

        // Print Job
        if (printEl.TryGetProperty("gcode_state", out _))
        {
            var gs = ReadStr(printEl, "gcode_state").GetEnumValueOrDefault(GcodeStateEnum.UNKNOWN);
            job = job with { GcodeState = gs };
        }
        if (TryReadInt(printEl, "stg_cur", out var stgInt))
        {
            var stage = Enum.IsDefined(typeof(PrintStatusEnum), stgInt)
                ? (PrintStatusEnum)stgInt
                : (stgInt == -1 ? PrintStatusEnum.IDLE : PrintStatusEnum.UNKNOWN);
            job = job with { CurrentStage = stage };
        }
        if (TryReadInt(printEl, "mc_percent", out var percent))
        {
            job = job with { ProgressPercent = percent };
        }
        if (TryReadInt(printEl, "mc_remaining_time", out var remaining))
        {
            job = job with { RemainingMinutes = remaining };
        }
        if (TryReadInt(printEl, "layer_num", out var curLayer))
        {
            job = job with { CurrentLayer = curLayer };
        }
        if (TryReadInt(printEl, "total_layer_num", out var totLayer))
        {
            job = job with { TotalLayers = totLayer };
        }
        if (TryReadInt(printEl, "gcode_file_prepare_percent", out var prepPct))
        {
            job = job with { GcodeFilePreparePercent = prepPct };
        }
        if (printEl.TryGetProperty("gcode_file", out _))
        {
            job = job with { FileName = ReadStr(printEl, "gcode_file") };
        }
        if (printEl.TryGetProperty("subtask_name", out _))
        {
            job = job with { SubtaskName = ReadStr(printEl, "subtask_name") };
        }
        if (printEl.TryGetProperty("task_id", out _))
        {
            job = job with { TaskId = ReadStr(printEl, "task_id") };
        }
        if (TryReadInt(printEl, "spd_lvl", out var spdLvl) && spdLvl >= 1 && spdLvl <= 4)
        {
            job = job with { SpeedLevel = (PrintSpeedEnum)spdLvl };
        }
        if (TryReadInt(printEl, "spd_mag", out var spdMag))
        {
            job = job with { SpeedMagnitudePercent = spdMag };
        }
        var sawDeviceNozzleInfo = false;
        if (deviceNode.TryGetProperty("nozzle", out var nozzleNode) &&
            nozzleNode.ValueKind == JsonValueKind.Object &&
            nozzleNode.TryGetProperty("info", out var nozzleInfoArr) &&
            nozzleInfoArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in nozzleInfoArr.EnumerateArray())
            {
                // Only ids 0 (Right) and 1 (Left) are mounted carriage nozzles; ids >= 16 are H2C Vortek rack slots.
                if (!TryReadInt(entry, "id", out var nozzleId) || nozzleId is not (0 or 1))
                {
                    continue;
                }

                sawDeviceNozzleInfo = true;
                var parsedDia = TryReadFloat(entry, "diameter", out var d) && d > 0 ? d : (float?)null;
                var parsedType = entry.TryGetProperty("type", out _)
                    ? Extensions.ParseNozzleType(ReadStr(entry, "type"))
                    : (NozzleTypeEnum?)null;

                if (nozzleId == 0)
                {
                    if (parsedDia.HasValue)
                    {
                        job = job with { NozzleDiameter = parsedDia.Value };
                    }
                    if (parsedType.HasValue)
                    {
                        job = job with { NozzleType = parsedType.Value };
                    }
                }
                else
                {
                    if (parsedDia.HasValue)
                    {
                        job = job with { SecondaryNozzleDiameter = parsedDia.Value };
                    }
                    if (parsedType.HasValue)
                    {
                        job = job with { SecondaryNozzleType = parsedType.Value };
                    }
                }
            }
        }

        if (!sawDeviceNozzleInfo && !info.Capabilities.SupportsDualExtruder)
        {
            if (TryReadFloat(printEl, "nozzle_diameter", out var nozzleDia) && nozzleDia > 0)
            {
                job = job with { NozzleDiameter = nozzleDia };
            }
            if (printEl.TryGetProperty("nozzle_type", out _))
            {
                job = job with { NozzleType = Extensions.ParseNozzleType(ReadStr(printEl, "nozzle_type")) };
            }
        }
        if (printEl.TryGetProperty("s_obj", out var sObj) && sObj.ValueKind == JsonValueKind.Array)
        {
            var skipped = new List<int>();
            foreach (var el in sObj.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var id))
                {
                    skipped.Add(id);
                }
            }
            job = job with { SkippedObjectIds = skipped };
        }

        // AMS & External Spool
        if (printEl.TryGetProperty("ams", out var amsRoot) && amsRoot.ValueKind == JsonValueKind.Object)
        {
            ams = ParseAms(ams, amsRoot);
        }
        if (printEl.TryGetProperty("vt_tray", out var vtTray) && vtTray.ValueKind == JsonValueKind.Object)
        {
            ams = ams with { ExternalSpool = FilamentTray.FromJsonElement(vtTray) };
        }
        else if (printEl.TryGetProperty("vir_slot", out var virSlot) &&
                 virSlot.ValueKind == JsonValueKind.Array &&
                 virSlot.GetArrayLength() > 0)
        {
            ams = ams with { ExternalSpool = FilamentTray.FromJsonElement(virSlot[0]) };
        }

        // Lights & Camera
        if (printEl.TryGetProperty("lights_report", out var lightsArr) && lightsArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in lightsArr.EnumerateArray())
            {
                var node = ReadStr(item, "node");
                var mode = ReadStr(item, "mode").GetEnumValueOrDefault(LightStateEnum.Unknown);
                if (string.Equals(node, "chamber_light", StringComparison.OrdinalIgnoreCase))
                {
                    lights = lights with { ChamberLight = mode };
                }
                else if (string.Equals(node, "work_light", StringComparison.OrdinalIgnoreCase))
                {
                    lights = lights with { WorkLight = mode };
                }
            }
        }
        if (printEl.TryGetProperty("ipcam", out var ipcamEl) && ipcamEl.ValueKind == JsonValueKind.Object)
        {
            var rec = ReadStr(ipcamEl, "ipcam_record");
            var tl = ReadStr(ipcamEl, "timelapse");
            var rtsp = ReadStr(ipcamEl, "rtsp_url");
            lights = lights with
            {
                IsRecording = string.Equals(rec, "enable", StringComparison.OrdinalIgnoreCase) || lights.IsRecording && string.IsNullOrEmpty(rec),
                IsTimelapseEnabled = string.Equals(tl, "enable", StringComparison.OrdinalIgnoreCase) || lights.IsTimelapseEnabled && string.IsNullOrEmpty(tl),
                RtspUrl = string.IsNullOrWhiteSpace(rtsp) ? lights.RtspUrl : rtsp
            };
        }

        // HMS & HomeFlag & Firmware MQTT Signature Verification (print.fun & print.flag3, per ha-bambulab PrintFun)
        if (printEl.TryGetProperty("fun", out _))
        {
            _funHexValue = ReadStr(printEl, "fun").Trim();
        }
        if (TryReadInt(printEl, "flag3", out var flag3Val))
        {
            // Print_Flag3_Values.AUTHORIZATION_CONTROL_ENABLED = 0x00000010
            _flag3AuthControlEnabled = (flag3Val & 0x00000010) != 0;
        }

        bool mqttSigRequired;
        if (!string.IsNullOrEmpty(_funHexValue) &&
            ulong.TryParse(_funHexValue.AsSpan().TrimStart("0x".AsSpan()).TrimStart("0X".AsSpan()), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var funBits))
        {
            // Print_Fun_Values.MQTT_SIGNATURE_REQUIRED = 0x20000000
            mqttSigRequired = (funBits & 0x20000000UL) != 0;
        }
        else
        {
            mqttSigRequired = _flag3AuthControlEnabled;
        }
        health = health with { MqttSignatureRequired = mqttSigRequired };

        if (printEl.TryGetProperty("hms", out var hmsArr) && hmsArr.ValueKind == JsonValueKind.Array)
        {
            var list = new List<HmsErrorEntry>();
            var sawMqttVerifyHms = false;
            foreach (var item in hmsArr.EnumerateArray())
            {
                var attr = TryReadInt(item, "attr", out var a) ? a : 0;
                var code = TryReadInt(item, "code", out var c) ? c : 0;
                var formatted = $"HMS_{(attr >> 16) & 0xFFFF:X4}_{attr & 0xFFFF:X4}_{(code >> 16) & 0xFFFF:X4}_{code & 0xFFFF:X4}";
                if (string.Equals(formatted, "HMS_0500_0500_0001_0007", StringComparison.OrdinalIgnoreCase))
                {
                    sawMqttVerifyHms = true;
                }
                var module = (attr >> 24) & 0xFF;
                var severity = (code >> 16) & 0xFFFF;
                list.Add(new HmsErrorEntry(attr, code, formatted, module, severity));
            }
            health = health with
            {
                HmsErrors = list,
                WriteControlRejected = health.WriteControlRejected || sawMqttVerifyHms,
                MqttSignatureRequired = health.MqttSignatureRequired || sawMqttVerifyHms
            };
        }
        if (TryReadInt(printEl, "print_error", out var printErr))
        {
            health = health with { PrintErrorCode = printErr };
        }
        if (TryReadLong(printEl, "home_flag", out var homeFlag))
        {
            var isDoorOpen = (homeFlag & 0x00800000L) != 0;
            var hasSdCard = ((homeFlag >> 8) & 0x3L) != 0;
            health = health with
            {
                HomeFlag = homeFlag,
                IsDoorOpen = isDoorOpen,
                HasSdCard = hasSdCard
            };
        }

        return new PrinterStateSnapshot(info, temps, fans, job, ams, lights, health);
    }

    private static AmsState ParseAms(AmsState current, JsonElement amsRoot)
    {
        var activeTray = TryReadInt(amsRoot, "tray_now", out var nowVal) ? nowVal : current.ActiveTrayId;
        var targetTray = TryReadInt(amsRoot, "tray_tar", out var tarVal) ? tarVal : current.TargetTrayId;

        if (!amsRoot.TryGetProperty("ams", out var unitsArr) || unitsArr.ValueKind != JsonValueKind.Array)
        {
            return current with { ActiveTrayId = activeTray, TargetTrayId = targetTray };
        }

        var units = new List<AMS>();
        foreach (var unitEl in unitsArr.EnumerateArray())
        {
            var id = TryReadInt(unitEl, "id", out var uid) ? uid : 0;
            var humidity = ReadStr(unitEl, "humidity");
            var humidityRaw = TryReadInt(unitEl, "humidity_raw", out var hr) ? (int?)hr : null;
            var temp = TryReadFloat(unitEl, "temp", out var t) ? t : 0f;
            var dryTime = TryReadInt(unitEl, "dry_time", out var dt) ? dt : 0;

            var amsUnit = new AMS(id, humidity, temp, humidityRaw, dryTime);
            if (unitEl.TryGetProperty("tray", out var traysArr) && traysArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var trayEl in traysArr.EnumerateArray())
                {
                    var tray = FilamentTray.FromJsonElement(trayEl);
                    amsUnit.SetFilamentTray(tray, tray.Id);
                }
            }

            units.Add(amsUnit);
        }

        return new AmsState(units, current.ExternalSpool, activeTray, targetTray);
    }

    private static HealthState CheckCommandFailure(HealthState health, JsonElement el)
    {
        var result = ReadStr(el, "result");
        if (!string.Equals(result, "fail", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(result, "failed", StringComparison.OrdinalIgnoreCase))
        {
            return health;
        }

        var reason = ReadStr(el, "reason");
        var isAuthControl = reason.Contains("permission", StringComparison.OrdinalIgnoreCase) ||
                            reason.Contains("auth", StringComparison.OrdinalIgnoreCase) ||
                            reason.Contains("security", StringComparison.OrdinalIgnoreCase) ||
                            reason.Contains("denied", StringComparison.OrdinalIgnoreCase);

        return health with
        {
            WriteControlRejected = health.WriteControlRejected || isAuthControl,
            LastCommandErrorReason = string.IsNullOrWhiteSpace(reason) ? "Command failed" : reason
        };
    }

    private static bool TryReadExtruderTemperatures(JsonElement item, out float currentTemp, out float targetTemp)
    {
        currentTemp = 0f;
        targetTemp = 0f;

        if (TryReadInt(item, "temp", out var packedTemp))
        {
            var rawCur = (short)(packedTemp & 0xFFFF);
            var rawTar = (short)((packedTemp >> 16) & 0xFFFF);
            currentTemp = rawCur < 0 ? 0f : rawCur;
            targetTemp = rawTar < 0 ? 0f : rawTar;
            return true;
        }

        if (TryReadFloat(item, "temp", out var floatTemp))
        {
            currentTemp = floatTemp < 0f ? 0f : floatTemp;
            targetTemp = 0f;
            return true;
        }

        return false;
    }

    private static bool TryReadWifiSignalDbm(JsonElement el, out int rssi)
    {
        rssi = 0;
        var raw = ReadStr(el, "wifi_signal");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var cleaned = raw.Replace("dBm", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        return int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out rssi);
    }

    private static string ReadStr(JsonElement el, string key)
    {
        if (!el.TryGetProperty(key, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return string.Empty;
        }

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() ?? string.Empty : prop.ToString();
    }

    private static bool TryReadInt(JsonElement el, string key, out int value)
    {
        value = 0;
        if (!el.TryGetProperty(key, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return false;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out value))
        {
            return true;
        }

        return prop.ValueKind == JsonValueKind.String &&
               int.TryParse(prop.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryReadLong(JsonElement el, string key, out long value)
    {
        value = 0;
        if (!el.TryGetProperty(key, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return false;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out value))
        {
            return true;
        }

        return prop.ValueKind == JsonValueKind.String &&
               long.TryParse(prop.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryReadFloat(JsonElement el, string key, out float value)
    {
        value = 0f;
        if (!el.TryGetProperty(key, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return false;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetSingle(out value))
        {
            return true;
        }

        return prop.ValueKind == JsonValueKind.String &&
               float.TryParse(prop.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}

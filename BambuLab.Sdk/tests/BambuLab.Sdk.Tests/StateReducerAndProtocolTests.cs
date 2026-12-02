using System.Text.Json;
using BambuLab.Sdk.Mqtt;
using Xunit;

namespace BambuLab.Sdk.Tests;

public class StateReducerAndProtocolTests
{
    [Fact]
    public void Reducer_MergesIncrementalPayloads_ParsesAmsUnknownFilamentsFansHmsAndAuthControl()
    {
        var reducer = new BambuStateReducer("01P00A391800001");
        Assert.Equal(PrinterModel.P1S, reducer.Snapshot.Info.Model);
        Assert.Equal(CameraStreamType.Port6000Jpeg, reducer.Snapshot.Info.Capabilities.CameraType);

        using var infoDoc = JsonDocument.Parse("""
        {
          "info": {
            "command": "get_version",
            "module": [
              { "name": "ota", "sw_ver": "01.07.00.00", "hw_ver": "AP05" }
            ]
          }
        }
        """);
        var afterInfo = reducer.ApplyMessage(infoDoc.RootElement, out _);
        Assert.Equal("01.07.00.00", afterInfo.Info.FirmwareVersion);

        using var fullPrintDoc = JsonDocument.Parse("""
        {
          "print": {
            "gcode_state": "RUNNING",
            "stg_cur": 0,
            "mc_percent": 42,
            "mc_remaining_time": 85,
            "layer_num": 120,
            "total_layer_num": 300,
            "spd_lvl": 3,
            "spd_mag": 124,
            "bed_temper": 60.2,
            "bed_target_temper": 60.0,
            "nozzle_temper": 220.5,
            "nozzle_target_temper": 220.0,
            "cooling_fan_speed": "15",
            "big_fan1_speed": "9",
            "big_fan2_speed": "0",
            "wifi_signal": "-51dBm",
            "nozzle_type": "hardened_steel",
            "nozzle_diameter": "0.4",
            "s_obj": [3, 7],
            "lights_report": [
              { "node": "chamber_light", "mode": "on" }
            ],
            "ams": {
              "tray_now": "0",
              "ams": [
                {
                  "id": "0",
                  "humidity": "4",
                  "humidity_raw": "32",
                  "temp": "26.4",
                  "tray": [
                    {
                      "id": "0",
                      "tray_info_idx": "GFA00",
                      "tray_type": "PLA",
                      "tray_color": "00AE42FF",
                      "nozzle_temp_min": "190",
                      "nozzle_temp_max": "240",
                      "remain": 75
                    },
                    {
                      "id": "1",
                      "tray_info_idx": "CUSTOM999",
                      "tray_type": "PPA-CF",
                      "tray_color": "112233FF",
                      "nozzle_temp_min": 280,
                      "nozzle_temp_max": 310,
                      "remain": -1
                    }
                  ]
                }
              ]
            },
            "vt_tray": {
              "id": "254",
              "tray_info_idx": "GFU01",
              "tray_type": "TPU",
              "tray_color": "FFFFFFFF",
              "nozzle_temp_min": "200",
              "nozzle_temp_max": "250"
            },
            "hms": [
              { "attr": 50331904, "code": 65543 }
            ],
            "home_flag": 8389376
          }
        }
        """);

        var state = reducer.ApplyMessage(fullPrintDoc.RootElement, out _);
        Assert.Equal(GcodeStateEnum.RUNNING, state.PrintJob.GcodeState);
        Assert.Equal(PrintStatusEnum.PRINTING, state.PrintJob.CurrentStage);
        Assert.Equal(42, state.PrintJob.ProgressPercent);
        Assert.Equal(PrintSpeedEnum.Sport, state.PrintJob.SpeedLevel);
        Assert.Equal(100, state.Fans.PartCoolingPercent);
        Assert.Equal(60, state.Fans.AuxiliaryPercent);
        Assert.Equal(-51, state.Info.WifiSignalDbm);
        Assert.Equal(LightStateEnum.On, state.LightsAndCamera.ChamberLight);
        Assert.Equal(new[] { 3, 7 }, state.PrintJob.SkippedObjectIds);

        Assert.Single(state.Ams.Units);
        var tray0 = state.Ams.Units[0].GetFilamentTray(0)!;
        Assert.Equal(FilamentEnum.BAMBU_PLA_Basic, tray0.Filament);
        Assert.Equal(75, tray0.RemainPercent);

        var tray1 = state.Ams.Units[0].GetFilamentTray(1)!;
        Assert.Equal(FilamentEnum.Unknown, tray1.Filament);
        Assert.Null(tray1.RemainPercent);

        Assert.NotNull(state.Ams.ExternalSpool);
        Assert.Equal(FilamentEnum.BAMBU_TPU_95A, state.Ams.ExternalSpool!.Filament);
        Assert.Single(state.Health.HmsErrors);
        Assert.StartsWith("HMS_", state.Health.HmsErrors[0].FormattedCode);
        Assert.True(state.Health.IsDoorOpen);
        Assert.True(state.Health.HasSdCard);

        // Incremental delta update preserves previous values while updating nozzle temp & detecting Firmware Auth Control failure
        using var deltaDoc = JsonDocument.Parse("""
        {
          "print": {
            "nozzle_temper": 221.0,
            "result": "fail",
            "reason": "PERMISSION_DENIED_BY_AUTHORIZATION_CONTROL"
          }
        }
        """);

        var afterDelta = reducer.ApplyMessage(deltaDoc.RootElement, out _);
        Assert.Equal(221.0f, afterDelta.Temperatures.NozzleTemp);
        Assert.Equal(60.2f, afterDelta.Temperatures.BedTemp); // Preserved from previous snapshot!
        Assert.True(afterDelta.Health.WriteControlRejected);
    }

    [Fact]
    public void Commands_And_PrinterConnectionModes_GenerateValidProtocolPayloads()
    {
        var speedCmd = Commands.BuildPrintSpeed(PrintSpeedEnum.Ludicrous, sequenceId: 7);
        Assert.Contains("\"param\":\"4\"", speedCmd);
        Assert.Contains("\"sequence_id\":\"7\"", speedCmd);

        var skipCmd = Commands.BuildSkipObjects(new[] { 9, 2, 9 }, sequenceId: 8);
        Assert.Contains("\"command\":\"skip_objects\"", skipCmd);
        Assert.Contains("[2,9]", skipCmd);

        // Pure Cloud printer does NOT expose broken FTPS to us.mqtt.bambulab.com
        var pureCloud = new PublicCloudPrinter("token", "00M09A35010001", "u_12345");
        Assert.Equal(BambuConnectionMode.Cloud, pureCloud.ConnectionMode);
        Assert.False(pureCloud.CanUseLocalFtps);
        Assert.False(pureCloud.CanUseLocalCamera);

        // Hybrid Cloud printer with LAN IP + AccessCode enables both FTPS and X1C RTSPS URL
        var hybrid = new PublicCloudPrinter("token", "00M09A35010001", "u_12345", "192.168.1.88", "12345678");
        Assert.Equal(BambuConnectionMode.Hybrid, hybrid.ConnectionMode);
        Assert.True(hybrid.CanUseLocalFtps);
        var cam = hybrid.GetCameraDescriptor();
        Assert.Equal(CameraStreamType.Rtsps, cam.StreamType);
        Assert.True(cam.IsAvailable);
        Assert.Equal("rtsps://bblp:12345678@192.168.1.88:322/streaming/live/1", cam.RtspsUrl);

        // H2 series model detection (H2S: 093/O1S, H2C: 31B/O1C/O1C2, H2D Pro: 239/O1E)
        Assert.Equal(PrinterModel.H2S, PrinterModelDetector.Detect("09300A12345678"));
        Assert.Equal(PrinterModel.H2S, PrinterModelDetector.Detect(null, "O1S"));
        Assert.False(PrinterModelDetector.GetCapabilities(PrinterModel.H2S).SupportsDualExtruder);
        Assert.Equal(CameraStreamType.Rtsps, PrinterModelDetector.GetCapabilities(PrinterModel.H2S).CameraType);

        Assert.Equal(PrinterModel.H2C, PrinterModelDetector.Detect("31B00A12345678"));
        Assert.Equal(PrinterModel.H2C, PrinterModelDetector.Detect(null, "O1C2"));
        Assert.True(PrinterModelDetector.GetCapabilities(PrinterModel.H2C).SupportsDualExtruder);
        Assert.Equal(CameraStreamType.Rtsps, PrinterModelDetector.GetCapabilities(PrinterModel.H2C).CameraType);

        Assert.Equal(PrinterModel.H2DPro, PrinterModelDetector.Detect("23900A12345678"));
        Assert.Equal(PrinterModel.H2DPro, PrinterModelDetector.Detect(null, "O1E"));

        // Verify strict ha-bambulab payload shapes
        Assert.Equal("{\"pushing\":{\"sequence_id\":\"0\",\"command\":\"pushall\"}}", Commands.BuildPushAll(0));
        Assert.Equal("{\"pushing\":{\"sequence_id\":\"0\",\"command\":\"start\"}}", Commands.BuildStartPush(0));

        var p1Proj = Commands.BuildStartProjectFile("benchy.3mf", plateNumber: 1, bedLeveling: true, flowCalibration: false, model: PrinterModel.P1S);
        Assert.Contains("\"url\":\"file:///sdcard/benchy.3mf\"", p1Proj);
        Assert.Contains("\"auto_bed_leveling\":1", p1Proj);
        Assert.Contains("\"extrude_cali_flag\":0", p1Proj);

        var h2sProj = Commands.BuildStartProjectFile("benchy.3mf", plateNumber: 2, bedLeveling: true, flowCalibration: true, model: PrinterModel.H2S);
        Assert.Contains("\"url\":\"ftp:///benchy.3mf\"", h2sProj);
        Assert.Contains("\"param\":\"Metadata/plate_2.gcode\"", h2sProj);
        Assert.Contains("\"extrude_cali_flag\":1", h2sProj);

        var switchAms = Commands.BuildChangeFilament(targetTray: 5, currentTemp: 0, targetTemp: 220);
        Assert.Contains("\"ams_id\":1", switchAms);
        Assert.Contains("\"slot_id\":1", switchAms);

        var a1MoveY = Commands.BuildMoveAxisGcode(AxisType.Y, 10, PrinterModel.A1);
        Assert.Contains("M1002 push_ref_mode", a1MoveY);
        Assert.Contains("G1 Y-10.0 F3000", a1MoveY);

        // Verify print.fun MQTT signature requirement detection (dev mode off vs dev mode on)
        var h2Reducer = new BambuStateReducer("09300A12345678");
        using var sigRequiredDoc = JsonDocument.Parse("""{"print":{"fun":"3EC1AFFF9CFF"}}""");
        var snapLocked = h2Reducer.ApplyMessage(sigRequiredDoc.RootElement, out _);
        Assert.True(snapLocked.Health.MqttSignatureRequired);

        using var devModeDoc = JsonDocument.Parse("""{"print":{"fun":"3EC18FFF9CFF"}}""");
        var snapUnlocked = h2Reducer.ApplyMessage(devModeDoc.RootElement, out _);
        Assert.False(snapUnlocked.Health.MqttSignatureRequired);
    }

    [Fact]
    public async System.Threading.Tasks.Task Watchdog_And_CloudDisconnectEvents_MatchHaBambulabLifecycle()
    {
        await using var client = new TestableMqttClient("09300A12345678", offlineSeconds: 60);
        var onlineTransitions = new System.Collections.Generic.List<bool>();
        client.OnPrinterOnlineStateChangedAsync += state =>
        {
            onlineTransitions.Add(state);
            return System.Threading.Tasks.Task.CompletedTask;
        };

        // 1. Cloud MQTT broker connected, but powered-off printer has sent zero reports -> IsPrinterOnline MUST be false!
        Assert.True(client.IsConnected);
        Assert.False(client.IsPrinterOnline);
        Assert.Null(client.CurrentSnapshot.Info.LastReportAtUtc);

        // 2. Printer boots up and sends a telemetry packet -> IsPrinterOnline becomes true
        var t0 = System.DateTimeOffset.UtcNow;
        await client.SimulateIncomingReportAsync("""{"print":{"nozzle_temper":25.4,"bed_temper":24.1,"gcode_state":"IDLE"}}""", t0);
        Assert.True(client.IsPrinterOnline);
        Assert.NotNull(client.CurrentSnapshot.Info.LastReportAtUtc);
        Assert.Equal(new[] { true }, onlineTransitions);
        client.SentPayloads.Clear();

        // 3. After 61s of silence (>= 60s watchdog threshold), marks offline and sends START_PUSH
        await client.EvaluateWatchdogAsync(t0.AddSeconds(61));
        Assert.True(client.IsConnected);
        Assert.False(client.IsPrinterOnline);
        Assert.Equal(new[] { true, false }, onlineTransitions);
        Assert.Single(client.SentPayloads);
        Assert.Equal("{\"pushing\":{\"sequence_id\":\"0\",\"command\":\"start\"}}", client.SentPayloads[0]);

        // 4. Printer powers back on later -> transitions back to online and requests full refresh
        client.SentPayloads.Clear();
        await client.SimulateIncomingReportAsync("""{"print":{"wifi_signal":"-48dBm"}}""", t0.AddSeconds(120));
        Assert.True(client.IsPrinterOnline);
        Assert.Equal(new[] { true, false, true }, onlineTransitions);
        Assert.Contains(client.SentPayloads, p => p.Contains("\"pushall\""));

        // 5. Cloud MQTT feed client.disconnected event immediately marks printer offline (does NOT treat event as heartbeat!)
        await client.SimulateIncomingReportAsync("""{"event":{"event":"client.disconnected"}}""", t0.AddSeconds(125));
        Assert.False(client.IsPrinterOnline);
        Assert.Equal(new[] { true, false, true, false }, onlineTransitions);
    }

    private sealed class TestableMqttClient : BambuLabMqttClient
    {
        public System.Collections.Generic.List<string> SentPayloads { get; } = new();
        public override bool IsConnected => true;

        public TestableMqttClient(string serial, int offlineSeconds)
            : base("cn.mqtt.bambulab.com", "token", serial, "u_10001", watchdogOfflineTimeoutSeconds: offlineSeconds)
        {
        }

        protected override System.Threading.Tasks.Task<bool> PublishRawAsync(string jsonPayload, System.Threading.CancellationToken cancellationToken)
        {
            SentPayloads.Add(jsonPayload);
            return System.Threading.Tasks.Task.FromResult(true);
        }

        public async System.Threading.Tasks.Task SimulateIncomingReportAsync(string json, System.DateTimeOffset receivedAtUtc)
        {
            using var doc = JsonDocument.Parse(json);
            await ProcessReportPayloadAsync(doc.RootElement, receivedAtUtc);
        }
    }
}

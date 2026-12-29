# `BambuLab.Sdk` — Protocols, API Details & Invariants

Source root: `BambuLab.Sdk/src/BambuLab.Sdk/BambuLab/Sdk/`

---

## 1. Model Detection & Capability Matrix (`PrinterModelDetector.cs`)

Detection precedence: `serial[0..3]` -> `modelCode` -> `productName` substring fallback.

| Model | Serial Prefix | Model Code(s) | Camera | `pushall` Throttle | Active Chamber Heater | Dual Extruder | Secondary Light |
|---|---|---|---|---|---|---|---|
| `X1` | `00W` | `BL-P002` | `Rtsps` | No | No | No | No |
| `X1C` | `00M` | `BL-P001` | `Rtsps` | No | No | No | No |
| `X1E` | `03W` | `C13` | `Rtsps` | No | Yes | No | No |
| `X2D` | `20P` | `O2D`, `X2D` | `Rtsps` | No | Yes | Yes | No |
| `P1P` | `01S` | `C11` | `Port6000Jpeg` | Yes (60s) | No | No | No |
| `P1S` | `01P` | `C12` | `Port6000Jpeg` | Yes (60s) | No | No | No |
| `P2S` | `22E` | `N7`, `P2S` | `Rtsps` | No | No | No | No |
| `A1` | `039` | `N2S` | `Port6000Jpeg` | Yes (60s) | No | No | No |
| `A1Mini` | `030` | `N1` | `Port6000Jpeg` | Yes (60s) | No | No | No |
| `H2D` | `094` | `O1D`, `H2D` | `Rtsps` | No | Yes | Yes | Yes |
| `H2DPro` | `239` | `O1E`, `H2D_PRO` | `Rtsps` | No | Yes | Yes | Yes |
| `H2S` | `093` | `O1S`, `H2S` | `Rtsps` | No | Yes | **No** | Yes |
| `H2C` | `31B` | `O1C`, `O1C2`, `H2C` | `Rtsps` | No | Yes | Yes | Yes |
| `Unknown` | — | — | `Port6000Jpeg` | Yes (60s) | No | No | No |

---

## 2. Cloud HTTP Protocol (`BambuLab.Sdk.Http`)

- **Endpoints (`BambuLabUrls`)**:
  - API domains: `https://api.bambulab.cn/` (`China`), `https://api.bambulab.com/` (`Global`).
  - MQTT brokers: `cn.mqtt.bambulab.com` (`China`), `us.mqtt.bambulab.com` (`Global`).
  - Slicer headers injected on every request: `User-Agent: bambu_network_agent/01.09.05.01`, `X-BBL-Client-Name: OrcaSlicer`, `X-BBL-Client-Type: slicer`, `X-BBL-Client-Version: 01.09.05.51`, `Accept: application/json`.
- **Auth Flows (`BambuLabCloudRequester`)**:
  1. `LoginWithPasswordAsync`: `POST v1/user-service/user/login` `{account, password, apiError:""}`.
     - Immediate `accessToken` -> `Succeeded`.
     - `loginType == "verifyCode"` -> optionally sends code (`autoRequestEmailCodeWhenRequired = true`): email (`@`) -> `v1/user-service/user/sendemail/code` (`{email, type:"codeLogin"}`), phone -> `v1/user-service/user/sendsmscode` (`{phone, type:"codeLogin"}`). Complete via `LoginWithVerificationCodeAsync` (`{account, code}`).
     - `loginType == "tfa"` or non-empty `tfaKey` -> returns `TwoFactorRequired` + `TfaKey`. Complete via `LoginWithTfaCodeAsync(tfaKey, tfaCode)` -> `POST https://bambulab.{cn|com}/api/sign-in/tfa` -> `LoginWithTokenAsync`.
  2. `LoginWithTokenAsync`: validates via `GET v1/design-user-service/my/preference` (extracting `u_{uid}`); falls back to non-expired JWT `username` claim if preference call fails.
  3. `AccessTokenData.IsExpired()`: 1-minute safety buffer before expiry (`ExpiresAtUtc` -> JWT `exp` -> `UtcNow + ExpiresIn` -> `UtcNow + 30d`).
- **Queries**:
  - `GetBoundDevicesAsync`: `GET v1/iot-service/api/user/bind` (checks `message == "success"`, returns `CloudDeviceInfo` including `dev_access_code`).
  - `GetPrintTasksAsync(deviceId?, limit=20)`: `GET v1/user-service/my/task`.
  - `GetSlicerSettingsAsync(version="01.09.05.51")`: returns disposable `JsonDocument` (caller must dispose).
- **Ownership**: `BambuLabCloudRequester.Dispose()` disposes `HttpClient` only when created internally (`_ownsHttpClient`).

---

## 3. MQTT Transport & `BambuStateReducer` (`BambuLab.Sdk.Mqtt` / `Models`)

- **Transport (`BambuLabMQTTClient.cs`, class `BambuLabMqttClient`)**:
  - MQTT v3.1.1, clean session, KeepAlive `30s`, ClientId `ha-bambulab-net-{Guid:N}`, TLS `8883` (`CertificateValidationHandler = _ => true`).
  - Topics: publish `device/{serial}/request`, subscribe `device/{serial}/report`.
  - On connect: sets `IsOnline = false`, subscribes, sends forced `get_version` + `pushall`, starts 5s watchdog loop.
  - Cloud event envelopes: `{"event":{"event":"client.disconnected"}}` marks offline without touching `_lastMessageTicksUtc`; `{"event":{"event":"client.connected"}}` triggers forced `pushall`.
  - Reconnect backoff (`!_intentionalDisconnect && AutoReconnect`): `2s -> 4s -> 8s -> 16s -> 30s` capped at `30s`.
  - Concurrency note: `_lastMessageTicksUtc` & `_watchdogCts` use `Interlocked`, `_firstReportTcs`/`_intentionalDisconnect` are `volatile`, but `ConnectAsync`/`DisconnectAsync` are not externally lock-serialized.
- **State Reduction (`BambuStateReducer`)**:
  - Thread-safe (`lock (_sync)`) incremental merge of `info`, `system`, and `print` envelopes into immutable `PrinterStateSnapshot` records (`with`-expressions); `AMS`/`FilamentTray` instances are mutable classes recreated per `ams` payload.
  - Packed temperatures:
    - `device.ctc.info.temp` (or `print.ctc.info.temp`): if `> 256`, low 16 bits = `ChamberTemp`, high 16 bits = `ChamberTargetTemp`.
    - `device.extruder.info[0..1].temp`: low 16 bits = current nozzle temp, high 16 bits = target temp (dual extruder).
  - Fans (`cooling_fan_speed`, `big_fan1_speed`, `big_fan2_speed`, `heatbreak_fan_speed`): raw gear `0..15` converted to nearest 10% (`0..100`).
  - `ams`: parses `tray_now`, `tray_tar`, `ams[]`, and external spool from `vt_tray` (fallback `vir_slot[0]`); negative `remain` -> `null`.
  - `hms`: `HMS_{attr>>16:X4}_{attr&FFFF:X4}_{code>>16:X4}_{code&FFFF:X4}`, `Module = (attr >> 24) & 0xFF`, `Severity = (code >> 16) & 0xFFFF`.
  - `home_flag`: `IsDoorOpen = (homeFlag & 0x00800000L) != 0`, `HasSdCard = ((homeFlag >> 8) & 0x3L) != 0`.
  - Command failure detection: `result == "fail"|"failed"` with `reason` matching `permission|auth|security|denied` sets `Health.WriteControlRejected = true`.
  - Currently unpopulated snapshot fields: `PrintJobState.PlateNumber`, `PrintJobState.PrintableObjects`, `HealthState.IsLanOnlyMode`.
  - `stg_cur == -1` maps to `PrintStatusEnum.UNKNOWN` (`IDLE` is `255`).

---

## 4. Command Builders, FTPS, Camera & `.3mf`

- **Thermal & Fan Commands (`Printer.cs` / `Commands.cs`)**:
  - `SetFanSpeedAsync`: rounds percent to nearest 10%, `Math.Ceiling(255.0 * rounded / 100.0)`, sends `M106 P{(int)fanType} S{pwm}\n`.
  - `SetChamberTemperatureAsync`: clamps `0..70`; `X1E` sends `M141 S{t}\n`; other models prepend `M145 P1\n` when `t > 40`, else append `M145 P0\n`.
  - `BuildMoveAxisGcode`: wraps moves in `M211 S / M211 X1 Y1 Z1 / M1002 push_ref_mode / G91 / G1 ... / M1002 pop_ref_mode / M211 R`.
- **Implicit FTPS (`BambuLabFtpClient`)**:
  - Port `990`, `FtpEncryptionMode.Implicit`, `DataConnectionEncryption = true`, `PASV`, `ValidateAnyCertificate = true`, `BouncyCastleFtpStream` with `RequireSessionResumption = true` & `AllowLegacyResumption = true`.
  - Opens a fresh `AsyncFtpClient` per operation (`ConnectTimeout=15s`, `ReadTimeout=30s`) and disconnects in `finally`.
- **Camera (`BambuLab.Sdk.Camera`)**:
  - **Port 6000 (`BambuPort6000CameraClient`)**: `TcpClient` + `SslStream` (accept any cert). 80-byte LE auth packet: `[0x40u, 0x3000u, 0u, 0u]` + 32B padded ASCII username (`"bblp"`) + 32B padded ASCII access code. Each frame has a 16-byte header (bytes `0..3` = LE `int32 payloadSize`, validated `4 < size <= 10MB`) followed by JPEG bytes verified for SOI `0xFF 0xD8`. `CaptureSnapshotAsync` closes immediately after 1 frame. Note: `StreamCameraFramesAsync` does not explicitly guard `CameraStreamType == Port6000Jpeg` (unlike `CaptureSnapshotAsync`).
  - **Port 322 RTSPS (`GetCameraDescriptor`)**: prefers MQTT-reported `LightsAndCamera.RtspUrl`, else constructs `rtsps://bblp:{Uri.EscapeDataString(LanAccessCode)}@{LanIpAddress}:322/streaming/live/1`.
- **`.3mf` Packaging (`ThreeMfPackageReader`)**:
  - Pure BCL `ZipArchive(..., leaveOpen: true)` + `XDocument`. Reads `Metadata/slice_info.config` (`<plate>`, `<filament>`), discovers `Metadata/plate_{N}.*`, verifies `Metadata/plate_{N}.gcode`, and extracts `Metadata/plate_{N}.png`.

---

## 5. Exception Codes & Secret Masking

- **`ErrorCodes` (`BambuLab.Sdk.Exceptions`)**:
  - `MQTTClient`: `ClientIsNotConnected` (`:0002`), `CommandRejectedByAuthorizationControl` (`:0003`), `PublishFailed` (`:0004`).
  - `Http`: `HttpRequestFailed` (`:0001`), `LoginFailed` (`:0002`), `ApiRequestFailed` (`:0003`), `VerificationCodeRequired` (`:0004`), `TwoFactorRequired` (`:0005`), `InvalidAccessToken` (`:0006`).
  - `Ftp`: `LanConfigurationRequired` (`:0001`), `OperationFailed` (`:0002`).
  - `Camera`: `LanConfigurationRequired` (`:0001`), `UnsupportedStreamType` (`:0002`), `StreamAuthenticationFailed` (`:0003`), `InvalidFrameReceived` (`:0004`).
- **`BambuSensitiveDataMasker`**:
  - Normalizes JSON keys (strips `_`/`-`, lowercase): token keys (`accesstoken`, `refreshtoken`, `token`, `idtoken`, `tfakey`, ...) -> `first4****last4` (>16 chars) else `******`; secret keys (`password`, `tfacode`, `verificationcode`, `devaccesscode`, `accesscode`, `ttcode`, ...) -> `******`; `"code"` masked only on `isRequest == true`.
  - Redacts `Authorization`/`Proxy-Authorization`/`Cookie`/`Set-Cookie`, URI userinfo/query secrets (`http/https/rtsp/rtsps`), inline JWTs, and truncates at `16_384` chars.

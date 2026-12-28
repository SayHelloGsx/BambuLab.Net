---
name: bambulab-sdk
description: "Develop, debug, extend, or integrate `BambuLab.Sdk` (`BambuLab.Sdk/`), the standalone multi-target `.NET` (`net8.0;net10.0;net11.0`) library for Bambu Lab 3D printers. Use whenever working on Bambu Cloud HTTP auth (China/Global regions, email/SMS verifyCode, TOTP 2FA, AccessToken, `u_{uid}`), LAN/Cloud/Hybrid MQTT transport and `BambuStateReducer`, printer model detection (`X1`/`P1`/`P2S`/`A1`/`H2` series), `Commands` JSON/G-code builders, Authorization Control (`print.fun` / `flag3`), implicit FTPS (`BouncyCastleFtpStream`), Port 6000 JPEG / Port 322 RTSPS cameras, `.3mf` package parsing, `BambuSensitiveDataMasker`, or the `BambuLab.Sdk` tests and console examples."
metadata:
  short-description: Standalone Bambu Lab printer .NET SDK
---

# `BambuLab.Sdk` Handover Guide

`BambuLab.Sdk` is a standalone, pure `.NET` communication library for Bambu Lab 3D printers aligned with [greghesp/ha-bambulab](https://github.com/greghesp/ha-bambulab) (`pybambu`). It has **zero ABP dependencies** and depends only on `MQTTnet` (`5.0.1.1416`), `FluentFTP` (`52.1.0`), and `FluentFTP.BouncyCastle` (`1.0.0`).

Root directory: `BambuLab.Sdk/` (inherits repo-root `common.props`: `LangVersion=latest`, `Version=0.1.0`, `NoWarn=CS1591`).

## Project Inventory

| Project | Path | TFMs | Packages / Refs | Notes |
|---|---|---|---|---|
| `BambuLab.Sdk` | `BambuLab.Sdk/src/BambuLab.Sdk/BambuLab.Sdk.csproj` | `net8.0;net10.0;net11.0` | `MQTTnet` `5.0.1.1416`, `FluentFTP` `52.1.0`, `FluentFTP.BouncyCastle` `1.0.0` | `<RootNamespace>` empty (source under `BambuLab/Sdk/`), `GenerateDocumentationFile=true`, `Nullable=enable`, **`ImplicitUsings` is OFF** (write explicit `using`s). Referenced by `Gsx.BambuLabPrinter.Application`. |
| `BambuLab.Sdk.Tests` | `BambuLab.Sdk/tests/BambuLab.Sdk.Tests/BambuLab.Sdk.Tests.csproj` | `net11.0` | `xUnit` `2.9.3`, `Microsoft.NET.Test.Sdk` `17.14.1` -> `BambuLab.Sdk` | Included only in `BambuLab.Sdk/BambuLab.Sdk.sln` (not in `Gsx.BambuLabPrinter.sln`). |
| `BambuLab.Sdk.ExampleConsole` | `BambuLab.Sdk/examples/BambuLab.Sdk.ExampleConsole/BambuLab.Sdk.ExampleConsole.csproj` | `net11.0` | `BambuLab.Sdk` | Interactive cloud login & telemetry sample. |
| `BambuLab.Sdk.MiHomeNotification` | `BambuLab.Sdk/examples/BambuLab.Sdk.MiHomeNotification/BambuLab.Sdk.MiHomeNotification.csproj` | `net11.0` | `BambuLab.Sdk`, external `MiHome.Net` `1.0.0` (NOT workspace `MiHome.Sdk`) | Legacy sample using `LoginAsync` (throws on 2FA/verifyCode challenges). |

## Architecture & Entry Points

All library source lives under `BambuLab.Sdk/src/BambuLab.Sdk/BambuLab/Sdk/`:

- **Top-level client facade (`BambuLab.Sdk`)**:
  - `BambuPrinterOptions` (`ForLan(...)`, `ForCloud(...)`) configures `BambuConnectionMode` (`Lan`, `Cloud`, `Hybrid` — automatically `Hybrid` when cloud options include both `lanIpAddress` and `lanAccessCode`).
  - `BambuPrinterClient : Printer` (sealed preferred entry point; implements `IPrinter : IPrinterReader, IPrinterOperator, IAsyncDisposable`). Legacy convenience subclasses: `LocalPrinter`, `ChinaCloudPrinter`, `PublicCloudPrinter`.
  - `PrinterModelDetector.Detect(serial, modelCode?, productName?)` & `GetCapabilities(model)` classify 12 models (`X1`, `X1C`, `X1E`, `P1P`, `P1S`, `P2S`, `A1`, `A1Mini`, `H2D`, `H2DPro`, `H2S`, `H2C`) and drive camera type, `pushall` throttling, chamber heater, dual extruder, and secondary chamber light flags.
  - `Commands`: static JSON & G-code command builders; `FilamentCatalog` & `FilamentEnum` (41 filament profiles).
- **Cloud HTTP (`BambuLab.Sdk.Http`)**: `BambuLabCloudRequester.Create(BambuCloudRegion, HttpClient?)` (`PublicBambuLabCloudRequester` / `ChinaBambuLabCloudRequester`), `BambuLabUrls`, `AccessTokenData`, `BambuSensitiveDataMasker`.
- **MQTT & State (`BambuLab.Sdk.Mqtt` / `BambuLab.Sdk.Models`)**: `BambuLabMqttClient` (file name `BambuLabMQTTClient.cs`), `BambuStateReducer`, immutable `PrinterStateSnapshot` tree (`DeviceInfoState`, `TemperatureState`, `FanState`, `PrintJobState`, `AmsState`, `LightAndCameraState`, `HealthState`).
- **Local FTPS (`BambuLab.Sdk.Ftp`)**: `BambuLabFtpClient` (implicit TLS port `990` over `BouncyCastleFtpStream`).
- **Camera (`BambuLab.Sdk.Camera`)**: `BambuPort6000CameraClient` (P1/A1 binary TLS JPEG frames) and `CameraStreamDescriptor` (X1/P2S/H2 RTSPS port `322`).
- **Packaging (`BambuLab.Sdk.Packaging`)**: `ThreeMfPackageReader` (pure BCL ZIP + XML metadata & plate PNG extractor).
- **Errors, JSON & Logging (`Exceptions`, `Json`, `Logging`)**: `BambuLabSdkException` hierarchy (`Http`, `MQTT`, `Ftp`, `Camera`) with `ErrorCodes.*`, `DefaultJsonSerializer`, `IBambuSdkLogger`.

Read [protocols, API reference, and gotchas](./references/protocols-and-api.md) whenever modifying Cloud auth, MQTT state reduction, command JSON/G-code, FTPS, camera framing, `.3mf` parsing, or secret masking.

## Critical Invariants & Gotchas

1. **Multi-target & Explicit Usings**: `BambuLab.Sdk.csproj` targets `net8.0;net10.0;net11.0` without `ImplicitUsings`. Do not introduce `.NET 10/11`-only BCL APIs without `#if` guards, and include explicit `using` statements in every file.
2. **LAN MQTT TLS 1.2 Cap**: When `MqttUserName == "bblp"` (LAN), `BambuLabMqttClient` pins `SslProtocols.Tls12` (local firmware such as P2S can stall on TLS 1.3 ClientHello). Cloud uses `Tls12 | Tls13`.
3. **FTPS TLS Session Resumption**: `BambuLabFtpClient` MUST keep `CustomStream = typeof(BouncyCastleFtpStream)` with `RequireSessionResumption = true` and `AllowLegacyResumption = true` (Bambu's embedded vsftpd rejects passive data connections without TLS session reuse).
4. **Firmware Authorization Control**: `BambuStateReducer` sets `Health.MqttSignatureRequired = true` on `print.fun` bit `0x20000000UL`, `print.flag3` bit `0x00000010`, or `HMS_0500_0500_0001_0007`. `Printer.EnsureWriteControlAllowed()` blocks write commands with `ErrorCodes.MQTTClient.CommandRejectedByAuthorizationControl` — chamber lighting intentionally bypasses this check.
5. **TFA Apex Domain**: `LoginWithTfaCodeAsync` posts to `https://bambulab.cn/api/sign-in/tfa` or `https://bambulab.com/api/sign-in/tfa` (apex domain, **not** `api.bambulab.*`).
6. **`pushall` Throttling & Watchdog**: `P1P`, `P1S`, `A1`, `A1Mini`, and `Unknown` enforce a 60s cooldown on non-forced `RequestFullRefreshAsync`. After `WatchdogOfflineTimeoutSeconds` (default 60s, min 10s) of telemetry silence, the watchdog marks the printer offline and sends `START_PUSH`.
7. **Known Protocol Quirks**:
   - `BuildStartProjectFile` emits `file:///sdcard/{file}` on legacy models (`X1*`, `P1*`, `A1*`) and `ftp:///{file}` on `P2S`, `H2*`, and `Unknown` (and uses integer `sequence_id`, unlike string `sequence_id` elsewhere).
   - `BuildMoveAxisGcode` inverts Y and Z deltas for bed-slingers (`A1`, `A1Mini`); `MoveAxisAsync` lowers default feedrate from `3000` to `900` on Z axis.
   - `UnloadFilamentSpoolAsync` always sends `target=255, ams_id=255, slot_id=255, tar_temp=0` (ignores `targetTemp`).
   - `BambuSensitiveDataMasker` is opt-in (not auto-wired inside `BambuLabCloudRequester`; callers like `Gsx.BambuLabPrinter.Application` attach it via `DelegatingHandler`). Context-sensitive key `"code"` is masked on requests (`isRequest: true`) and preserved on responses (`isRequest: false`).

## Build, Test & Verification

```bash
dotnet build BambuLab.Sdk/BambuLab.Sdk.sln
dotnet test BambuLab.Sdk/BambuLab.Sdk.sln
```

Tests (`BambuLab.Sdk.Tests`, 10 `[Fact]` methods across 4 files) cover Cloud auth/2FA/SMS + secret masking (`CloudClientTests`), FTPS BouncyCastle configuration (`FtpClientTests`), `.3mf` parsing + Port 6000 auth/JPEG framing (`PackagingAndCameraTests`), and incremental `BambuStateReducer` + model capabilities + MQTT watchdog (`StateReducerAndProtocolTests`). If you change public contracts consumed by the ABP platform, also run `Gsx.BambuLabPrinter.EntityFrameworkCore.Tests`.

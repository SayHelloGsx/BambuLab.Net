---
name: mihome-sdk
description: "Develop, debug, extend, or integrate `MiHome.Sdk` (`MiHome.Sdk/`), the zero-dependency multi-target `.NET` (`net8.0;net10.0;net11.0`) SDK for Xiaomi Passport QR login, RC4-encrypted MIoT Cloud RPC, and XiaoAi smart speaker MIoT-Spec TTS resolution. Use whenever modifying `MiHomePassportClient`, `MiHomeCloudClient`, `MiHomeCrypto` / `Rc4Cipher`, `MiotSpecClient`, `MiHomeSensitiveDataMasker`, `MiHomeSession`, or `MiHome.Sdk.Tests`."
metadata:
  short-description: Zero-dependency Xiaomi MiHome / MIoT Cloud SDK
---

# `MiHome.Sdk` Handover Guide

`MiHome.Sdk` is a **zero-external-dependency**, stateless `.NET` library (`net8.0;net10.0;net11.0`) implementing Xiaomi Passport QR login, RC4-drop1024 MIoT Cloud RPC, and automatic `MIoT-Spec` XiaoAi speaker Text-to-Speech action resolution.

Root directory: `MiHome.Sdk/` (inherits repo-root `common.props`: `LangVersion=latest`, `Version=0.1.0`, `NoWarn=CS1591`).

## Project Inventory

There is **no standalone `.sln`** inside `MiHome.Sdk/`. Both projects are members of `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/Gsx.BambuLabPrinter.sln` (`sdk` and `test` folders), and `MiHome.Sdk` is consumed directly by `Gsx.MiHome.Application`.

| Project | Path | TFMs | Dependencies | Notes |
|---|---|---|---|---|
| `MiHome.Sdk` | `MiHome.Sdk/src/MiHome.Sdk/MiHome.Sdk.csproj` | `net8.0;net10.0;net11.0` | None (pure BCL) | `RootNamespace=MiHome.Sdk`, `Nullable=enable`, `ImplicitUsings=enable`, `GenerateDocumentationFile=true` |
| `MiHome.Sdk.Tests` | `MiHome.Sdk/tests/MiHome.Sdk.Tests/MiHome.Sdk.Tests.csproj` | `net11.0` | `xUnit` `2.9.3`, `Microsoft.NET.Test.Sdk` `17.14.1` -> `MiHome.Sdk` | 5 `[Fact]` tests in `MiHomeSdkTests.cs` |

## Public API & Namespace Map

Source root: `MiHome.Sdk/src/MiHome.Sdk/`:

- **`MiHome.Sdk` (Models & Exceptions)**:
  - `MiHomeSession`: sealed record (`XiaomiUserId`, `CUserId?`, `ServiceToken`, `Ssecurity`, `PassToken?`, `DeviceId`, `ExpiresAtUtc?`); `IsExpired(DateTime nowUtc)` applies a **2-minute safety buffer** (`exp <= nowUtc.AddMinutes(2)`, returns `false` if `ExpiresAtUtc` is `null`).
  - `MiHomeQrLoginTicket`, `MiHomeQrPollStatus` (`Pending`, `Succeeded`, `Expired`, `Failed`), `MiHomeQrPollResult`.
  - `MiHomeDeviceInfo` (`Did`, `Name`, `Model`, `Token`, `LocalIp`, `Mac`, `Ssid`, `Bssid`, `ParentId`, `IsOnline`, `Desc`).
  - `MiHomeActionResult` (`Code`, `Message`, `InnerCode`, `ExeTime`; `IsSuccess => Code == 0 && (!InnerCode.HasValue || InnerCode == 0)`).
  - `MiotSpecTtsAction` (`Model`, `UrnType`, `ServiceIid`, `ActionIid`, `ServiceDescription`, `ActionDescription`).
  - `MiHomeCloudException`: `HttpStatusCode?`, `MiHomeCode?`, `IsAuthExpired` (`true` on explicit flag, HTTP `401`, or `MiHomeCode` `401` / `-4001001`).
- **`MiHome.Sdk.Http`**:
  - `IMiHomePassportClient` / `MiHomePassportClient(Func<HttpMessageHandler>? handlerFactory = null)`: `StartQrLoginAsync`, `PollQrLoginAsync(ticket, pollWaitTimeout = 10s)`, `RefreshSessionAsync(userId, passToken, deviceId?)`, static `StripXiaomiPrefix` (strips `"&&&START&&&"`).
  - `IMiHomeCloudClient` / `MiHomeCloudClient(HttpClient? = null)`: `GetDevicesAsync`, `CallActionAsync(session, did, siid, aiid, arguments?)`, `ValidateSessionAsync`, static `BuildMiotCookieHeader`.
  - `FlexibleStringJsonConverter` (internal): reads JSON strings or numbers as `string?` (for `userId` / `result.code`).
- **`MiHome.Sdk.Crypto`**:
  - `Rc4Cipher(key, drop1024: true)` — Xiaomi MIoT RC4-drop1024 stream cipher.
  - `MiHomeCrypto`: `GenerateDeviceId(13)`, `CalculateNonce` (8 random bytes + 4-byte BE `unixSeconds / 60`), `ComputeSignedNonce` (`Base64(SHA256(ssecurity || nonce))`), `EncryptRc4`, `DecryptRc4` (auto-detects GZip `0x1F 0x8B` and decompresses), `ComputeSha1Signature`, `BuildEncryptedFormPayload`, `NormalizeMiotSignPath` (strips prefix through `/app/`).
- **`MiHome.Sdk.Spec`**:
  - `IMiotSpecClient` / `MiotSpecClient(HttpClient? = null)`: `IsLikelySpeakerCandidate(model?, deviceName?)`, `ResolveXiaoAiTtsActionAsync(model)`, static `ExtractPlayTextActionFromSpecJson(model, urnType, specJson)`.
- **`MiHome.Sdk.Security`**:
  - `MiHomeSensitiveDataMasker.Mask(string? raw)` — compiled regexes redacting JSON fields (`serviceToken`, `yetAnotherServiceToken`, `ssecurity`, `psecurity`, `passToken`, `token`, `password`, `cUserId`, `rc4_hash__`, `signature`) and cookie/query tokens with `***REDACTED***`.

## Core Protocols

1. **Xiaomi Passport QR Login & Refresh (`MiHomePassportClient`)**:
   - `StartQrLoginAsync`: creates isolated per-call `HttpClient` (`Timeout=65s`, `AllowAutoRedirect=false`, `CookieContainer` with `sdkVersion=3.9`, `deviceId={13-char A-Z}`) -> `GET https://account.xiaomi.com/pass/serviceLogin?sid=xiaomiio&_json=true` -> `GET /longPolling/loginUrl?_qrsize=240&...` (defaults `timeout` to `180s`, falls back `QrImageUrl` to `loginUrl` if `qr` blank).
   - `PollQrLoginAsync`: caps long-poll at `pollWaitTimeout ?? 10s`; inner timeout / HTTP `408`/`504` / empty body -> `Pending`; code `70016`/`70008` -> `Expired`; code `0` -> exchanges `location` (+ appended `clientSign=Base64(SHA1("nonce={nonce}&{ssecurity}"))` when absent) with `AllowAutoRedirect=false` for `serviceToken` cookie (ignoring `"EXPIRED"`), retrying raw `location` if missing; defaults expiry to `UtcNow + 27 days`.
   - `RefreshSessionAsync`: seeds `userId` & `passToken` cookies on `https://account.xiaomi.com`, calls `/pass/serviceLogin?sid=xiaomiio&_json=true`, and exchanges STS `location` for a fresh `serviceToken`.
2. **MIoT Cloud RC4 RPC (`MiHomeCloudClient` + `MiHomeCrypto`)**:
   - Base URL: `https://api.io.mi.com/app` (`/home/device_list`, `/miotspec/action`).
   - Signs `rc4_hash__ = SHA1("POST&{normalizedPath}&data={jsonData}&{signedNonce}")`, encrypts `data` and `rc4_hash__` independently with fresh `Rc4Cipher(signedNonce, drop1024: true)`, computes outer `signature` over encrypted fields, and sends form fields `data`, `rc4_hash__`, `signature`, `ssecurity`, `_nonce`.
   - Headers include Xiaomi's exact spelling `X-XIAOMI-PROTOCAL-FLAG-CLI: PROTOCAL-HTTP2` and `MIOT-ENCRYPT-ALGORITHM: ENCRYPT-RC4`, plus Cookie header (`userId`, `serviceToken`, `yetAnotherServiceToken`, `locale=zh_CN`, `timezone=GMT+08:00`, `deviceId` defaulting to `"ABCDEFABCDEFG"` if empty).
   - Decodes unencrypted JSON if response begins with `{`; otherwise RC4-decrypts and auto-gunzips. `CallActionAsync` requires both outer `code == 0` and inner `result.code == 0`.
3. **MIoT-Spec TTS Resolution (`MiotSpecClient`)**:
   - `IsLikelySpeakerCandidate` checks model (`wifispeaker`, `.speaker.`, `soundbox`, `xiaomi.tvspeaker*`) or name (`小爱`, `音箱`, `XiaoAi`, `Speaker`).
   - Fetches `https://miot-spec.org/miot-spec-v2/instances?status=released` under `SemaphoreSlim(1, 1)` (12-hour TTL, newest `version` wins per model), then fetches `/instance?type={urnType}` and picks the first `:action:play-text:` (or `"Play Text"`) preferring `:service:intelligent-speaker:` services.

## Thread-Safety, Lifecycle & Gotchas

- **Lifetime / DI**: `MiHomeCloudClient` and `MiotSpecClient` are stateless/thread-safe and do **not** implement `IDisposable`. Register them as singletons or inject `IHttpClientFactory`-managed `HttpClient` instances (as `Gsx.MiHome.Application` does). `MiHomePassportClient` creates and disposes an isolated `HttpClient` per call.
- **Mainland China Cloud Only**: `MiHomeCloudClient` currently targets `https://api.io.mi.com/app` with `locale=zh_CN` / `GMT+08:00` (no region switch yet).
- **`MiotSpecClient` Permanent Negative Cache**: Unknown models or specs lacking `play-text` are cached as `null` in `_resolvedCache` for the lifetime of the `MiotSpecClient` instance (never cleared on the 12-hour index refresh); non-2xx HTTP failures on `/instance?type=...` are not cached.
- **Custom `handlerFactory` Cookie Caveat**: When passing a non-null `handlerFactory` to `MiHomePassportClient`, return a fresh handler per call and note that the internal `CookieContainer` is not attached to custom handlers (affecting `RefreshSessionAsync` cookie transmission unless the handler wires cookies).
- **Multi-target compatibility**: Keep `MiHome.Sdk` compatible with `net8.0`, `net10.0`, and `net11.0` with zero NuGet packages.

## Build & Test Commands

```bash
dotnet build MiHome.Sdk/src/MiHome.Sdk/MiHome.Sdk.csproj
dotnet test MiHome.Sdk/tests/MiHome.Sdk.Tests/MiHome.Sdk.Tests.csproj
```

`MiHomeSdkTests.cs` verifies golden RC4/SHA1 crypto vectors, GZip auto-decompression, `xiaomi.wifispeaker.lx06` (`siid=5, aiid=1`) spec extraction, stubbed QR login + STS cookie extraction, and `MiHomeSensitiveDataMasker`. When modifying public contracts, also run `Gsx.MiHome.EntityFrameworkCore.Tests`.

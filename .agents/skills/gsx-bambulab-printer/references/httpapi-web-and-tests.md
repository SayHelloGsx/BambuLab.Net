# `Gsx.BambuLabPrinter` — HttpApi, HttpApi.Client, Web UI & Test Architecture

Module root: `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/`

---

## 1. Project & Module Inventory (`net11.0`, ABP `11.0.1`)

| Project | `.csproj` Path | Key Packages | ProjectReferences | Module Class & `[DependsOn]` |
|---|---|---|---|---|
| `HttpApi` | `src/Gsx.BambuLabPrinter.HttpApi` | `Volo.Abp.AspNetCore.Mvc` | `Application.Contracts` | `BambuLabPrinterHttpApiModule` -> `BambuLabPrinterApplicationContractsModule`, `AbpAspNetCoreMvcModule` |
| `HttpApi.Client` | `src/Gsx.BambuLabPrinter.HttpApi.Client` | `Volo.Abp.Http.Client` | `Application.Contracts` | `BambuLabPrinterHttpApiClientModule` -> `BambuLabPrinterApplicationContractsModule`, `AbpHttpClientModule` |
| `Web` | `src/Gsx.BambuLabPrinter.Web` | `Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared`, `Microsoft.Extensions.FileProviders.Embedded` | `Application.Contracts`, `HttpApi` | `BambuLabPrinterWebModule` -> `BambuLabPrinterApplicationContractsModule`, `BambuLabPrinterHttpApiModule`, `AbpAspNetCoreMvcUiThemeSharedModule` |
| `TestBase` | `test/Gsx.BambuLabPrinter.TestBase` | `Shouldly` `4.3.0`, `xUnit` `2.9.3`, `Volo.Abp.{Autofac,Authorization,Guids,TestBase}` | `Domain` | `BambuLabPrinterTestBaseModule` |
| `Domain.Tests` | `test/Gsx.BambuLabPrinter.Domain.Tests` | `Microsoft.NET.Test.Sdk` `17.14.1` | `Domain`, `TestBase` | `BambuLabPrinterDomainTestModule` |
| `Application.Tests` | `test/Gsx.BambuLabPrinter.Application.Tests` | `Microsoft.NET.Test.Sdk` `17.14.1` | `Application`, `Gsx.BambuLabPrinter.Notifications.Email`, `Domain.Tests` | `BambuLabPrinterApplicationTestModule` (depends on `BambuLabPrinterNotificationsEmailModule`) |
| `EntityFrameworkCore.Tests` | `test/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests` | `Volo.Abp.EntityFrameworkCore.Sqlite` | `EntityFrameworkCore`, `Application.Tests` | `BambuLabPrinterEntityFrameworkCoreTestModule` |
| `ConsoleTestApp` | `test/Gsx.BambuLabPrinter.HttpApi.Client.ConsoleTestApp` | `Volo.Abp.Http.Client.IdentityModel`, `Volo.Abp.Autofac`, `Microsoft.Extensions.Hosting` | `HttpApi.Client` | `BambuLabPrinterConsoleApiClientModule` |

---

## 2. `Gsx.BambuLabPrinter.HttpApi` (47 Endpoints across 3 Controllers)

- Base class: `BambuLabPrinterController : AbpControllerBase` (sets `LocalizationResource = typeof(BambuLabPrinterResource)`).
- `BambuLabPrinterHttpApiModule` adds the assembly as an MVC ApplicationPart and adds `AbpUiResource` as a base type of `BambuLabPrinterResource`.
- All 3 controllers share `[Area("bambuLabPrinter")]` and `[RemoteService(Name = "BambuLabPrinter")]`, implement their `Application.Contracts` interface, carry **no `[Authorize]` attribute on the controller**, and delegate 1:1 to DI-proxied `I*AppService` methods (which enforce ABP authorization + ownership checks).

### `BambuLabAccountController` — `[Route("api/bambulab-printer/accounts")]`
- `POST send-email-code` (`Accounts.Create`)
- `POST ""` -> `BindAsync` (`Accounts.Create`)
- `PUT {id:guid}/credentials` -> `UpdateCredentialsAsync` (`Accounts.Update`)
- `PUT {id:guid}/sync` -> `SyncSessionAsync` (`Accounts.Update`)
- `GET {id:guid}` / `GET ""` -> `GetAsync` / `GetListAsync` (`Accounts.Default`)
- `DELETE {id:guid}` -> `DeleteAsync` (`Accounts.Delete`)

### `DeviceController` — `[Route("api/bambulab-printer/devices")]`
- `GET {id:guid}` / `GET ""` / `GET cloud/{accountId:guid}` (`Devices.Default`)
- `POST import-cloud` / `POST lan` (`Devices.Create`)
- `PUT {id:guid}` / `PUT {id:guid}/connection` / `PUT {id:guid}/sync-cloud` (`Devices.Update`)
- `GET {id:guid}/notifications` (`Devices.Default`)
- `PUT {id:guid}/notifications` / `POST {id:guid}/notifications/test` (`Devices.Update`)
- `DELETE {id:guid}` (`Devices.Delete`)

### `PrinterRuntimeController` — `[Route("api/bambulab-printer/runtime")]`
- Telemetry & Cloud tasks (`Devices.Default`): `GET {deviceId:guid}/telemetry?connectIfIdle=...`, `GET {deviceId:guid}/cloud-tasks`.
- Session & Controls (`Devices.Control`): `POST {deviceId:guid}/{connect|disconnect|refresh|light|speed|temperature|fan|gcode}`, `POST {deviceId:guid}/print/{start|pause|resume|stop|skip-objects}`, `POST {deviceId:guid}/motion/{home|move}`, `POST {deviceId:guid}/filament/{tray|load|unload|resume}` (`load`/`unload` take `[FromQuery]` `targetTray`/`targetTemp`).
- Local FTPS & 3MF (`Devices.ManageFiles`): `GET {deviceId:guid}/files?directory=/`, `POST {deviceId:guid}/files/upload` (multipart `IRemoteStreamContent file` + optional `[FromQuery] targetPath`), `GET {deviceId:guid}/files/download?filePath=...` (`IRemoteStreamContent`), `DELETE {deviceId:guid}/files?filePath=...`, `GET {deviceId:guid}/files/inspect-3mf?filePath=...`.
- Camera (`Devices.ViewCamera`): `GET {deviceId:guid}/camera/info`, `GET {deviceId:guid}/camera/snapshot` (`IRemoteStreamContent`, `image/jpeg`).

---

## 3. `Gsx.BambuLabPrinter.HttpApi.Client` & `ConsoleTestApp`

- `BambuLabPrinterHttpApiClientModule` registers dynamic C# proxies via `AddHttpClientProxies(typeof(BambuLabPrinterApplicationContractsModule).Assembly, "BambuLabPrinter")` and embeds VFS files.
- **No static client proxies** (`ClientProxies/`, `generate-proxy.json`) exist; Web UI invokes `/api/bambulab-printer/...` directly via `abp.ajax` / `fetch`.
- `ConsoleTestApp` is a manual smoke-test runner using `Volo.Abp.Http.Client.IdentityModel` (password grant `BambuLabPrinter_App` against `https://localhost:44317/` -> `HttpApi.Host` `https://localhost:44308/`) calling `IDeviceAppService.GetListAsync`.

---

## 4. `Gsx.BambuLabPrinter.Web`

### Structure, Menu & Page Authorization
- `BambuLabPrinterWebModule` embeds `Pages/**/*.{js,css}` and `wwwroot/**/*.*` (with `GenerateEmbeddedFilesManifest=true`), registers `BambuLabPrinterMenuContributor`, and enforces `AuthorizePage` on:
  - `/BambuLabPrinter/Accounts/Index` (`Accounts.Default`)
  - `/BambuLabPrinter/Devices/Index` (`Devices.Default`)
  - `/BambuLabPrinter/Devices/Console` (`Devices.Default`, route `@page "{id:guid}"`)
- Main menu (`BambuLabPrinterMenus`): group `"BambuLabPrinter"` (`fa fa-cube`) -> `Devices` (`/BambuLabPrinter/Devices`, `fa fa-print`) & `Accounts` (`/BambuLabPrinter/Accounts`, `fa fa-cloud`).
- **Thin PageModels**: `BambuLabPrinterPageModel : AbpPageModel` (`BambuLabPrinterResource`). There are **no** Web Mapperly mappers, separate ViewModels, or `OnPost*` handlers. PageModels only resolve permission flags (`CanCreate`, `CanUpdate`, `CanDelete`, `CanManageAll`, `CanControl`, `CanManageFiles`, `CanViewCamera`) and (in `ConsoleModel`) load `DeviceDto`, passing them via `data-*` attributes on `#BambuAccountsApp`, `#BambuDevicesApp`, and `#BambuPrinterConsoleApp`.

### Pages, Modals & Client Scripts
All scripts use `abp.localization.getResource('BambuLabPrinter')`, escape dynamic HTML via `escapeHtml()`, and wrap all logic inside `function init(root) { ... }` at the bottom of the IIFE to prevent Production `NUglify` minification `ReferenceError`s:

1. **`Pages/BambuLabPrinter/Accounts/Index.cshtml` + `index.js`**:
   - `#BindAccountModal` handles 3 login methods (`0` Password with two-step verifyCode/TFA challenge flows, `1` Email/SMS code, `2` AccessToken/RefreshToken) for both bind (`POST`) and credential update (`PUT /{id}/credentials` preserving `ConcurrencyStamp`).
   - Empty/error table rows dynamically set `colspan = canManageAll ? 8 : 7` to match the conditional `OwnerId` column.
2. **`Pages/BambuLabPrinter/Devices/Index.cshtml` + `index.js`**:
   - Modals: `#ImportCloudModal`, `#AddLanDeviceModal`, `#EditDeviceModal` (calls `PUT /devices/{id}`, updates `concurrencyStamp` from the response, then calls `PUT /devices/{id}/connection`), plus `<partial name="_NotificationSettingsModal" />`.
   - 30s auto-refresh via chained `setTimeout` persisted in `localStorage['bbl.devices.autoRefresh']`, paused on `document.hidden`/`pagehide`, using `abpHandleError: false` on silent polls.
3. **`Pages/BambuLabPrinter/Devices/Console.cshtml` + `console.js`**:
   - Polls `GET /telemetry?connectIfIdle=true` on load, then `?connectIfIdle=false` every `4s` (silent errors).
   - Disables all write controls and displays `#AuthControlBanner` when `mqttSignatureRequired || writeControlRejected`.
   - Camera: `<img src="/api/bambulab-printer/runtime/{id}/camera/snapshot?ts=...">` with 4s toggle (`#ToggleAutoCamera`); shows `#RtspsInfoBar` when `streamType === 'Rtsps'`.
   - AMS visualization: 4-col `.bbl-spool-grid` (2-col `< 576px`), RGBA-to-RGB `#` swatch normalization, `active-tray` emerald highlight, plus External Spool panel.
   - SD card FTPS explorer (`/`, `/cache`, `/timelapse`): multipart `.3mf`/`.gcode` upload via `fetch` with `RequestVerificationToken: abp.security.antiForgery.getToken()`, `.3mf` plate inspection (`GET /files/inspect-3mf`) feeding `#StartPrintModal`, plus `#SkipObjectsModal`, 3-col jog pad (`±10mm` X/Y, `±5mm` Z), raw G-code, temps, 4 fan readouts, and HMS banner.
4. **`Pages/BambuLabPrinter/Devices/_NotificationSettingsModal.cshtml` + `notification-settings.js` (1,290 lines)**:
   - Shared across `Devices/Index` and `Devices/Console` (`window.bambuNotificationModal = { open }`).
   - Loads `GET /devices/{id}/notifications`, buffers changes in a `draftRules` `Map` (`${state}::${providerName.toLowerCase()}`), renders vertical state tabs with keyboard navigation, clickable `{Placeholder}` chips, and `#NotifyAutoConnectBanner` when `!autoConnect && isDeviceEnabled`.
   - Supports `allday`, `custom` daily `HH:mm–HH:mm` (including overnight windows via client-side bidirectional Cron compiler matching `NotificationScheduleCronHelper`), and raw `cron` (up to 16 `;`-separated 5-field clauses, 256 chars) with IANA timezone picker.
   - Dynamically renders `text`, `password`, `select`, and comma-joined checkbox `multiselect` provider parameters and supports `POST /notifications/test`.
5. **Styling (`wwwroot/css/bambulab-console.css`)**: Bambu emerald tokens (`--bbl-emerald: #00ae42`), `.bbl-tabular`, responsive `.bbl-fleet-grid`, 16:9 dark camera viewport, responsive notification tabs layout (`248px + 1fr` desktop, horizontal scroll `< 768px`).

---

## 5. Test Suite Architecture (`test/*`)

- **`TestBase`**:
  - `BambuLabPrinterTestBase<TStartupModule> : AbpIntegratedTest<TStartupModule>` (Autofac + `WithUnitOfWorkAsync`).
  - `ClaimAwareTestPermissionChecker` replaces `IPermissionChecker`: `*.ManageAll` requires claim `TestGrantManageAll=true`; `*.Control` denied when `TestDenyControl=true`; all others allowed.
  - `FakeCurrentPrincipalAccessor` defaults active principal to `BambuLabPrinterTestConsts.UserAId`; switch users via `using (_principalAccessor.Change(BambuLabPrinterTestConsts.CreatePrincipal(...)))`.
  - `FakeExternalUserLookupServiceProvider` stubs shadow user lookups. No global seed contributor — tests create isolated data per test.
- **`Domain.Tests` (abstract, 3 `[Fact]`s -> executed in `EntityFrameworkCore.Tests`)**:
  - `BambuLabDomainInvariant_Tests`: duplicate account rejection, Cloud/LAN/Hybrid & `SetEnabled(false)` invariants, `DeviceNotificationRule` Cron/TimeZone validation & daily/overnight/weekday evaluation.
- **`Application.Tests`**:
  - `BambuLabPrinterApplicationTestModule`: sets `EnableBackgroundWorker = false`, replaces `IBambuCloudClientFactory` (`FakeBambuCloudClientFactory` with real `BambuCloudHttpLoggingHandler` over stub HTTP handler), `IBambuPrinterClientFactory` (`ConcurrentFakePrinter`), and `IEmailSender` (`CapturingEmailSender`), and adds `CapturingConsoleNotificationProvider` + `FixedBuzzFakeNotificationProvider` (`SupportsCustomContent = false`).
  - Concrete: `EmailNotificationProvider_Tests` (**3 `[Fact]`s** — provider registration/metadata, multi-recipient deduplication & default/custom subject, missing/invalid recipient error codes).
  - Abstract (**8 `[Fact]`s** -> executed in `EntityFrameworkCore.Tests`): `BambuLabPrinterAppServiceAndConcurrency_Tests` covering verifyCode/AccessToken bind + encryption at rest, ownership + `ManageAll` + `Control` denial, two-writer `ConcurrencyStamp` conflicts on Account & Device, runtime control/telemetry/FTPS/camera + `PrintJobFinishedEto`, redacted cloud HTTP logging, multi-provider notifications + deduplication + test dispatch, per-rule `CultureName` persistence/background localization/`ManageAll` preservation, and per-provider Cron/TimeZone evaluation.
- **`EntityFrameworkCore.Tests` (12 `[Fact]`s total)**:
  - `BambuLabPrinterEntityFrameworkCoreTestModule`: disables UOW transactions (`AddAlwaysDisableUnitOfWorkTransaction()`), uses in-memory `AbpUnitTestSqliteConnection` + `CreateTables()`.
  - Runs `EfCoreDomainInvariant_Tests` (3), `EfCoreAppServiceAndConcurrency_Tests` (8), and `EfCoreMultiTenancyAndRepository_Tests` (1: cross-tenant identical serial isolation, dynamic sorting, soft-delete re-registration).

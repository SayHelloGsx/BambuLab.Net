# `Gsx.BambuLabPrinter` — Application.Contracts, Application, Runtime Session Pool & Notification Pipeline

Module root: `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/`

---

## 1. Project Inventory & Module Registration

| Project | `.csproj` Path | Key Packages | ProjectReferences | Module Class & `[DependsOn]` |
|---|---|---|---|---|
| `Gsx.BambuLabPrinter.Application.Contracts` | `src/Gsx.BambuLabPrinter.Application.Contracts/Gsx.BambuLabPrinter.Application.Contracts.csproj` | `Volo.Abp.Ddd.Application.Contracts`, `Volo.Abp.Authorization` (`11.0.1`) | `Domain.Shared` | `BambuLabPrinterApplicationContractsModule` -> `BambuLabPrinterDomainSharedModule`, `AbpDddApplicationContractsModule`, `AbpAuthorizationModule` |
| `Gsx.BambuLabPrinter.Application` | `src/Gsx.BambuLabPrinter.Application/Gsx.BambuLabPrinter.Application.csproj` | `Volo.Abp.Ddd.Application`, `Volo.Abp.Caching`, `Volo.Abp.DistributedLocking.Abstractions`, `Volo.Abp.BackgroundWorkers`, `Volo.Abp.Mapperly` (`11.0.1`), `Riok.Mapperly` (`4.3.1`), `Microsoft.Extensions.Http` | `BambuLab.Sdk`, `Domain`, `Application.Contracts` | `BambuLabPrinterApplicationModule` -> `BambuLabPrinterDomainModule`, `BambuLabPrinterApplicationContractsModule`, `AbpDddApplicationModule`, `AbpMapperlyModule`, `AbpCachingModule`, `AbpDistributedLockingAbstractionsModule`, `AbpBackgroundWorkersModule` |

### `BambuLabPrinterApplicationModule` Key Hooks
- **`PreConfigureServices`**: Registers `BambuNotificationProviderConventionalRegistrar`, which auto-registers every non-abstract, non-open-generic `IBambuNotificationProvider` discovered in loaded modules as Transient `IBambuNotificationProvider` via `TryAddEnumerable`.
- **`ConfigureServices`**:
  - `AddMapperlyObjectMapper<BambuLabPrinterApplicationModule>()`
  - Registers built-in `ConsoleNotificationProvider` via `TryAddEnumerable`
  - Configures named `HttpClient` `"BambuLabCloud"` with `BambuCloudHttpLoggingHandler`
  - Sets fallback `AbpStringEncryptionOptions.DefaultPassPhrase = "GsxBambuLabPrinterDefaultKey2026!"` **only if** empty (hosts MUST override in production)
- **`OnApplicationInitializationAsync`**: Starts `PrinterSessionReconcileWorker` when `BambuLabPrinterOptions.EnableBackgroundWorker == true`.
- **`OnApplicationShutdownAsync`**: Invokes `IPrinterSessionManager.DisconnectAllAsync()`.

### `BambuLabPrinterOptions` (`Application/Gsx/BambuLabPrinter/BambuLabPrinterOptions.cs`)
| Option | Default | Clamping / Notes |
|---|---|---|
| `EnableBackgroundWorker` | `true` | Set `false` in tests if background reconcile is undesirable |
| `ReconcilePeriodMilliseconds` | `30_000` | Worker clamps minimum to `5_000` ms |
| `IdleSessionTimeoutMinutes` | `5` | Session manager clamps minimum to `1` min |
| `EnableHttpLogging` | `true` | Controls `BambuCloudHttpLoggingHandler` |
| `MaxHttpLogBodyLength` | `16_384` | Truncation ceiling for masked HTTP bodies |

---

## 2. `Gsx.BambuLabPrinter.Application.Contracts`

### Remote Service Constants (`BambuLabPrinterRemoteServiceConsts`)
- `RemoteServiceName = "BambuLabPrinter"`, `ModuleName = "bambuLabPrinter"`.

### Permissions (`BambuLabPrinterPermissions` / `BambuLabPrinterPermissionDefinitionProvider`)
Group: `"BambuLabPrinter"`
- `BambuLabPrinter.Accounts`: `Default`, `.Create`, `.Update`, `.Delete`, `.ManageAll`
- `BambuLabPrinter.Devices`: `Default`, `.Create`, `.Update`, `.Delete`, `.Control`, `.ManageFiles`, `.ViewCamera`, `.ManageAll`

### Service Contracts & DTO Rules
1. **`IBambuLabAccountAppService`**:
   - `SendEmailCodeAsync`, `BindAsync` -> `BindBambuLabAccountResultDto` (`AccountBindResultStatus`: `Succeeded=0`, `VerificationCodeRequired=1`, `TwoFactorRequired=2`, optional `TfaKey`), `UpdateCredentialsAsync`, `SyncSessionAsync`, `GetAsync`, `GetListAsync`, `DeleteAsync`.
   - `BambuLabAccountDto : ExtensibleAuditedEntityDto<Guid>, IHasConcurrencyStamp` exposes `HasValidSession`, `TokenExpiresAtUtc`, `ConcurrencyStamp` — **never** encrypted secrets.
   - `CreateBambuLabAccountDto` & `UpdateBambuLabAccountDto` decorate `Password`, `VerificationCode`, `TfaKey`, `TfaCode`, `AccessToken`, `RefreshToken` with `[DisableAuditing]` and enforce login-method-specific requirements via `IValidatableObject`.
2. **`IDeviceAppService`**:
   - `GetAsync`, `GetListAsync`, `GetCloudDevicesAsync`, `ImportFromCloudAsync`, `CreateLanDeviceAsync`, `UpdateAsync`, `ConfigureConnectionAsync`, `SyncFromCloudAsync`, `GetNotificationSettingsAsync`, `UpdateNotificationSettingsAsync`, `SendTestNotificationAsync`, `DeleteAsync`.
   - `IHasConcurrencyStamp` required on `UpdateDeviceDto`, `ConfigureDeviceConnectionDto`, `UpdateDeviceNotificationSettingsDto`, and `ConcurrencyStampInputDto` (`SyncFromCloudAsync`).
   - `UpsertDeviceNotificationRuleDto : IValidatableObject` validates `CultureName` (`CultureInfo.GetCultureInfo`), `ActiveScheduleCron` (`NotificationScheduleCronHelper.TryParseSchedule`), and `TimeZoneId` (`NotificationScheduleCronHelper.IsValidTimeZoneId`), producing localized validation errors when `IStringLocalizer<BambuLabPrinterResource>` is available.
3. **`IPrinterRuntimeAppService`**:
   - Session/telemetry: `GetTelemetryAsync(deviceId, connectIfIdle=false)`, `ConnectAsync`, `DisconnectAsync`, `RefreshTelemetryAsync`, `GetCloudTasksAsync`.
   - Controls: `SetChamberLightAsync`, `StartPrintAsync`, `PausePrintAsync`, `ResumePrintAsync`, `StopPrintAsync`, `SkipObjectsAsync`, `SetPrintSpeedAsync` (`[Range(1,4)]`), `SetTemperatureAsync` (`[Range(0,350)]`), `SetFanSpeedAsync` (`[Range(1,3)]`, `[Range(0,100)]`), `HomeAxesAsync`, `MoveAxisAsync` (`[Range(-250,250)]`, `[Range(100,12000)]`), `SetFilamentTrayAsync`, `LoadFilamentAsync` (defaults `targetTray=254`, `targetTemp=215`), `UnloadFilamentAsync` (`targetTemp=215`), `ResumeFilamentActionAsync`, `SendGcodeAsync` (`[StringLength(2048)]`).
   - Local FTPS & 3MF: `GetFtpFilesAsync(directory="/")`, `UploadFtpFileAsync(IRemoteStreamContent, targetPath=null)`, `DownloadFtpFileAsync`, `DeleteFtpFileAsync`, `InspectRemoteThreeMfAsync`.
   - Camera: `GetCameraInfoAsync`, `GetCameraSnapshotAsync`.

---

## 3. Application Services, Security & Mapperly

### Important Cross-Cutting Conventions
- **Explicit Controllers Only**: All 3 AppServices (`BambuLabAccountAppService`, `DeviceAppService`, `PrinterRuntimeAppService`) carry `[RemoteService(false)]`. Expose any new HTTP endpoints via explicit controllers in `Gsx.BambuLabPrinter.HttpApi`.
- **Ownership & `ManageAll` (`BambuResourceAccessChecker`)**:
  - `GetRequiredCurrentUserId()` throws `AbpAuthorizationException` if unauthenticated.
  - `EnsureAccountAccessAsync` / `EnsureDeviceAccessAsync` permit `OwnerId == currentUserId` OR the respective `*.ManageAll` permission; otherwise throw `Accounts.NotOwner` / `Devices.NotOwner`.
  - `ResolveEffective*OwnerFilterAsync` forces `ownerId = currentUserId` unless caller holds `ManageAll`.
- **Credential Protection (`IBambuCredentialProtector`)**: Wraps `IStringEncryptionService`, returning `null` for blank values.
- **Mapperly Mappers** (`RequiredMappingStrategy.Target`, `MapperBase<TSource, TDest>`):
  - `BambuLabAccountToDtoMapper`: injects `IClock`, computes `HasValidSession`, forces `DateTimeKind.Utc` on `TokenExpiresAtUtc`, maps `ExtraProperties`.
  - `DeviceToDtoMapper`: computes `HasAccessCode` and `EnabledNotificationCount`, maps `ExtraProperties`, and intentionally ignores runtime/account enrichment fields (`AccountName`, `SessionState`, `IsMqttConnected`, `IsPrinterOnline`, `LastReportAtUtc`, `CurrentGcodeState`, `CurrentProgressPercent`, `RemainingMinutes`, `NozzleTemperature`, `BedTemperature`) populated by `DeviceAppService.EnrichDeviceDtosAsync`.

### Service-Specific Behaviors & Gotchas
1. **`BambuLabAccountAppService`**:
   - `BindAsync` syncs the shadow user (`UserLookupService.FindByIdAsync`) before creating the account; supports 3-in-1 flows (`Password` with email-code/TOTP challenge responses, `EmailCode`, `AccessToken`).
   - `UpdateCredentialsAsync` validates `ConcurrencyStamp`, updates secrets, and disconnects all sessions for that account (`SessionManager.DisconnectAccountDevicesAsync`).
   - `SyncSessionAsync` tries `LoginWithTokenAsync(access, refresh)` first, then falls back to `LoginWithPasswordAsync(..., autoRequestEmailCodeWhenRequired: false)` when `LoginMethod == Password`.
   - `DeleteAsync` disconnects all account sessions, soft-deletes all linked `Device` entities (`accountId: account.Id`), then soft-deletes the account.
2. **`DeviceAppService`**:
   - `ImportFromCloudAsync` encrypts `"00000000"` as a placeholder access code when cloud `DevAccessCode` is blank.
   - `UpdateAsync` disconnects an active session when `!device.IsEnabled` (note: turning `AutoConnect` from `true` to `false` while still enabled does not drop the live session immediately; `IsPersistentAutoConnect` updates on the next `GetOrConnectAsync`). `ConfigureConnectionAsync` always disconnects after updating.
   - `UpdateNotificationSettingsAsync`:
     - Explicitly checks `device.ConcurrencyStamp != input.ConcurrencyStamp` -> throws `AbpDbConcurrencyException`, assigns `ConcurrencyStamp`, optionally enables `AutoConnect` when `EnableAutoConnect == true && device.IsEnabled`, updates rules, and saves with `autoSave: true`.
     - **Owner metadata preservation on `ManageAll` edits**:
       - `CultureName`: explicit input -> else if owner, current UI culture -> else if non-owner (`ManageAll`), existing matching rule's `CultureName` -> device's first non-empty rule `CultureName` -> current culture.
       - `TimeZoneId` (only when `ActiveScheduleCron` is non-empty): explicit input -> matching rule's `TimeZoneId` -> (if non-owner) device's first non-empty rule `TimeZoneId` -> `TimingSettingNames.TimeZone` setting -> `TimeZoneInfo.Local` (preferring IANA ID via `TryConvertWindowsIdToIanaId`).
     - Strips `CustomTemplate` to `null` when `!provider.SupportsCustomContent`.
3. **`PrinterRuntimeAppService`**:
   - **Chamber light exception**: `SetChamberLightAsync` calls `GetConnectedPrinterForControlAsync` directly (Bambu Authorization Control permits chamber light commands). Every other write control MUST execute via `ExecuteSignedControlAsync`, which catches `BambuLabMQTTException` with `ErrorCodes.MQTTClient.CommandRejectedByAuthorizationControl` and translates it to `BusinessException(Devices.WriteControlRejected)`.
   - `StartPrintAsync` routes `.gcode` files to `StartGcodeFilePrintAsync` and `.3mf` files to `StartPrintAsync`.
   - FTPS, 3MF inspection (`ThreeMfPackageReader.ReadAsync`), and camera snapshot require LAN or Hybrid mode via `GetConnectedPrinterForLocalIoAsync` (rejects `Cloud` mode with `Devices.LanConfigurationRequired`).

---

## 4. Runtime Session Pool, Caching, Locking & SDK Bridging (`Application/Runtime/`)

### SDK Factories & Sensitive Data Masking
- `DefaultBambuCloudClientFactory` (`IBambuCloudClientFactory`): instantiates `PublicBambuLabCloudRequester` (`Public`) or `ChinaBambuLabCloudRequester` (`China`) with named `HttpClient` `"BambuLabCloud"`; throws `BambuLabCloudTypeNotSupportException` otherwise.
- `BambuCloudHttpLoggingHandler : DelegatingHandler`: masks URIs, headers, and text/JSON/XML/form payloads through `BambuLab.Sdk.Http.BambuSensitiveDataMasker`, truncating at `MaxHttpLogBodyLength`.
- `DefaultBambuPrinterClientFactory` (`IBambuPrinterClientFactory`): wraps `new BambuPrinterClient(BambuPrinterOptions)` as `IPrinter`.

### `PrinterSessionManager : IPrinterSessionManager, ISingletonDependency`
- **Pool Key**: `$"{tenantId?.ToString("N") ?? "host"}:{deviceId:N}"` in `ConcurrentDictionary<string, ManagedSession>`.
- **Distributed Lock**: Cold connections acquire `IAbpDistributedLock.TryAcquireAsync($"bambulab:session:{key}", 15s)` (throws `BusinessException(Devices.CloudAccountRequired)` with `"Reason"` if unavailable), then re-check the pool before connecting.
- **Multi-Tenant Isolation**: Because `PrinterSessionManager` is a singleton serving all tenants, every DB access, distributed cache read/write, and `IDistributedEventBus.PublishAsync(..., onUnitOfWorkComplete: false)` call MUST run inside `_currentTenant.Change(tenantId)` (and a fresh `IServiceScope` + `IUnitOfWorkManager.Begin(requiresNew: true, ...)` for DB queries).
- **Token Renewal**: `BuildPrinterOptionsAsync` runs inside a transactional UOW; when `!account.HasValidSession(nowUtc)`, it silently re-authenticates **only** for `LoginMethod == Password` (`autoRequestEmailCodeWhenRequired: false`) and persists the refreshed token; otherwise it throws `Accounts.SessionExpired`.
- **Initial Report & Baseline Suppression**: After connecting, waits up to `1200ms` for an initial MQTT report, seeds `LastPublishedGcodeState`, `ActiveFaultCodes`, and `LastKnownOnlineState`, and sets `OnlineBaselineLocked = true` so initial connect snapshots do not fire spurious online/HMS alerts.
- **Telemetry Cache**: `PrinterTelemetryCacheItem` (`[CacheName("BambuLab:PrinterTelemetry")]`), keyed by `device.Id.ToString("N")` within tenant scope, 12-hour absolute TTL. When returning cached telemetry for an offline/disconnected device (`connectIfIdle == false`), `SessionState` is forced to `Disconnected` and `IsMqttConnected`/`IsPrinterOnline` to `false`.
- **Event Publishing**:
  - `OnStateChanged` -> updates telemetry cache.
  - `OnPrinterOnlineStateChanged` -> updates cache; publishes `PrinterOnlineStateChangedEto` once `OnlineBaselineLocked` and state actually changed.
  - `OnPrintStatusChanged` -> publishes `PrinterStatusChangedEto`; also publishes `PrintJobFinishedEto` when transitioning from `RUNNING|PAUSE|PREPARE` -> `FINISH|FAILED`.
  - `OnHmsErrorsChanged` -> updates `ActiveFaultCodes` under lock; publishes `PrinterHmsFaultEto` only for newly introduced fault codes once `OnlineBaselineLocked`.
- **Reconciliation (`PrinterSessionReconcileWorker`)**:
  - Evicts non-`IsPersistentAutoConnect` sessions idle beyond `Math.Max(1, IdleSessionTimeoutMinutes)`.
  - Opens a non-transactional UOW with `IDataFilter.Disable<IMultiTenant>()`, fetches `GetAutoConnectDevicesAsync()` across all tenants, and reconnects any missing/disconnected auto-connect device.

---

## 5. Notification Pipeline (`Application/Notifications/`)

### Provider Extension Contract
- **`IBambuNotificationProvider`**:
  - `Name`, `SupportsCustomContent`, `ParameterDescriptors` (`NotificationProviderParameterDescriptor`), `GetDisplayName(IStringLocalizer)`, `GetDescription(IStringLocalizer)`, overridable `GetParametersAsync(ownerId, defaultLocalizer, ct)` (used by plugins like MiHome to provide dynamic select lists), `SendAsync(PrinterNotificationContext, ct)`.
- **`BambuNotificationProviderResolver`**: Groups all DI-registered providers case-insensitively by `Name`, keeps the **last** registration per name (allowing host/test overrides), sorts `"Console"` first then alphabetically. `GetRequired` throws `Devices.UnknownNotificationProvider`.
- **`ConsoleNotificationProvider`**: Built-in (`Name = "Console"`, `SupportsCustomContent = true`), writes to `OutputWriter` (`Console.Out`).

### Template Rendering (`PrinterNotificationTemplateRenderer`)
- Case-insensitive placeholders: `{DeviceName}`, `{Serial}`, `{PreviousState}`, `{CurrentState}`, `{Stage}`, `{FileName}`, `{Progress}`, `{Faults}`, `{Time}`.
- Localizes `{PreviousState}` / `{CurrentState}` via `BambuLabPrinterResource` when matching `PrinterNotificationTriggerState`.
- Formats `{Time}` as `yyyy-MM-dd HH:mm:ss` using rule timezone when explicit, else host local time.
- Parses/serializes `ParametersJson` into a case-insensitive dictionary (tolerating invalid JSON by returning empty dictionary).

### Background Dispatch (`PrinterNotificationEventHandler`)
Handles `PrinterStatusChangedEto`, `PrinterOnlineStateChangedEto`, and `PrinterHmsFaultEto` (Finish/Failed rules fire from `PrinterStatusChangedEto`, not `PrintJobFinishedEto`):
1. Suppresses `PrinterStatusChangedEto` when `PreviousGcodeState` is empty/`UNKNOWN` or equals `CurrentGcodeState`.
2. Loads enabled rules inside `_currentTenant.Change(tenantId)` + `IUnitOfWorkManager.Begin(requiresNew: true, isTransactional: false)`.
3. Lazily reads tenant/default `LocalizationSettingNames.DefaultLanguage` and `TimingSettingNames.TimeZone` only when at least one rule omits `CultureName` or `TimeZoneId`.
4. For each rule:
   - Evaluates `ActiveScheduleCron` in `rule.TimeZoneId ?? settingTimeZone ?? TimeZoneInfo.Local`; skips if inactive.
   - Enters per-rule `CultureHelper.Use(...)` with fallback chain: `rule.CultureName` -> `DefaultLanguage` (supporting ABP `"culture;uiCulture"`) -> first language in `AbpLocalizationOptions.Languages` -> host culture (catching `CultureNotFoundException`).
   - Renders `RenderedContent` only if `provider.SupportsCustomContent`.
   - Wraps `provider.SendAsync(context)` in `try/catch` so a single failing provider never blocks other rules.

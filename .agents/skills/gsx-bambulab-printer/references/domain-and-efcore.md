# `Gsx.BambuLabPrinter` — Domain.Shared, Domain, EntityFrameworkCore & Installer

Module root: `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/`
Target framework: `net11.0`, `<Nullable>enable</Nullable>`, ABP `11.0.1`, `<Version>0.2.0</Version>` (from module `common.props`; overrides root `0.1.0`).
Shared ABP build prop (`BambuLab.Net/abp/Directory.Build.props`) injects `Microsoft.Bcl.Cryptography` `11.0.1` into all projects here (mitigating `GHSA-jhxf-6qff-p2jg`).

---

## 1. Project Inventory & `[DependsOn]` Graph

| Project | `.csproj` Path | Key Packages (`11.0.1`) | ProjectReferences | Module Class & `[DependsOn]` |
|---|---|---|---|---|
| `Gsx.BambuLabPrinter.Domain.Shared` | `src/Gsx.BambuLabPrinter.Domain.Shared/Gsx.BambuLabPrinter.Domain.Shared.csproj` | `Volo.Abp.Ddd.Domain.Shared`, `Volo.Abp.Validation`, `Microsoft.Extensions.FileProviders.Embedded` | None | `BambuLabPrinterDomainSharedModule` -> `AbpValidationModule`, `AbpDddDomainSharedModule` |
| `Gsx.BambuLabPrinter.Domain` | `src/Gsx.BambuLabPrinter.Domain/Gsx.BambuLabPrinter.Domain.csproj` | `Volo.Abp.Ddd.Domain`, `Volo.Abp.Users.Domain` | `Domain.Shared` | `BambuLabPrinterDomainModule` -> `AbpDddDomainModule`, `AbpUsersDomainModule`, `BambuLabPrinterDomainSharedModule` |
| `Gsx.BambuLabPrinter.EntityFrameworkCore` | `src/Gsx.BambuLabPrinter.EntityFrameworkCore/Gsx.BambuLabPrinter.EntityFrameworkCore.csproj` | `Volo.Abp.EntityFrameworkCore`, `Volo.Abp.Users.EntityFrameworkCore` | `Domain` | `BambuLabPrinterEntityFrameworkCoreModule` -> `BambuLabPrinterDomainModule`, `AbpEntityFrameworkCoreModule` |
| `Gsx.BambuLabPrinter.Installer` | `src/Gsx.BambuLabPrinter.Installer/Gsx.BambuLabPrinter.Installer.csproj` | `Volo.Abp.VirtualFileSystem` | None | `BambuLabPrinterInstallerModule` -> `AbpVirtualFileSystemModule` |

Note: All `src/` projects except `Installer` leave `<RootNamespace>` empty so namespaces follow directory structure under `Gsx/BambuLabPrinter/...`.

---

## 2. `Gsx.BambuLabPrinter.Domain.Shared`

### Module Configuration
`BambuLabPrinterDomainSharedModule` (`src/Gsx.BambuLabPrinter.Domain.Shared/Gsx/BambuLabPrinter/BambuLabPrinterDomainSharedModule.cs`):
- Embeds VFS files and registers `BambuLabPrinterResource` (`[LocalizationResourceName("BambuLabPrinter")]`, default `"en"`, base `AbpValidationResource`) mapped to `/Gsx/BambuLabPrinter/Localization/BambuLabPrinter`.
- Localization files: `en.json` and `zh-Hans.json` (kept at full key parity across `Menu:*`, `Permission:*`, `BambuLabPrinter:*`, `Home:*`, `Common:*`, `Account:*`, `Device:*`, `Console:*`, `Notification:*`).
- Maps exception namespace `"BambuLabPrinter"` -> `BambuLabPrinterResource`.

### Enums (`Gsx.BambuLabPrinter` / `Gsx.BambuLabPrinter.Notifications`)
- `BambuAccountLoginMethod`: `Password = 0`, `EmailCode = 1`, `AccessToken = 2`
- `BambuLabCloudTypeEnum`: `Public = 0`, `China = 1`
- `BambuSessionState`: `Disconnected = 0`, `Connecting = 1`, `Connected = 2`, `Faulted = 3`
- `PrinterConnectionMode`: `Cloud = 0`, `Lan = 1`, `Hybrid = 2`
- `PrinterNotificationTriggerState`: `Prepare = 1`, `Running = 2`, `Pause = 3`, `Finish = 4`, `Failed = 5`, `Idle = 6`, `Online = 10`, `Offline = 11`, `HmsFault = 12`

### Constants (watch exact namespaces!)
- `BambuLabAccountConsts` (`Gsx.BambuLabPrinter.Localization.Accounts`):
  - `MaxAccountLength = 128`, `MaxUserNameLength = 128`, `MaxEncryptedSecretLength = 4096`
- `DeviceConsts` (`Gsx.BambuLabPrinter.Localization.Devices`):
  - `MaxNameLength = 128`, `MaxSerialLength = 64`, `MaxModelNameLength = 64`, `MaxProductNameLength = 64`, `MaxIpAddressLength = 64`, `MaxEncryptedAccessCodeLength = 1024`
- `DeviceNotificationConsts` (`Gsx.BambuLabPrinter.Notifications`):
  - `ConsoleProviderName = "Console"`, `MaxProviderNameLength = 64`, `MaxCustomTemplateLength = 2000`, `MaxParametersJsonLength = 4096`, `MaxCultureNameLength = 32`, `MaxActiveScheduleCronLength = 256`, `MaxTimeZoneIdLength = 64`

### Error Codes (`BambuLabPrinterErrorCodes`)
- `Accounts` (`BambuLabPrinter:Account`):
  - `AccountAlreadyExist` (`:0001`), `CloudTypeNotSupport` (`:0002`), `LoginFailed` (`:0003`), `NotOwner` (`:0004`), `SessionExpired` (`:0007`) — `:0005`/`:0006` unused.
- `Devices` (`BambuLabPrinter:Device`):
  - `NotFoundFromCloud` (`:0001`), `DeviceAlreadyExist` (`:0002`), `LanConfigurationRequired` (`:0003`), `NotOwner` (`:0004`), `CloudAccountRequired` (`:0005`), `WriteControlRejected` (`:0006`), `UnknownNotificationProvider` (`:0007`), `InvalidNotificationScheduleCron` (`:0008`), `InvalidNotificationTimeZone` (`:0009`).

### Distributed Event ETOs (`Gsx.BambuLabPrinter.Events`, `[Serializable]`, `IMultiTenant`)
| ETO Class | `[EventName]` | Key Fields |
|---|---|---|
| `PrinterStatusChangedEto` | `Gsx.BambuLabPrinter.PrinterStatusChanged` | `DeviceId`, `TenantId`, `OwnerId`, `Serial`, `DeviceName`, `PreviousGcodeState`, `CurrentGcodeState`, `CurrentStage`, `ProgressPercent`, `FileName`, `OccurredAtUtc` |
| `PrintJobFinishedEto` | `Gsx.BambuLabPrinter.PrintJobFinished` | `DeviceId`, `TenantId`, `OwnerId`, `Serial`, `DeviceName`, `IsSucceeded`, `FinalGcodeState`, `FileName`, `OccurredAtUtc` |
| `PrinterOnlineStateChangedEto` | `Gsx.BambuLabPrinter.PrinterOnlineStateChanged` | `DeviceId`, `TenantId`, `OwnerId`, `Serial`, `DeviceName`, `IsOnline`, `OccurredAtUtc` |
| `PrinterHmsFaultEto` | `Gsx.BambuLabPrinter.PrinterHmsFault` | `DeviceId`, `TenantId`, `OwnerId`, `Serial`, `DeviceName`, `FaultCodes`, `OccurredAtUtc` |

### Notification Schedule Utility
`NotificationScheduleCronHelper` (`Gsx.BambuLabPrinter.Notifications`):
- Parses standard 5-field Vixie Cron (`minute hour dom month dow`) with up to `MaxClauses = 16` semicolon/newline-separated clauses, `JAN..DEC`/`SUN..SAT`/`7->0` aliases, steps/ranges, and Vixie DOM-or-DOW matching when both are restricted.
- Exposes `TryParseSchedule`, `IsMatch` (empty/unparseable defaults to `true`), `TryBuildDailyWindowCron` (handles overnight windows such as `22:00`-`08:00`), `TryExtractDailyWindow`, and `IsValidTimeZoneId` (`TimeZoneInfo.TryFindSystemTimeZoneById` + length check).

---

## 3. `Gsx.BambuLabPrinter.Domain`

> **Naming & Boundary Notes**:
> - Aggregate roots are named **`BambuLabAccount`** and **`Device`** (not `BambuCloudAccount` / `PrinterDevice`).
> - Secret encryption/decryption happens in `Application` (`IBambuCredentialProtector`); Domain only stores ciphertext decorated with `[DisableAuditing]`.
> - Notification provider contracts (`IBambuNotificationProvider`, `PrinterNotificationContext`) live in `Application`, not `Domain`.

### DB Properties (`BambuLabPrinterDbProperties`)
- `DbTablePrefix = "BambuLabPrinter"`, `DbSchema = null`, `ConnectionStringName = "BambuLabPrinter"`.

### Aggregates & Child Entities

1. **`BambuLabAccount : FullAuditedAggregateRoot<Guid>, IMultiTenant`** (`Accounts/BambuLabAccount.cs`)
   - Inherits `ConcurrencyStamp`, `ExtraProperties`, soft-delete & full auditing.
   - Fields: `TenantId`, `OwnerId`, `Account`, `LoginMethod`, `[DisableAuditing] EncryptedPassword`, `[DisableAuditing] EncryptedAccessToken`, `[DisableAuditing] EncryptedRefreshToken`, `TokenExpiresAtUtc`, `UserName` (MQTT `u_<uid>`), `CloudType`.
   - `internal` constructor — create via `BambuLabAccountManager`.
   - Invariants & methods:
     - `SetPasswordCredentials(encryptedPassword, loginMethod)`: requires non-empty `encryptedPassword` when `loginMethod == Password`; enforces `MaxEncryptedSecretLength`.
     - `UpdateCloudSession(loginMethod, encryptedAccessToken, encryptedRefreshToken, tokenExpiresAtUtc, userName)`: requires non-empty access token & username; normalizes expiry to `DateTimeKind.Utc`.
     - `SetUserName(userName)`: non-empty, max `128`.
     - `HasValidSession(DateTime nowUtc)`: returns `false` if `EncryptedAccessToken` is blank; `true` if `TokenExpiresAtUtc == null`; otherwise requires `expiresUtc > nowUtc.ToUniversalTime().AddMinutes(1)` (1-minute safety buffer).

2. **`Device : FullAuditedAggregateRoot<Guid>, IMultiTenant`** (`Devices/Device.cs`)
   - Inherits `ConcurrencyStamp`, `ExtraProperties`, soft-delete & full auditing.
   - Fields: `TenantId`, `OwnerId`, `AccountId` (`Guid?`, loose ID reference — no FK to `BambuLabAccount`), `Serial`, `Name`, `ModelName`, `ProductName`, `ConnectionMode`, `IpAddress`, `[DisableAuditing] EncryptedAccessCode`, `IsEnabled` (default `true`), `AutoConnect`, `ICollection<DeviceNotificationRule> NotificationRules`.
   - `internal` constructor — create via `DeviceManager`.
   - Invariants & methods:
     - `SetName(name)`: non-empty, max `128`.
     - `SetEnabled(isEnabled)`: disabling automatically forces `AutoConnect = false`.
     - `SetAutoConnect(autoConnect)`: evaluates `IsEnabled && autoConnect` (cannot auto-connect a disabled device).
     - `ConfigureConnection(mode, ipAddress, encryptedAccessCode)`:
       - `Cloud` or `Hybrid` requires `AccountId.HasValue` -> else `Devices.CloudAccountRequired`.
       - `Lan` or `Hybrid` requires non-empty `ipAddress` AND `encryptedAccessCode` -> else `Devices.LanConfigurationRequired`.
       - Keeps existing `EncryptedAccessCode` if incoming ciphertext is blank (e.g., switching to `Cloud`).
     - `UpdateCloudSyncInfo(name, modelName, productName, encryptedAccessCode)`: updates name and any non-empty metadata/access code.
     - `SetNotificationRules(IEnumerable<DeviceNotificationRuleSpec> specs, Func<Guid> guidFactory)`: deduplicates by `(TriggerState, ProviderName.ToUpperInvariant())` (last-wins), removes obsolete rules, updates matching rules in-place, inserts new rules with pre-generated GUIDs.

3. **`DeviceNotificationRule : Entity<Guid>`** (`Devices/DeviceNotificationRule.cs`) — child entity owned by `Device`
   - Fields: `DeviceId`, `TriggerState`, `ProviderName`, `IsEnabled`, `CustomTemplate`, `ParametersJson`, `CultureName`, `ActiveScheduleCron`, `TimeZoneId`, computed `IsAllDay => string.IsNullOrWhiteSpace(ActiveScheduleCron)`.
   - `SetActiveSchedule(activeScheduleCron, timeZoneId)`: blank cron clears BOTH `ActiveScheduleCron` and `TimeZoneId` to `null`; non-blank cron validates & normalizes via `NotificationScheduleCronHelper.TryParseSchedule` (`Devices.InvalidNotificationScheduleCron`); non-blank `timeZoneId` validates via `IsValidTimeZoneId` (`Devices.InvalidNotificationTimeZone`).
   - `IsActiveAt(DateTime localDateTime)`: returns `true` when `IsAllDay`, else delegates to `NotificationScheduleCronHelper.IsMatch`.
   - Value spec record: `DeviceNotificationRuleSpec` (`Devices/DeviceNotificationRuleSpec.cs`).

4. **`BambuLabPrinterUser : AggregateRoot<Guid>, IUser, IUpdateUserData`** (`Users/BambuLabPrinterUser.cs`)
   - Module-local shadow user synchronized via `BambuLabPrinterUserLookupService` (`UserLookupService<BambuLabPrinterUser, IBambuLabPrinterUserRepository>`).

### Domain Services, Exceptions & Repository Contracts
- `BambuLabAccountManager : DomainService`: enforces uniqueness via `IBambuLabAccountRepository.ExistsAsync(account, cloudType)` -> `BambuLabAccountAlreadyExistsException` (`:Account:0001`).
- `BambuLabCloudTypeNotSupportException` (`:Account:0002`).
- `DeviceManager : DomainService`:
  - `CreateCloudDeviceAsync(account, ...)`: checks `IDeviceRepository.ExistsAsync(serial.Trim())` -> `DeviceAlreadyExistsException` (`:Device:0002`); selects `Hybrid` if LAN IP provided else `Cloud`; inherits `account.OwnerId` & `account.Id`; defaults empty `modelName`/`productName` to `"Unknown"` / `"Bambu Printer"`.
  - `CreateLanDeviceAsync(ownerId, ...)`: checks duplicate serial; creates `Lan` device with `AccountId = null`.
- Repositories:
  - `IBambuLabAccountRepository`: `ExistsAsync`, `GetListAsync`, `GetCountAsync`.
  - `IDeviceRepository`: `ExistsAsync`, `GetAutoConnectDevicesAsync`, `GetEnabledNotificationRulesAsync`, `GetListAsync`, `GetCountAsync`.
  - `IBambuLabPrinterUserRepository` & `IBambuLabPrinterUserLookupService`.

---

## 4. `Gsx.BambuLabPrinter.EntityFrameworkCore`

### Module & DbContext
- `BambuLabPrinterEntityFrameworkCoreModule` registers `AddAbpDbContext<BambuLabPrinterDbContext>` with custom repositories for `BambuLabAccount`, `Device`, and `BambuLabPrinterUser`, and configures `DefaultWithDetailsFunc` on `Device` to `.Include(x => x.NotificationRules)`.
- `BambuLabPrinterDbContext` (`[ConnectionStringName("BambuLabPrinter")]`) implements `IBambuLabPrinterDbContext` with `DbSet`s: `Users`, `BambuLabAccounts`, `Devices`, `DeviceNotificationRules`.

### Provider-Agnostic Table Mappings (`ConfigureBambuLabPrinter`)
Keep all mappings in `BambuLabPrinterDbContextModelCreatingExtensions.cs` strictly provider-agnostic (no SQLite/PostgreSQL-only column types, raw DDL, or dialect collations):

| Table (`BambuLabPrinter*`) | Key Constraints | Indexes |
|---|---|---|
| `BambuLabPrinterUsers` | `ConfigureByConvention()`, `ConfigureAbpUser()`, `ApplyObjectExtensionMappings()` | `(TenantId, UserName)`, `(TenantId, Email)` |
| `BambuLabPrinterAccounts` | `Account` (req, 128), `UserName` (req, 128), encrypted fields (4096) | Non-unique: `(TenantId, Account, CloudType, IsDeleted)`, `(TenantId, OwnerId)` |
| `BambuLabPrinterDevices` | `Name` (req, 128), `Serial`/`ModelName`/`ProductName`/`IpAddress` (64), `EncryptedAccessCode` (1024); `HasMany(NotificationRules)` cascade delete | Non-unique: `(TenantId, Serial, IsDeleted)`, `(TenantId, OwnerId)`, `(TenantId, AccountId)`, `(IsEnabled, AutoConnect)` |
| `BambuLabPrinterDeviceNotificationRules` | **`Property(Id).ValueGeneratedNever()`**, `ProviderName` (req, 64), `CustomTemplate` (2000), `ParametersJson` (4096), `CultureName` (32), `ActiveScheduleCron` (256), `TimeZoneId` (64) | **UNIQUE**: `(DeviceId, TriggerState, ProviderName)` |

> **Why `Account`/`Device` uniqueness indexes are non-unique**: Soft-deleted rows share `(TenantId, Serial)` / `(TenantId, Account, CloudType)` in the table; active uniqueness is enforced in `BambuLabAccountManager` / `DeviceManager` via `ExistsAsync` (which honors ABP soft-delete + tenant filters).

### Custom Repositories & Critical EF Core Invariant
- **`EfCoreDeviceRepository.UpdateAsync` override**: Calls `dbContext.ChangeTracker.DetectChanges()` when the aggregate is already tracked before `base.UpdateAsync(...)`. Together with `ValueGeneratedNever()` on `DeviceNotificationRule.Id`, this prevents EF Core from misclassifying newly added pre-generated-GUID notification rule child rows as `Modified` (which would throw a spurious concurrency exception on update). **Never remove `ValueGeneratedNever()` or this `DetectChanges()` override.**
- **`EfCoreDeviceRepository.GetEnabledNotificationRulesAsync(deviceId, triggerState)`**: Uses `AsNoTracking()` and joins through `Device` (`d.Id == deviceId && d.IsEnabled`) so soft-deleted, cross-tenant, and disabled devices return zero rules.
- **Sorting**: Both `EfCoreBambuLabAccountRepository` and `EfCoreDeviceRepository` use explicit switch-based sort whitelists defaulting to `CreationTime desc, Id asc` (deterministic and provider-safe).

---

## 5. `Gsx.BambuLabPrinter.Installer`

Minimal ABP module installer (`BambuLabPrinterInstallerModule` + `Gsx.BambuLabPrinter.abpmdl`) used by ABP CLI/Studio module packaging. Note that `Gsx.BambuLabPrinter.abpmdl` retains legacy template entries (e.g., MongoDB/Blazor/AuthServer) that do not exist in `Gsx.BambuLabPrinter.sln`.

# `Gsx.MiHome` — Layer Details, APIs, Web UI & Tests

Module root: `BambuLab.Net/abp/modules/Gsx.MiHome/`

---

## 1. Module Dependency Graph

- `MiHomeDomainSharedModule` -> `AbpValidationModule`, `AbpDddDomainSharedModule` (embeds `/Gsx/MiHome/Localization/MiHome` for `MiHomeResource`, default `"zh-Hans"`, maps exception namespace `"MiHome"`).
- `MiHomeDomainModule` -> `AbpDddDomainModule`, `MiHomeDomainSharedModule`.
- `MiHomeApplicationContractsModule` -> `MiHomeDomainSharedModule`, `AbpDddApplicationContractsModule`, `AbpAuthorizationModule`.
- `MiHomeApplicationModule` -> `MiHomeDomainModule`, `MiHomeApplicationContractsModule`, `AbpDddApplicationModule`, `AbpMapperlyModule`, `AbpCachingModule`. Registers `AddMapperlyObjectMapper<MiHomeApplicationModule>()` and `TryAddSingleton` for `IMiHomePassportClient`, `IMiHomeCloudClient`, and `IMiotSpecClient`.
- `MiHomeEntityFrameworkCoreModule` -> `MiHomeDomainModule`, `AbpEntityFrameworkCoreModule` (registers `MiHomeDbContext` + `EfCoreMiHomeAccountRepository` + `EfCoreMiHomeSpeakerRepository`).
- `MiHomeHttpApiModule` -> `MiHomeApplicationContractsModule`, `AbpAspNetCoreMvcModule` (adds `AbpUiResource` base type).
- `MiHomeWebModule` -> `MiHomeApplicationContractsModule`, `MiHomeHttpApiModule`, `AbpAspNetCoreMvcUiThemeSharedModule` (registers `MiHomeMenuContributor`, embedded VFS, and `AuthorizePage` on `/MiHome/Accounts/Index` & `/MiHome/Speakers/Index`).

---

## 2. Domain.Shared & Domain

### Constants, Enums & Error Codes
- `MiHomeAccountConsts`: `MaxXiaomiUserIdLength=64`, `MaxCUserIdLength=128`, `MaxDisplayNameLength=128`, `MaxDeviceIdLength=64`, `MaxEncryptedSecretLength=4096`.
- `MiHomeSpeakerConsts`: `MaxDidLength=64`, `MaxNameLength=128`, `MaxModelLength=128`, `MaxSpeechTextLength=1000`, `DefaultTtsSiid=5`, `DefaultTtsAiid=1`.
- `MiHomeAccountLoginMethod`: `QrCode = 1`, `ManualToken = 2`.
- `MiHomeErrorCodes`:
  - `Accounts`: `AlreadyExists`, `QrTicketExpired`, `LoginFailed`, `SessionExpired`, `AccessDenied` (`MiHome:Accounts:*`).
  - `Speakers`: `AlreadyExists`, `NotSelected`, `NotAvailable`, `SpeakFailed`, `AccessDenied` (`MiHome:Speakers:*`).
- `MiHomeResource` also stores the XiaoAi notification plugin's localization keys (`Notification:Provider:XiaoAi`, `Notification:Provider:XiaoAiDesc`, `Notification:Param:SpeakerIds`, `Notification:Param:SpeakerIdsEmptyHint`, `Notification:TestPrefix`).

### Aggregates & Persistence (`MiHomeDbProperties`: prefix `"MiHome"`, connection `"MiHome"`)
1. **`MiHomeAccount : FullAuditedAggregateRoot<Guid>, IMultiTenant`** (table `MiHomeAccounts`):
   - Fields: `TenantId`, `OwnerId`, `XiaomiUserId`, `CUserId?`, `DisplayName` (defaults to `$"MiHome ({XiaomiUserId})"`), `LoginMethod`, `DeviceId` (defaults to `"ABCDEFABCDEFG"`), `[DisableAuditing]` `EncryptedServiceToken`/`EncryptedSsecurity`/`EncryptedPassToken?`, `TokenExpiresAtUtc?`.
   - Methods: `SetDisplayName`, `UpdateCloudSession` (normalizes expiry to UTC), `HasValidSession(nowUtc)` (2-minute buffer).
   - Indexes: `(TenantId, OwnerId, XiaomiUserId, IsDeleted)`, `(TenantId, OwnerId)`.
2. **`MiHomeSpeaker : FullAuditedAggregateRoot<Guid>, IMultiTenant`** (table `MiHomeSpeakers`):
   - Fields: `TenantId`, `OwnerId`, `AccountId`, `Did`, `Name`, `Model`, `TtsSiid`, `TtsAiid`, `IsOnline`, `IsEnabled`.
   - Methods: `SetName`, `SetTtsAction(siid, aiid)` (`> 0`), `SetEnabled`, `UpdateFromCloudSync(accountId, cloudName, model, isOnline, resolvedSiid?, resolvedAiid?)`.
   - Indexes: `(TenantId, OwnerId, Did, IsDeleted)`, `(TenantId, OwnerId, IsEnabled)`, `(TenantId, AccountId)`.
- Repositories (`EfCoreMiHomeAccountRepository`, `EfCoreMiHomeSpeakerRepository`) use explicit allow-listed sorting (`CreationTime desc, Id asc` for accounts; `Name asc, Id asc` for speakers).

---

## 3. Permissions, Application Services & HTTP API

### Permissions (`MiHomePermissions`, group `"MiHome"`)
- `MiHome.Accounts`: `Default`, `.Create`, `.Update`, `.Delete`, `.ManageAll`
- `MiHome.Speakers`: `Default`, `.Sync`, `.Update`, `.Delete`, `.Speak`, `.ManageAll`

### Explicit REST Controllers (`[Area("mihome")]`, `[RemoteService(Name = "MiHome")]`)
- **`MiHomeAccountController` (`api/mihome/accounts`)** -> `MiHomeAccountAppService`:
  - `POST qr-login/start` (`Accounts.Create`): calls `IMiHomePassportClient.StartQrLoginAsync`, caches `MiHomeQrLoginCacheItem` in `IDistributedCache` (`[CacheName("MiHomeQrLoginTicket")]`, TTL `Max(TimeoutSeconds + 30, 120)`s) bound to `(TenantId, OwnerId)`.
  - `POST qr-login/poll` (`Accounts.Create`): verifies cache tenant+owner match, polls Passport (8s cap), keeps cache on `Pending` else removes; on `Succeeded`, updates `TargetAccountId` (checks `Accounts.Update` + ownership + optional `ConcurrencyStamp`) or upserts `(currentUserId, session.XiaomiUserId)`.
  - `POST token` (`Accounts.Create`): generates `DeviceId`, validates via `IMiHomeCloudClient.ValidateSessionAsync`, creates account.
  - `PUT {id:guid}/token` (`Accounts.Update`): validates ownership, session, and `ConcurrencyStamp`; preserves existing `EncryptedPassToken` when blank.
  - `GET {id:guid}`, `GET ""` (`Accounts.Default`), `DELETE {id:guid}` (`Accounts.Delete` — also soft-deletes linked speakers).
- **`MiHomeSpeakerController` (`api/mihome/speakers`)** -> `MiHomeSpeakerAppService`:
  - `POST sync` (`Speakers.Sync`): fetches cloud devices with auto-refresh retry, runs `IMiotSpecClient.IsLikelySpeakerCandidate` + `ResolveXiaoAiTtsActionAsync` (fallback `5/1`), includes speakers (or all devices when `IncludeAllDevices == true`), upserts by `(account.OwnerId, did)`.
  - `GET {id:guid}`, `GET ""` (`Speakers.Default`), `PUT {id:guid}` (`Speakers.Update`, enforces `ConcurrencyStamp`, `TtsSiid`/`TtsAiid` `[Range(1,999)]`), `POST {id:guid}/speak` (`Speakers.Speak`, normalizes text + auto-refresh retry), `DELETE {id:guid}` (`Speakers.Delete`).
- **`[IntegrationService] IMiHomeVoiceIntegrationService`** (in-process only, no controller, no `[Authorize]`):
  - `GetAvailableTargetsForOwnerAsync(tenantId, ownerId)` -> enabled speakers sorted by `Name asc`.
  - `SpeakToTargetsAsync(MiHomeVoiceBroadcastInputDto)` -> normalizes text, switches tenant, filters `OwnerId == input.OwnerId && IsEnabled`, caches loaded `MiHomeAccount` per `AccountId`, retries once on `IsAuthExpired`, throws `MiHome:Speakers:SpeakFailed` if `ThrowOnAnyFailure && Failures.Count > 0`.

### Mapperly Mappers
- `MiHomeAccountToDtoMapper`: injects `IClock`, computes `HasValidSession`, forces UTC on `TokenExpiresAtUtc`, maps `ExtraProperties`.
- `MiHomeSpeakerToDtoMapper`: ignores `AccountDisplayName` (enriched by service), maps `ExtraProperties`.

---

## 4. Web UI (`Gsx.MiHome.Web`) & Tests (`Gsx.MiHome.EntityFrameworkCore.Tests`)

- **Menu (`MiHomeMenuContributor`)**: Main menu group `"MiHome"` (`fa fa-volume-up`) -> `/MiHome/Speakers` (`fa fa-bullhorn`) & `/MiHome/Accounts` (`fa fa-qrcode`).
- **Pages**:
  - `Pages/MiHome/Accounts/Index.cshtml` + `index.js`: `#BindMiAccountModal` with QR Login tab (`while` polling loop guarded by `pollGeneration` + 1s countdown, stops on modal hide/tab switch) and Manual Token tab (supports both create and re-auth with `concurrencyStamp`).
  - `Pages/MiHome/Speakers/Index.cshtml` + `index.js`: account filter/sync bar (`?accountId=` query support + `CheckIncludeAllDevices`), inline `IsEnabled` toggle (with `concurrencyStamp` & revert on error), `#SpeakTestModal`, `#EditSpeakerModal` (Name/SIID/AIID/IsEnabled), delete confirmation.
  - `wwwroot/css/mihome.css`: overrides LeptonXLite 6.0 `bootstrap-dim` table variables inside `.mihome-panel .table`.
- **Integration Tests (`MiHomeEntityFrameworkCoreTestModule` + `MiHomeAndBridgeIntegration_Tests`)**:
  - Single in-memory SQLite connection creating tables for **both** `MiHomeDbContext` and `BambuLabPrinterDbContext`; replaces Passport/Cloud/MiotSpec clients, principal accessor (`UserAId`), and permission checker (`*.ManageAll` gated by `TestGrantManageAll=true`).
  - Verifies QR login -> speaker sync (filtering non-speakers & resolving `lx06` 5/1 + `l05c` 5/3) -> `XiaoAiNotificationProvider` dynamic multiselect options & dual-speaker TTS broadcast -> ownership isolation, `ManageAll` visibility, and `ConcurrencyStamp` conflict (`AbpDbConcurrencyException`).

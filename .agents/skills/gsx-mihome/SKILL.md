---
name: gsx-mihome
description: "Develop, modify, debug, or test the `Gsx.MiHome` ABP Framework module (`BambuLab.Net/abp/modules/Gsx.MiHome/*`). Use whenever working on `MiHomeAccount`, `MiHomeSpeaker`, Xiaomi Passport QR login or manual token binding, `MiHomeSessionManager` auto-refresh, `MiHomeSpeakerAppService` cloud sync / MIoT-Spec TTS discovery / speech text normalization, `IMiHomeVoiceIntegrationService` cross-module voice broadcast contract, `MiHomeDbContext`, `MiHomeAccountController`, `MiHomeSpeakerController`, `/MiHome/Accounts` or `/MiHome/Speakers` Razor Pages, or `Gsx.MiHome.EntityFrameworkCore.Tests`."
metadata:
  short-description: ABP Xiaomi MiHome accounts & XiaoAi speaker module
---

# `Gsx.MiHome` Handover Guide

`Gsx.MiHome` is a standalone layered ABP Framework `11.0.1` module (`.NET 11`, **Volo.Abp.Mapperly**, **Entity Framework Core**) wrapping `MiHome.Sdk` to manage per-user Xiaomi MiHome accounts and XiaoAi smart speakers, and exposing an `[IntegrationService]` voice-broadcast API consumed by `Gsx.BambuLabPrinter.Notifications.MiHome`.

> Pair this skill with `abp-framework-development` for ABP rules and `mihome-sdk` when changing underlying Xiaomi Passport / MIoT RC4 / MIoT-Spec protocol behavior.

Module root: `BambuLab.Net/abp/modules/Gsx.MiHome/` (no standalone `.sln`; all 8 projects are registered in `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/Gsx.BambuLabPrinter.sln`). Inherits `Gsx.MiHome/common.props` (`Version=0.2.0`, `LangVersion=latest`, `AbpProjectType=module`) and `BambuLab.Net/abp/Directory.Build.props`.

## Layer & Project Inventory (8 `.csproj` files — no `HttpApi.Client` or `Installer`)

| Layer | Project Path (under `Gsx.MiHome/`) | Key Purpose |
|---|---|---|
| `Domain.Shared` | `src/Gsx.MiHome.Domain.Shared` | `MiHomeAccountConsts`, `MiHomeSpeakerConsts`, `MiHomeAccountLoginMethod`, `MiHomeErrorCodes`, `MiHomeResource` (`zh-Hans` default, `en`/`zh-Hans` JSON — also hosts XiaoAi notification localization keys) |
| `Domain` | `src/Gsx.MiHome.Domain` | `MiHomeAccount`, `MiHomeSpeaker` (`FullAuditedAggregateRoot<Guid>, IMultiTenant`), `MiHomeAccountManager`, `MiHomeSpeakerManager`, repo interfaces, `MiHomeDbProperties` (`MiHome` prefix) |
| `Application.Contracts` | `src/Gsx.MiHome.Application.Contracts` | Permissions (`MiHome.Accounts.*`, `MiHome.Speakers.*`, `ManageAll`), `IMiHomeAccountAppService`, `IMiHomeSpeakerAppService`, `[IntegrationService] IMiHomeVoiceIntegrationService`, validated DTOs |
| `Application` | `src/Gsx.MiHome.Application` | AppServices (`[RemoteService(false)]`), `MiHomeVoiceIntegrationService`, Mapperly mappers, `MiHomeSessionManager`, `MiHomeCredentialProtector`, `MiHomeResourceAccessChecker`, singleton `MiHome.Sdk` clients |
| `EntityFrameworkCore` | `src/Gsx.MiHome.EntityFrameworkCore` | `MiHomeDbContext` (`ConfigureMiHome()`), `EfCoreMiHomeAccountRepository`, `EfCoreMiHomeSpeakerRepository` |
| `HttpApi` | `src/Gsx.MiHome.HttpApi` | `MiHomeAccountController` (`api/mihome/accounts`), `MiHomeSpeakerController` (`api/mihome/speakers`) |
| `Web` | `src/Gsx.MiHome.Web` | `MiHomeMenuContributor`, Razor Pages `/MiHome/Accounts` & `/MiHome/Speakers`, embedded JS/CSS |
| `EntityFrameworkCore.Tests` | `test/Gsx.MiHome.EntityFrameworkCore.Tests` | End-to-end SQLite integration tests covering QR login, speaker sync, ownership/ManageAll, concurrency, and XiaoAi bridge |

Read [layers, APIs, Web UI, and tests](./references/layers-and-web.md) for exact entity methods, DTO contracts, routes, QR cache lifecycle, and Razor/JS behavior.

## Key Invariants & Gotchas

1. **Per-Owner Uniqueness & Isolation**:
   - Uniqueness is scoped per `(TenantId, OwnerId, XiaomiUserId)` on `MiHomeAccount` and `(TenantId, OwnerId, Did)` on `MiHomeSpeaker` (enforced in `MiHomeAccountManager` / `MiHomeSpeakerManager`, non-unique DB indexes to support soft delete).
   - Every user-facing AppService call MUST pass through `MiHomeResourceAccessChecker` (locked to `OwnerId == CurrentUser.Id` unless `Accounts.ManageAll` / `Speakers.ManageAll` is granted).
   - `MiHomeAccountAppService.DeleteAsync` explicitly soft-deletes all linked `MiHomeSpeaker` records because there is no DB foreign key cascade.
2. **Encrypted Credentials at Rest**:
   - `EncryptedServiceToken`, `EncryptedSsecurity`, and `EncryptedPassToken` are `[DisableAuditing]` and encrypted via `IMiHomeCredentialProtector` (`IStringEncryptionService`). Never return secrets on `MiHomeAccountDto`.
   - `MiHomeApplicationModule` sets the same dev fallback `AbpStringEncryptionOptions.DefaultPassPhrase = "GsxBambuLabPrinterDefaultKey2026!"` when blank; production hosts must override it consistently.
3. **Automatic `passToken` Session Refresh (`MiHomeSessionManager`)**:
   - `MiHomeAccount.HasValidSession(nowUtc)` uses a 2-minute safety buffer. When expired or on `MiHomeCloudException.IsAuthExpired`, `MiHomeSessionManager` refreshes via `IMiHomePassportClient.RefreshSessionAsync` (if `EncryptedPassToken` is present) and persists updated tokens in a **separate non-transactional UOW** (`requiresNew: true, isTransactional: false`).
4. **Cross-Module Integration Boundary (`IMiHomeVoiceIntegrationService`)**:
   - `MiHomeVoiceIntegrationService` carries `[RemoteService(false)]` and **no `[Authorize]`** (it is called from background MQTT event handlers without `ICurrentUser` and has no HTTP controller).
   - Always pass explicit `TenantId` and `OwnerId`; `SpeakToTargetsAsync` switches `CurrentTenant.Change(input.TenantId)` and filters speakers strictly by `s.OwnerId == input.OwnerId && s.IsEnabled`.
5. **XiaoAi TTS Text Sanitization (`MiHomeSpeakerAppService.NormalizeSpeechText`)**:
   - Strips everything except letters, digits, `,`, `，`, `.`, `。` (suppresses leading/consecutive punctuation) and truncates to `1000` chars.
6. **QR Re-Login Permission Quirk**:
   - `MiHomeAccountAppService.PollQrLoginAsync` carries `[Authorize(MiHomePermissions.Accounts.Create)]` even when updating an existing `TargetAccountId` (where it also dynamically checks `Accounts.Update`). Users with only `Accounts.Update` (without `Accounts.Create`) cannot use QR re-login.
7. **Concurrency & Multi-Provider Migrations**:
   - `UpdateTokenAsync`, `UpdateAsync` (speaker), and QR re-login (when stamp supplied) enforce `ConcurrencyStamp`.
   - Keep `ConfigureMiHome()` provider-agnostic; both `UnifiedDbContext` and `HttpApi.Host` call `modelBuilder.ConfigureMiHome()`, so any schema change requires regenerating host migrations (see `gsx-bambulab-printer-hosts`).
8. **Web Styling & `NUglify`**:
   - `Gsx.MiHome.Web/wwwroot/css/mihome.css` overrides LeptonXLite 6.0 `bootstrap-dim` dark table variables inside `.mihome-panel .table`. Keep JS scripts `NUglify`-safe (`function init(root)` without early top-level returns).

## Build & Test Commands

```bash
# Run Gsx.MiHome + XiaoAi notification bridge integration tests (2 comprehensive [Fact] suites)
dotnet test BambuLab.Net/abp/modules/Gsx.MiHome/test/Gsx.MiHome.EntityFrameworkCore.Tests/Gsx.MiHome.EntityFrameworkCore.Tests.csproj

# Also run MiHome.Sdk unit tests when changing protocol behavior
dotnet test MiHome.Sdk/tests/MiHome.Sdk.Tests/MiHome.Sdk.Tests.csproj
```

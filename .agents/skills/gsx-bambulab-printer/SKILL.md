---
name: gsx-bambulab-printer
description: "Develop, modify, debug, or test the core `Gsx.BambuLabPrinter` ABP Framework module (`BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/src/*` and `test/*`). Use whenever working on `BambuLabAccount` or `Device` aggregates, `DeviceNotificationRule`, `BambuLabPrinterDbContext`, `BambuLabAccountAppService`, `DeviceAppService`, `PrinterRuntimeAppService`, `PrinterSessionManager` session pooling/caching/distributed events, `PrinterNotificationEventHandler` / `IBambuNotificationProvider` abstractions, `HttpApi` controllers, `HttpApi.Client` dynamic proxies, Razor Pages/JS workbench UI (`Accounts`, `Devices`, `Console`, `_NotificationSettingsModal`), or the module's Domain/Application/EF Core test suites."
metadata:
  short-description: Core ABP Bambu Lab printer fleet module
---

# `Gsx.BambuLabPrinter` Core Module Handover Guide

`Gsx.BambuLabPrinter` is the primary layered DDD module of the platform (`.NET 11`, **ABP `11.0.1`**, **Volo.Abp.Mapperly / Riok.Mapperly `4.3.1`**, **Entity Framework Core**). It wraps `BambuLab.Sdk` into a multi-tenant, per-user-isolated fleet management system with live MQTT session pooling, distributed event notifications, explicit REST controllers, and an MVC/Razor workbench UI.

> Always pair this module skill with `abp-framework-development` when making ABP changes. For host composition, `UnifiedDbContext`, multi-provider migrations (`SQLite` + `PostgreSQL`), Docker, and CI/CD, see `gsx-bambulab-printer-hosts`.

Module root: `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/` (solution `Gsx.BambuLabPrinter.sln` is the main multi-module solution for the entire ABP ecosystem).

## Layer & Project Map (14 `.csproj` files in `src/` + `test/`)

| Layer | Project Path | Purpose | Detailed Reference |
|---|---|---|---|
| `Domain.Shared` | `src/Gsx.BambuLabPrinter.Domain.Shared` | Enums, `*Consts`, `BambuLabPrinterErrorCodes`, `en`/`zh-Hans` localization, 4 distributed ETOs, `NotificationScheduleCronHelper` | [domain-and-efcore.md](./references/domain-and-efcore.md) |
| `Domain` | `src/Gsx.BambuLabPrinter.Domain` | `BambuLabAccount`, `Device`, `DeviceNotificationRule`, `BambuLabPrinterUser`, managers, repo interfaces | [domain-and-efcore.md](./references/domain-and-efcore.md) |
| `EntityFrameworkCore` | `src/Gsx.BambuLabPrinter.EntityFrameworkCore` | `BambuLabPrinterDbContext`, provider-agnostic mappings, custom repos (`DetectChanges()` fix) | [domain-and-efcore.md](./references/domain-and-efcore.md) |
| `Installer` | `src/Gsx.BambuLabPrinter.Installer` | ABP module installer (`Gsx.BambuLabPrinter.abpmdl`) | [domain-and-efcore.md](./references/domain-and-efcore.md) |
| `Application.Contracts` | `src/Gsx.BambuLabPrinter.Application.Contracts` | Permissions (`Accounts.*`, `Devices.*`, `ManageAll`), 3 AppService interfaces, validated DTOs | [application-and-runtime.md](./references/application-and-runtime.md) |
| `Application` | `src/Gsx.BambuLabPrinter.Application` | 3 AppServices (`[RemoteService(false)]`), Mapperly mappers, `PrinterSessionManager`, `PrinterSessionReconcileWorker`, `IBambuNotificationProvider` & `PrinterNotificationEventHandler` | [application-and-runtime.md](./references/application-and-runtime.md) |
| `HttpApi` | `src/Gsx.BambuLabPrinter.HttpApi` | 3 thin controllers (47 endpoints under `api/bambulab-printer/{accounts,devices,runtime}`) | [httpapi-web-and-tests.md](./references/httpapi-web-and-tests.md) |
| `HttpApi.Client` | `src/Gsx.BambuLabPrinter.HttpApi.Client` | Dynamic C# HTTP client proxies (`AddHttpClientProxies`, no static `generate-proxy.json`) | [httpapi-web-and-tests.md](./references/httpapi-web-and-tests.md) |
| `Web` | `src/Gsx.BambuLabPrinter.Web` | Razor Pages (`Accounts`, `Devices`, `Console`, `_NotificationSettingsModal`), menu, embedded JS/CSS | [httpapi-web-and-tests.md](./references/httpapi-web-and-tests.md) |
| `TestBase` + `Domain.Tests` + `Application.Tests` + `EntityFrameworkCore.Tests` + `ConsoleTestApp` | `test/*` | Generic ABP test hierarchy (in-memory SQLite), fake SDK/cloud/email stubs, 15 concrete `[Fact]`s | [httpapi-web-and-tests.md](./references/httpapi-web-and-tests.md) |

## Non-Negotiable Module Invariants

1. **Exact Aggregate & Layer Placement**:
   - Aggregate roots are **`BambuLabAccount`** and **`Device`** (not `BambuCloudAccount`/`PrinterDevice`).
   - `BambuLabAccountConsts` and `DeviceConsts` reside in `Gsx.BambuLabPrinter.Localization.{Accounts|Devices}` namespaces.
   - `IBambuNotificationProvider` and `PrinterNotificationContext` live in **`Application`**, not `Domain`.
2. **Ownership Isolation & `ManageAll`**:
   - Every account/device read and mutation MUST pass through `BambuResourceAccessChecker`. Standard users are restricted to `OwnerId == CurrentUser.Id`; only `Accounts.ManageAll` / `Devices.ManageAll` can access other users' records within the same tenant.
   - During `ManageAll` edits to `UpdateNotificationSettingsAsync`, **preserve the owner's `CultureName` and `TimeZoneId`** unless explicitly overridden in the input DTO.
3. **Secrets & Auditing Hygiene**:
   - Encrypt/decrypt all passwords, tokens, and LAN access codes exclusively via `IBambuCredentialProtector` (`IStringEncryptionService`). Never expose secrets on output DTOs.
   - Keep `[DisableAuditing]` on all secret properties in entities and input DTOs; keep `BambuCloudHttpLoggingHandler` + `BambuSensitiveDataMasker` active on the `"BambuLabCloud"` `HttpClient`.
   - Production hosts must override the dev fallback `AbpStringEncryptionOptions.DefaultPassPhrase`.
4. **`ConcurrencyStamp` & Child Entity Persistence**:
   - Every mutable update (`UpdateCredentialsAsync`, `SyncSessionAsync`, `UpdateAsync`, `ConfigureConnectionAsync`, `SyncFromCloudAsync`, `UpdateNotificationSettingsAsync`) requires and assigns `ConcurrencyStamp` and must let `AbpDbConcurrencyException` propagate.
   - Do **not** remove `Property(Id).ValueGeneratedNever()` on `DeviceNotificationRule`, `EfCoreDeviceRepository.UpdateAsync`'s `ChangeTracker.DetectChanges()` call, or `UpdateNotificationSettingsAsync`'s explicit stamp check — together they prevent EF Core from mistreating newly inserted pre-GUID notification rules as `Modified`.
5. **Singleton Session Pool Multi-Tenancy (`PrinterSessionManager`)**:
   - Sessions are keyed by `"{tenantId ?? 'host'}:{deviceId:N}"` and guarded by `IAbpDistributedLock` (`bambulab:session:{key}`).
   - Always switch `ICurrentTenant.Change(tenantId)` and open a fresh `IServiceScope` + `IUnitOfWorkManager.Begin(requiresNew: true, ...)` for DB, distributed cache (`BambuLab:PrinterTelemetry`), and `IDistributedEventBus.PublishAsync(..., onUnitOfWorkComplete: false)` operations.
6. **Provider-Agnostic EF Core**:
   - Keep `BambuLabPrinterDbContextModelCreatingExtensions` dialect-agnostic. Whenever entity schemas change, generate migrations for **all** active host migration assemblies (see `gsx-bambulab-printer-hosts`).
7. **Explicit Controllers & Authorization Control**:
   - All 3 AppServices carry `[RemoteService(false)]`; new endpoints must be added to `HttpApi` controllers.
   - `SetChamberLightAsync` intentionally bypasses `ExecuteSignedControlAsync`; all other write controls must go through `ExecuteSignedControlAsync` to map `CommandRejectedByAuthorizationControl` -> `Devices.WriteControlRejected`.
8. **Production `NUglify` JS Minification Rule**:
   - In all `Gsx.BambuLabPrinter.Web` `<abp-script>` JS files, **never** write a top-level `if (!root) return;` guard before `const`/`let` + `function` declarations (breaks under Production `NUglify` minification with `ReferenceError`). Always wrap page code in `function init(root) { ... }` invoked at the end of the IIFE.

## Verification & Test Commands

```bash
# Primary module test suite (12 EF Core integration tests: Domain invariants + AppServices/Concurrency/Notifications + Multi-tenancy)
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/test/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests.csproj

# Concrete Application-layer Email provider tests (3 tests)
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/test/Gsx.BambuLabPrinter.Application.Tests/Gsx.BambuLabPrinter.Application.Tests.csproj

# Full ABP multi-module solution build & test
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/Gsx.BambuLabPrinter.sln
```

Note: Running `dotnet test` directly on `Gsx.BambuLabPrinter.Domain.Tests.csproj` discovers **0 tests** because `BambuLabDomainInvariant_Tests<TStartupModule>` is abstract and executes via `EfCoreDomainInvariant_Tests` in `EntityFrameworkCore.Tests`.

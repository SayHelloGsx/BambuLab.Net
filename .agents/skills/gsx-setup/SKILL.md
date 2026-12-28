---
name: gsx-setup
description: "Develop, extend, or debug the reusable `Gsx.Setup` ABP first-run initialization, local IPC, Safe Mode, live host reload, and `gsx-setup` CLI framework (`BambuLab.Net/abp/modules/Gsx.Setup/*`). Use whenever working on `Gsx.Setup.Protocol`, `SetupManager`, `ISetupStepContributor`, `SetupOptions`, `JsonFileSetupStateStore` (`setup-state.json`), `ISetupHostReloadCoordinator` / `HostLifecycleReloadCoordinator`, `SetupHostRunner` (`--setup-headless` offline worker & live reload loop), `SetupIpcServer` (Named Pipe / Unix Domain Socket / `setup.ipc.token`), `SetupSafeSettingStoreDecorator`, `SetupEnforcementMiddleware`, the standalone `/Setup` Web Wizard, `gsx-setup` CLI commands (`wizard`, `status`, `steps`, `get`, `test`, `set`, `apply`, `complete`, `reload`), or `Gsx.Setup` tests."
metadata:
  short-description: Reusable ABP first-run setup, IPC, reload & CLI framework
---

# `Gsx.Setup` Framework Handover Guide

`Gsx.Setup` is a reusable, product-agnostic ABP Framework `11.0.1` subsystem (`.NET 11`) providing:
- A pluggable step-contributor setup model (`ISetupStepContributor`) with conditional field visibility, secret scrubbing, and optimistic concurrency (`setup-state.json`).
- A zero-theme standalone Web Setup Wizard (`/Setup`) that permanently locks (`403 Forbidden`, `Setup:010001`) once initialization completes.
- Local authenticated IPC (Windows Named Pipe / Unix Domain Socket + 64-hex token) powering the **`gsx-setup`** CLI for both live management and offline headless recovery (`--setup-headless`).
- Degraded **Safe Mode** resilience and in-process DI container hot-reload (`SetupHostRunner`).

> For the printer-specific database/admin setup contributors (SQLite WAL, PostgreSQL migrations, `SetupAwareIdentityDataSeeder`), see `gsx-bambulab-printer-setup`.

Module root: `BambuLab.Net/abp/modules/Gsx.Setup/` (inherits `Gsx.Setup/common.props`: `Version=0.1.0`, `LangVersion=latest`, `AbpProjectType=module`). All projects are members of `Gsx.BambuLabPrinter.sln`.

## Layer & Project Inventory (11 `.csproj` files, all `net11.0`, `Nullable=enable`)

| Project (under `Gsx.Setup/`) | Key Dependencies | Purpose |
|---|---|---|
| `src/Gsx.Setup.Protocol` | **Zero NuGet deps** (pure BCL; excluded in `abp/Directory.Build.props`) | 4-byte BE length-prefixed JSON IPC framing, `SetupEndpointManifest`, schema/status/validation DTO models, `MaskConnectionStringSecrets` |
| `src/Gsx.Setup.Domain.Shared` | `Protocol`, ABP Domain.Shared/Validation | `SetupConsts`, `SetupExecutionChannel` (`WebWizard`, `LocalCli`), `SetupErrorCodes` (`Setup:010001`–`010008`), `SetupResource` (`zh-Hans` default, `en`/`zh-Hans`) |
| `src/Gsx.Setup.Domain` | `Domain.Shared`, ABP Domain/Security/DistributedLocking | `SetupOptions`, `SetupManager`, `ISetupStepContributor`, `SetupStepContributorConventionalRegistrar`, `JsonFileSetupStateStore`, `ISetupHostReloadCoordinator`, `ISetupRuntimeDiagnostics`, `ISetupDataDirectoryResolver` |
| `src/Gsx.Setup.Application.Contracts` | `Domain.Shared`, ABP App.Contracts/Auth | `ISetupWizardAppService` (5 WebWizard methods) & `[DisableAuditing]` DTOs |
| `src/Gsx.Setup.Application` | `Domain`, `Application.Contracts`, Mapperly `4.3.1` | `SetupWizardAppService` (`[AllowAnonymous]`, `[DisableAuditing]`, `[RemoteService(false)]`, `[UnitOfWork(IsDisabled = true)]`), 4 Mapperly mappers |
| `src/Gsx.Setup.Hosting` | `Domain`, `Microsoft.AspNetCore.App`, ABP AspNetCore/Autofac/Settings | `SetupHostRunner` (live reload loop + `--setup-headless` worker), `HostLifecycleReloadCoordinator`, `SetupHostInitializationHelper`, `SetupIpcServer` / `SetupIpcHostedService`, `SetupSafeSettingStoreDecorator`, `ConfigureWhenUninitialized<T>` |
| `src/Gsx.Setup.HttpApi` | `Application.Contracts`, ABP MVC | `SetupWizardController` (`api/setup/wizard/*`), HTTP status code mappings for `SetupErrorCodes` |
| `src/Gsx.Setup.Web` | `Application.Contracts`, `HttpApi`, ABP Theme.Shared | **`SetupEnforcementMiddleware`** (`app.UseSetupEnforcement()`), standalone `Layout = null` `/Setup` Razor Page + vanilla JS/CSS wizard |
| `cli/Gsx.Setup.Cli` | `Protocol` only (**zero NuGet deps**; excluded in `abp/Directory.Build.props`) | **`gsx-setup`** executable & dotnet global tool (`AssemblyName=gsx-setup`, `ToolCommandName=gsx-setup`); interactive TUI + scripted commands + IPC/offline headless client |
| `test/Gsx.Setup.Domain.Tests` | `Domain`, xUnit/Shouldly/ABP TestBase | 4 `[Fact]` domain tests (ordering, secret scrubbing, conditional visibility, web lockdown vs CLI, concurrency) |
| `test/Gsx.Setup.Application.Tests` | `Application`, `Domain.Tests` | 2 `[Fact]` AppService tests (DTO validation, first-run wizard flow, post-init redaction, lock) |

Read [protocol, hosting, middleware, and CLI reference](./references/protocol-hosting-cli.md) for IPC wire framing, security ACLs, `SetupHostRunner` lifecycle, middleware routing table, and every `gsx-setup` CLI command/flag/exit code.

## Exact Naming & Architectural Invariants

1. **Exact Class & Interface Names** (do not confuse with guessed names):
   - Options class is **`SetupOptions`** (not `GsxSetupOptions`).
   - Reload coordinator is **`ISetupHostReloadCoordinator`** / `HostLifecycleReloadCoordinator` (not `ISetupReloadCoordinator`).
   - `SetupEnforcementMiddleware` lives in **`Gsx.Setup.Web`** (not `Gsx.Setup.Hosting`).
   - There is **no** `ISetupConfigurationStore` abstraction: `SetupHostInitializationHelper.AddSetupJsonConfiguration` loads `App_Data/appsettings.setup.json`, and individual contributors write to it via `ISetupDataDirectoryResolver`.
2. **Zero External Dependencies on Protocol & CLI**:
   - `BambuLab.Net/abp/Directory.Build.props` deliberately excludes `Gsx.Setup.Protocol` and `Gsx.Setup.Cli` from `Microsoft.Bcl.Cryptography`. Keep both projects pure BCL so `gsx-setup` stays lightweight and self-contained.
3. **Lock-After-Complete Security Model**:
   - Once `setup-state.json` has `IsInitialized = true`, `SetupManager` throws `Setup:010001` (`AlreadyInitializedWebLocked`) for all `WebWizard` calls, `SetupEnforcementMiddleware` returns `403 Forbidden` on `/Setup*` and `/api/setup/wizard/*` (except redacted `GET /api/setup/wizard/status`), and `SetupWizardAppService.GetStatusAsync` strips `ConcurrencyStamp`, `IsDegradedSafeMode`, and `SafeModeReason`.
   - `LocalCli` (authenticated via local IPC token with OS ACL/`0600`) remains permitted for any step with `AllowCliReconfigure == true`.
4. **Secret Scrubbing & No DB UOW in Setup**:
   - `SetupManager.DescribeSanitizedAsync` forces `IsSecret = true` on `Password` fields and clears `CurrentValue`/`DefaultValue` to `null`.
   - `SetupWizardAppService` sets `[UnitOfWork(IsDisabled = true)]` and `[DisableAuditing]` because the database may not exist yet or may be in Safe Mode.
   - `SetupSafeSettingStoreDecorator` wraps `ISettingStore` in `SetupHostingModule.PostConfigureServices` so ABP middleware never crashes reading DB settings while uninitialized or in Safe Mode.
5. **Contributor Discovery, Overrides & Concurrency**:
   - `SetupStepContributorConventionalRegistrar` auto-registers every concrete `ISetupStepContributor` as Transient.
   - `SetupManager` deduplicates contributors by `StepId` (case-insensitive, **last-registration-wins**) and orders by `(Order, StepId)`.
   - All mutations acquire `IAbpDistributedLock` on `"Gsx.Setup:StateMutation"` and verify `ConcurrencyStamp` against `JsonFileSetupStateStore` (initial virtual stamp `"00000000000000000000000000000000"`).
6. **Value Backfilling Difference by Channel**:
   - On omitted non-secret fields, `LocalCli` backfills `CurrentValue ?? DefaultValue`, while `WebWizard` backfills only `DefaultValue`.

## Build & Test Commands

```bash
dotnet test BambuLab.Net/abp/modules/Gsx.Setup/test/Gsx.Setup.Domain.Tests/Gsx.Setup.Domain.Tests.csproj
dotnet test BambuLab.Net/abp/modules/Gsx.Setup/test/Gsx.Setup.Application.Tests/Gsx.Setup.Application.Tests.csproj

# Also run the printer setup bridge + middleware + CLI IPC end-to-end suite
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Setup/test/Gsx.BambuLabPrinter.Setup.Tests/Gsx.BambuLabPrinter.Setup.Tests.csproj
```

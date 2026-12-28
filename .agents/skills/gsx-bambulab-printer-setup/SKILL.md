---
name: gsx-bambulab-printer-setup
description: "Develop, modify, or test `Gsx.BambuLabPrinter.Setup` (`BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Setup/*`), the printer-platform setup bridge module implementing `DatabaseSetupStepContributor`, `AdminAccountSetupStepContributor`, `SqliteSetupDatabaseProvider` (WAL mode + UOW transaction disable), `PostgreSqlSetupDatabaseProvider` (model snapshot `_Abp_DatabaseProvider` verification), `SetupAwareIdentityDataSeeder`, and `BambuLabPrinterSetupOptions` (`MapMigrationsAssembly`). Use whenever changing database setup, SQLite locking/WAL behavior, PostgreSQL migration detection, initial admin creation/reset, Safe Mode database recovery, or `Gsx.BambuLabPrinter.Setup.Tests`."
metadata:
  short-description: Printer platform database & admin setup contributors
---

# `Gsx.BambuLabPrinter.Setup` Handover Guide

`Gsx.BambuLabPrinter.Setup` bridges the generic `Gsx.Setup` framework to the BambuLab.Net platform (`Web.Unified` / `UnifiedDbContext`), implementing database provider switching (**SQLite** & **PostgreSQL** built-in, plus reflection-detected **SQL Server** & **MySQL**), schema migration, initial/recovery admin account provisioning, and safe admin seeding.

> Pair with `gsx-setup` for the underlying setup engine/IPC/CLI and `gsx-bambulab-printer-hosts` for `UnifiedDbContext` & EF Core migration commands.

Module root: `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Setup/` (inherits `Gsx.Setup/common.props`, `net11.0`, `Nullable=enable`, ABP `11.0.1`). Both projects are in `Gsx.BambuLabPrinter.sln`.

## Project Inventory & Module Configuration

| Project | Path | Dependencies | Notes |
|---|---|---|---|
| `Gsx.BambuLabPrinter.Setup` | `src/Gsx.BambuLabPrinter.Setup/Gsx.BambuLabPrinter.Setup.csproj` | `Gsx.Setup.Domain`, `Volo.Abp.Identity.Domain`, `Volo.Abp.PermissionManagement.Domain.Identity`, `Volo.Abp.EntityFrameworkCore.{Sqlite,PostgreSql}`, `Microsoft.Extensions.Identity.{Core,Stores}` | Embeds `Localization/BambuLabPrinterSetup/{en,zh-Hans}.json` (`BambuLabPrinterSetupResource`, default `"zh-Hans"`) |
| `Gsx.BambuLabPrinter.Setup.Tests` | `test/Gsx.BambuLabPrinter.Setup.Tests/Gsx.BambuLabPrinter.Setup.Tests.csproj` | `Gsx.BambuLabPrinter.Setup`, `Gsx.Setup.{Application,Web,Hosting,Cli}`, `Unified.EntityFrameworkCore`, `Unified.Migrations.{Sqlite,PostgreSql}` | 5 comprehensive `[Fact]` integration tests (DB setup, dual migrations, full Web+IPC+TUI lifecycle, middleware, SQLite nested-UOW login lock) |

### `BambuLabPrinterSetupModule` & `BambuLabPrinterSetupOptions`
- `[DependsOn(typeof(SetupDomainModule), typeof(AbpIdentityDomainModule), typeof(AbpPermissionManagementDomainIdentityModule), typeof(AbpEntityFrameworkCoreSqliteModule), typeof(AbpEntityFrameworkCorePostgreSqlModule))]`
- **Replaces `IIdentityDataSeeder`** with transient **`SetupAwareIdentityDataSeeder`**: checks if the `"admin"` role exists and already has `>= 1` member; if so, returns an empty `IdentityDataSeedResult()` instead of delegating to ABP's default `IdentityDataSeeder`. This guarantees subsequent restarts never recreate a weak default `'admin'` backdoor user after the operator configured a custom admin username.
- **`BambuLabPrinterSetupOptions`**:
  - `ConnectionStringName` (default `"Default"`), `DbContextOptionsBuilderFactory`, `DbContextFactory`, `EnableHotReloadOnDatabaseChange` (`true`), `MigrationsAssemblies` (case-insensitive dictionary).
  - Helpers: `UseDbContext<TDbContext>(factory)`, `MapMigrationsAssembly(providerName, assemblyName)`, `GetMigrationsAssemblyOrNull(providerName)`.

## Setup Step Contributors (Exactly 2 — No Email/SMTP Step Exists)

1. **`DatabaseSetupStepContributor`** (`StepId = "database"`, `Order = 100`, `IsRequired = true`, `AllowWebSetup = true`, `AllowCliReconfigure = true`):
   - Fields:
     - `Provider` (`Select`, required, default `"Sqlite"`, populated from available `ISetupDatabaseProvider`s sorted by `Order`, `Name`).
     - `ConnectionString` (`Text`, required, `MaxLength = 2048`, default `"Data Source=App_Data/BambuLabPrinter_Unified.db"`, masked in descriptions via `SetupIpcFraming.MaskConnectionStringSecrets`).
   - Reads effective values from `<DataDir>/appsettings.setup.json` (`Database:Provider`, `ConnectionStrings:<ConnectionStringName>`) first, falling back to `IConfiguration`.
   - `UnmaskIfUnchangedAsync`: restores the existing raw connection string automatically when the submitted string matches its masked representation.
   - `ApplyAsync`: normalizes relative SQLite `DataSource` paths against `ContentRootPath` (creating parent directories), runs `TestConnectionAsync`, runs `provider.InitializeSchemaAsync(dbContext)` using `GetMigrationsAssemblyOrNull(provider.Name)`, atomically merges `Database.Provider` + `ConnectionStrings.<ConnectionStringName>` into `<DataDir>/appsettings.setup.json` (temp file + Unix `0600` + `File.Move`), and sets `RequiresHostReload = EnableHotReloadOnDatabaseChange && (configChanged || _diagnostics.IsDegradedSafeMode)` (comparing against raw runtime `IConfiguration` so even relative-to-absolute SQLite normalization unifies connection pools).
2. **`AdminAccountSetupStepContributor`** (`StepId = "admin-account"`, `Order = 200`, `IsRequired = true`, `AllowWebSetup = true`, `AllowCliReconfigure = true`):
   - Fields: `UserName` (`MinLength=2`, default `"admin"`), `Email` (default `"admin@abp.io"`), `Password` (`Password`, `IsSecret=true`, `MinLength=6`, `MaxLength=128`, optional when `HasExistingValue`), plus `ConfirmPassword` (shown on **`WebWizard` only**).
   - `DescribeAsync` safely skips DB inspection in Safe Mode and tolerates unmigrated DBs.
   - `ValidateAndTestAsync` checks email format, password confirmation, and all `_userManager.PasswordValidators`.
   - `ApplyAsync` (under host tenant `_currentTenant.Change(null)`): seeds roles/permissions via `_dataSeeder.SeedAsync(...)` if no primary admin exists yet, then opens a fresh UOW (`requiresNew: true`), ensures static public `"admin"` role exists, creates or updates the primary admin (locating by `UserName` -> `"admin"` role members preferring `"admin"` else earliest `CreationTime` -> `Email` -> `"admin"`), resets password (`RemovePasswordAsync` + `AddPasswordAsync`), clears lockout & failed count, rotates security stamp, and ensures `"admin"` role membership. Returns `RequiresHostReload = false`.

## Database Providers & Critical Runtime Invariants

`SetupDatabaseProviderHelper.ConfigureHostDatabase(context, configuration)` reads `Database:Provider` (default `"Sqlite"`), selects the matching available provider from `[Sqlite, PostgreSql, SqlServer, MySql]`, and calls `ConfigureHostServices(context)` + `ConfigureAbpDbContext(abpDbContextOptions)`.

1. **`SqliteSetupDatabaseProvider`** (`Name = "Sqlite"`, `Order = 10`, always available):
   - **Critical UOW Write-Lock Protection**: `ConfigureHostServices` calls `context.Services.AddAlwaysDisableUnitOfWorkTransaction()`. Even in WAL mode, SQLite permits only one active write transaction across connections; disabling outer UOW transactions prevents nested `requiresNew` UOWs (e.g., `IdentitySecurityLogManager.SaveAsync` during Login while an outer POST UOW holds a write lock on `IdentityUser`) from self-deadlocking with SQLite Error 5. **Never remove this call.**
   - **WAL Interceptor (`SqliteSetupWalInterceptor`)**: Attached on both `ConfigureAbpDbContext` and `ConfigureDbContextBuilder`. For file-backed writable SQLite connections (skips `:memory:`, `ReadOnly`, `Memory`), executes `PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=15000;` on connection open.
   - **Schema Init**: Calls `MigrateAsync()` when `GetMigrations()` is non-empty, else falls back to `IRelationalDatabaseCreator`, then clears the connection pool (`SqliteConnection.ClearPool`).
2. **`PostgreSqlSetupDatabaseProvider`** (`Name = "PostgreSql"`, `Order = 20`, always available):
   - Enables `AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true)` and leaves normal UOW transactions enabled.
   - **Snapshot Provider Verification (`HasPostgreSqlMigrations`)**: Checks `dbContext.GetService<IMigrationsAssembly>().ModelSnapshot?.Model.FindAnnotation("_Abp_DatabaseProvider")?.Value` for `EfCoreDatabaseProvider.PostgreSql` (falling back to migration name check only if annotation is absent). Runs `MigrateAsync()` only when `true`; otherwise falls back to `IRelationalDatabaseCreator`.
3. **Dynamic Optional Providers**: `SqlServerDynamicSetupDatabaseProvider` (`Order = 30`) and `MySqlDynamicSetupDatabaseProvider` (`Order = 40`) probe via reflection for EF/ABP driver assemblies (`IsDriverAvailable`) and initialize via `IRelationalDatabaseCreator`.

## `Web.Unified` Integration Checklist

In `BambuLabPrinterWebUnifiedModule`:
1. Configure `SetupOptions.ApplicationName = "BambuLab.Net"`.
2. Configure `BambuLabPrinterSetupOptions` with `UseDbContext<UnifiedDbContext>(...)`, `MapMigrationsAssembly("Sqlite", BambuLabPrinterSqliteMigrationsConsts.AssemblyName)`, and `MapMigrationsAssembly("PostgreSql", BambuLabPrinterPostgreSqlMigrationsConsts.AssemblyName)`.
3. Call `SetupDatabaseProviderHelper.ConfigureHostDatabase(context, configuration)` and `ConfigurePreSetupDatabaseBypass(context.Services)` (using `ConfigureWhenUninitialized<T>`).
4. Place `app.UseSetupEnforcement()` right after `UseRouting()` and before `UseAuthentication()`.
5. Call `SetupHostInitializationHelper.SeedWhenInitializedOrEnterSafeModeAsync(...)` passing the `UnifiedDbContext` + `ISetupDatabaseProvider.InitializeSchemaAsync` callback (transitions to Safe Mode on DB/migration failure after initialization).

## Test Coverage & Verification Command

```bash
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Setup/test/Gsx.BambuLabPrinter.Setup.Tests/Gsx.BambuLabPrinter.Setup.Tests.csproj
```

`BambuLabPrinterSetupBridgeAndCliTests` (5 `[Fact]` tests) verifies:
1. Database step validation, secret masking, SQLite table creation, atomic `appsettings.setup.json` write, and reload signaling.
2. Independent coexistence and migration of `Unified.Migrations.Sqlite` and `Unified.Migrations.PostgreSql` against `UnifiedDbContext` (including `IMigrator.GenerateScript()` and `_Abp_DatabaseProvider` verification).
3. Full lifecycle: Web Wizard init -> permanent `Setup:010001` Web lockdown -> Local IPC auth rejection on forged token -> `gsx-setup` CLI & interactive TUI recovery of a forgotten admin username/password -> `SetupAwareIdentityDataSeeder` never recreating `'admin'`.
4. `SetupEnforcementMiddleware` pre-init (`302 /Setup`, `503 /api/*`) and post-init (`403 /Setup`, `403 /api/setup/wizard/*`) gating.
5. File-backed SQLite setup + Login simulation with nested `requiresNew` `IdentitySecurityLogManager.SaveAsync` verifying zero SQLite Error 5 locks.

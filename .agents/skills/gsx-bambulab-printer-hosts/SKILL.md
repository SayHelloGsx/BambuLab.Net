---
name: gsx-bambulab-printer-hosts
description: "Configure, build, migrate, deploy, or debug the host applications, multi-provider EF Core migrations, Docker image, and CI/CD release pipeline for BambuLab.Net (`BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/*`, `Dockerfile`, `.github/workflows/release.yml`, `NuGet.Config`, `common.props`, `BambuLab.Net/abp/Directory.Build.props`). Use whenever modifying `Web.Unified`, `HttpApi.Host`, `Host.Shared` (`MultiTenancyConsts`), `UnifiedDbContext`, `Unified.Migrations.Sqlite`, `Unified.Migrations.PostgreSql`, `dotnet ef migrations`, LeptonXLite 6.0 styling/assets (`abp install-libs`, `yarn.lock`, `wwwroot/global-styles.css`), Docker volume/persistence rules, or GitHub Actions release builds."
metadata:
  short-description: Host apps, EF Core multi-provider migrations, Docker & CI
---

# `Gsx.BambuLabPrinter` Hosts, Migrations & Deployment Handover Guide

This skill covers the 6 host/migration `.csproj` projects under `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/` plus the repository-level build props, package feeds, Docker image, and GitHub release workflow.

## Host & Migration Project Inventory (All `net11.0`, `Nullable=enable`, ABP `11.0.1`)

| Project | Path (under `Gsx.BambuLabPrinter/host/`) | Role | Key Dependencies |
|---|---|---|---|
| `Gsx.BambuLabPrinter.Host.Shared` | `Gsx.BambuLabPrinter.Host.Shared` | Shared host toggle: `MultiTenancyConsts.IsEnabled = false` | None |
| `Gsx.BambuLabPrinter.Unified.EntityFrameworkCore` | `Gsx.BambuLabPrinter.Unified.EntityFrameworkCore` | Provider-agnostic `UnifiedDbContext` composing 8 modules (39 tables; **no OpenIddict**) | ABP EF Core modules + `BambuLabPrinter.EF` + `MiHome.EF` |
| `Gsx.BambuLabPrinter.Unified.Migrations.Sqlite` | `Gsx.BambuLabPrinter.Unified.Migrations.Sqlite` | Isolated SQLite migrations assembly (`BambuLabPrinterSqliteMigrationsConsts.AssemblyName`) + `SqliteUnifiedDbContextFactory` | `Volo.Abp.EntityFrameworkCore.Sqlite`, `EF.Design` `11.0.0` |
| `Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql` | `Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql` | Isolated PostgreSQL migrations assembly (`BambuLabPrinterPostgreSqlMigrationsConsts.AssemblyName`) + `PostgreSqlUnifiedDbContextFactory` | `Volo.Abp.EntityFrameworkCore.PostgreSql`, `EF.Design` `11.0.0` |
| `Gsx.BambuLabPrinter.Web.Unified` | `Gsx.BambuLabPrinter.Web.Unified` | **Primary production host**: LeptonXLite `6.0.0` MVC UI + HTTP API + embedded Identity/Account + MiHome + Email (`Volo.Abp.MailKit`) + `Gsx.Setup` hot-reload/IPC/Safe Mode + SQLite/PostgreSQL runtime switching | 47 `[DependsOn]` modules, 19 project refs |
| `Gsx.BambuLabPrinter.HttpApi.Host` | `Gsx.BambuLabPrinter.HttpApi.Host` | Standalone headless REST API host (SQLite-only, JWT Bearer + Swagger OAuth, Redis cache/DataProtection, CORS, no UI, no `Gsx.Setup`, no `AbpMailKitModule`) | 18 `[DependsOn]` modules, 9 project refs |

Read [hosts, migrations, and build details](./references/hosts-and-migrations.md) for the full `Web.Unified` middleware/bootstrap loop, `UnifiedDbContext` table list, `HttpApi.Host` vs `Web.Unified` comparison, LeptonXLite mobile CSS rules, and Docker/CI internals.

## Mandatory Multi-Provider EF Core Migration Workflow

Whenever **any** entity or EF Core configuration changes in `Gsx.BambuLabPrinter` or `Gsx.MiHome`:
1. Keep module `Configure*()` methods strictly provider-agnostic (no SQLite/PostgreSQL-specific column types or raw DDL).
2. Generate incremental migrations for **both** `Unified` migration assemblies (plus `HttpApi.Host` if keeping the standalone SQLite API host in sync). Each migrations project has its own `IDesignTimeDbContextFactory`, so pass it as both `--project` and `--startup-project`:

```bash
# 1. Unified Host — SQLite (append Sqlite suffix)
dotnet ef migrations add <MigrationName>Sqlite \
  --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.Sqlite \
  --startup-project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.Sqlite \
  --output-dir Migrations

# 2. Unified Host — PostgreSQL
dotnet ef migrations add <MigrationName> \
  --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql \
  --startup-project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql \
  --output-dir Migrations

# 3. Standalone HttpApi.Host — SQLite
dotnet ef migrations add <MigrationName>Sqlite \
  --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.HttpApi.Host \
  --startup-project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.HttpApi.Host \
  --output-dir Migrations
```

3. Verify the updated `UnifiedDbContextModelSnapshot` preserves `.HasAnnotation("_Abp_DatabaseProvider", EfCoreDatabaseProvider.Sqlite)` vs `EfCoreDatabaseProvider.PostgreSql` — `PostgreSqlSetupDatabaseProvider.HasPostgreSqlMigrations(...)` relies on this annotation rather than brittle name checks.

## Critical Host, Build & Deployment Gotchas

1. **Internal NuGet & Yarn Feeds**:
   - `Web.Unified/yarn.lock` points to an internal Azure Artifacts npm feed, and local workspaces may have an internal proxy in root `NuGet.Config` or `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/NuGet.Config`.
   - **Docker build trap**: `Dockerfile` rewrites `/src/NuGet.Config` to `nuget.org`, but if `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/NuGet.Config` has a local `<clear />` edit, NuGet's nearest-file precedence overrides `/src/NuGet.Config` inside the container. Keep the inner `NuGet.Config` clean (empty `<packageSources />`) when building Docker or committing!
   - On external machines, rewrite `yarn.lock` tarball URLs to `https://registry.npmjs.org/` before running `abp install-libs`.
2. **`.gitignore` & `.dockerignore` SQLite Folder Protection**:
   - Both ignore `*.sqlite` / `*.db` runtime files, so they MUST retain explicit negation rules (`!*.[Ss]qlite/` in `.gitignore`, `!**/Gsx.BambuLabPrinter.Unified.Migrations.Sqlite/**` in `.dockerignore`) or the SQLite migrations assembly disappears from Git/Docker builds.
3. **`BambuLab.Net/abp/Directory.Build.props`**:
   - Injects `Microsoft.Bcl.Cryptography` `11.0.1` (resolving `GHSA-jhxf-6qff-p2jg`) into every ABP project **except** `Gsx.Setup.Protocol` and `Gsx.Setup.Cli` (which must remain zero-dependency pure BCL).
4. **Frontend Static Libraries (`wwwroot/libs`)**:
   - Git-ignored; always restore via:
     `abp install-libs -wd BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified`
5. **Docker Persistence Rules**:
   - Always mount `/app/App_Data` (contains `setup-state.json`, `appsettings.setup.json`, `setup-endpoint.json`, `setup.ipc.token`, `setup.sock`).
   - For SQLite in Docker, store the DB inside a mounted directory (recommended: `Data Source=App_Data/BambuLabPrinter_Unified.db`). **Never** bind-mount a single `.db` file (breaks WAL `-wal`/`-shm` sidecars and creates a directory if absent) and avoid SMB/NFS shares (breaks Unix socket + SQLite WAL POSIX locking).
6. **Legacy `HttpApi.Host/Dockerfile`**:
   - `host/Gsx.BambuLabPrinter.HttpApi.Host/Dockerfile` is an unmaintained ABP 8.0 template file referencing a non-existent `/src/templates/...` path — the real production Dockerfile is at repo root (`Dockerfile`).
7. **HttpApi.Host Connection String Quirk**:
   - `HttpApi.Host/appsettings.json` defines `Default` (`BambuLabPrinter_Main.db`) and `BambuLabPrinter` (`BambuLabPrinter_Module.db`), but omits `MiHome`, so `MiHomeDbContext` resolves to `Default` at runtime even though `BambuLabPrinterHttpApiHostMigrationsDbContextFactory` migrates `MiHome*` tables into `BambuLabPrinter`.

## Build, Run & Release Commands

```bash
# Restore Web.Unified frontend libs
abp install-libs -wd BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified

# Build full ABP solution
dotnet build BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/Gsx.BambuLabPrinter.sln

# Run Web.Unified locally (https://localhost:44398 in Development)
dotnet run --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified/Gsx.BambuLabPrinter.Web.Unified.csproj

# Verify unified SQLite + PostgreSQL migrations & setup bridge
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Setup/test/Gsx.BambuLabPrinter.Setup.Tests/Gsx.BambuLabPrinter.Setup.Tests.csproj
```

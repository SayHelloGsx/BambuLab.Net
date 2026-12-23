# BambuLab.Net

**BambuLab.Net** is a `.NET` ecosystem for **Bambu Lab 3D printers**, combining lightweight multi-target communication SDKs (`BambuLab.Sdk` and `MiHome.Sdk`) with a full-featured, modular **`.NET 11` + `ABP Framework 11.0.1`** web management platform (`Gsx.BambuLabPrinter`). Selected printer protocol behaviors and telemetry state models are aligned with [greghesp/ha-bambulab](https://github.com/greghesp/ha-bambulab) (`pybambu`).

---

## Repository Structure & Core Capabilities

```text
BambuLab.Net/
├── BambuLab.Sdk/                         # Standalone Bambu Lab printer SDK (net8.0;net10.0;net11.0)
├── MiHome.Sdk/                           # Standalone Xiaomi MiHome / MIoT Cloud SDK (net8.0;net10.0;net11.0)
├── BambuLab.Net/abp/modules/
│   ├── Gsx.BambuLabPrinter/              # Core ABP printer fleet module + Web.Unified & HttpApi.Host
│   ├── Gsx.MiHome/                       # ABP Xiaomi MiHome account & smart speaker module
│   ├── Gsx.BambuLabPrinter.Notifications.Email/   # SMTP / MailKit print & fault notifications
│   ├── Gsx.BambuLabPrinter.Notifications.MiHome/  # Xiaomi XiaoAi speaker TTS voice notifications
│   ├── Gsx.Setup/                        # Reusable ABP first-run setup framework + gsx-setup CLI
│   └── Gsx.BambuLabPrinter.Setup/        # Printer platform setup contributors (SQLite / PostgreSQL / Admin)
├── Dockerfile                            # Multi-arch (linux/amd64, linux/arm64) image with Web.Unified + gsx-setup
└── .github/workflows/release.yml         # Tag-driven multi-OS & GHCR Docker release pipeline
```

### 1. `BambuLab.Sdk` (`BambuLab.Sdk/BambuLab.Sdk.sln`)
Minimal-dependency pure `.NET` printer communication SDK targeting `net8.0;net10.0;net11.0` (depends only on `MQTTnet` 5.x and `FluentFTP`), ready to embed in console, desktop, mobile, or server applications:
- **Cloud Authentication & Queries (`BambuLab.Sdk.Http`)**: Supports both China Mainland and Global regions, email/password login (automatically handling email verification code and TOTP 2FA challenges), passwordless email-code login, direct `AccessToken` import (compatible with WeChat/Google/Apple OAuth accounts), `u_{uid}` resolution, bound device discovery, and print task queries.
- **Three Connection Modes (`BambuPrinterClient`)**:
  - `Lan`: Pure local-network mode using Printer IP + Access Code + Serial Number (LAN Only / Developer Mode).
  - `Cloud`: Pure Bambu Cloud MQTT broker connection.
  - `Hybrid`: Cloud MQTT telemetry/control paired with direct LAN FTPS and LAN chamber camera streaming.
- **Incremental MQTT State Engine (`BambuLab.Sdk.Mqtt`)**: TLS `8883` transport with exponential-backoff auto-reconnect, `pushall` storm throttling, and incremental `JsonElement` merging into immutable `PrinterStateSnapshot` instances (temperatures, 4 cooling fans, 70+ print stages, AMS units & external spool trays, HMS health fault codes, and firmware control authorization state).
- **Async Implicit FTPS & `.3mf` Packaging (`BambuLab.Sdk.Ftp` / `Packaging`)**: Port `990` implicit FTPS directory browsing, upload, download, and deletion, plus zero-dependency `.3mf` plate thumbnail and slice metadata extraction.
- **Dual-Mode Chamber Camera (`BambuLab.Sdk.Camera`)**: Built-in Port `6000` TLS binary authentication and live JPEG frame streaming (`CaptureSnapshotAsync` / `ReadFramesAsync`) for P1/A1 series printers, plus Port `322` RTSPS stream descriptors for X1/H2D series printers.

### 2. `MiHome.Sdk` (`MiHome.Sdk/src/MiHome.Sdk`)
Zero-external-dependency, stateless `.NET` SDK (`net8.0;net10.0;net11.0`) for Xiaomi MiHome / MIoT Cloud:
- Xiaomi Passport QR-code login ticket generation and status polling (`MiHomePassportClient`).
- RC4-encrypted MIoT Cloud RPC requests (`MiHomeCloudClient`) with built-in sensitive token masking.
- Automatic `MIoT-Spec` resolution for XiaoAi smart speaker Text-to-Speech (`MiotSpecTtsAction`) execution.

### 3. `Gsx.BambuLabPrinter` & Companion ABP Modules (`.NET 11` + `ABP 11.0.1`)
Layered DDD modules built with **ABP Framework 11.0.1**, **Volo.Abp.Mapperly**, and **Entity Framework Core**:
- **Domain & Persistence (`Domain.Shared` / `Domain` / `EntityFrameworkCore`)**: Multi-tenancy (`IMultiTenant`), optimistic concurrency (`ConcurrencyStamp`), end-to-end credential encryption at rest (`IStringEncryptionService`), per-user resource isolation, and `ManageAll` administrative permission elevation.
- **Session Pool & Distributed Events (`Application`)**: `PrinterSessionManager` manages per-printer `AutoConnect` background daemons alongside on-demand sessions with idle timeout eviction, updating distributed telemetry caches and publishing `PrinterStatusChangedEto`, `PrintJobFinishedEto`, and `PrinterHmsFaultEto`.
- **Unified Web Console & REST API (`HttpApi` / `Web` / `Gsx.BambuLabPrinter.Web.Unified`)**: LeptonXLite MVC UI + Swagger OpenAPI endpoints providing 3-in-1 Bambu Cloud account binding, printer fleet management, and a real-time printer workbench (nozzle/bed temperature, fan speeds, 4-tier print speed, object skipping, AMS filament visualization, live chamber camera snapshots, and direct SD card FTPS `.3mf` file management). Localized in Simplified Chinese (`zh-Hans`) and English (`en`).
- **Event-Driven Notifications (`Notifications.Email` & `Notifications.MiHome`)**: Delivers print state, online/offline, and HMS fault alerts via Console, SMTP (`Volo.Abp.MailKit`), and voice TTS broadcasts on Xiaomi XiaoAi smart speakers (`Gsx.MiHome`). Persists each user's UI language (`CultureName`) per notification rule (preserving owner language during `ManageAll` admin edits) so background MQTT event handlers render templates, state placeholders (`{PreviousState}` / `{CurrentState}`), and provider messages in the user's language.
- **First-Run Setup & Maintenance System (`Gsx.Setup` / `Gsx.BambuLabPrinter.Setup` / `gsx-setup`)**:
  - Enforces safe first-run initialization (`SetupEnforcementMiddleware`) before locking the public setup wizard once completed.
  - Supports **SQLite** (with automatic WAL mode and UOW write-lock protection) and **PostgreSQL** out of the box via isolated EF Core migration assemblies (`Gsx.BambuLabPrinter.Unified.Migrations.Sqlite` and `Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql` over shared `Gsx.BambuLabPrinter.Unified.EntityFrameworkCore`), automatically applying incremental `MigrateAsync()` updates both during setup and on subsequent host startups.
  - Includes **Safe Mode** fallback if the configured database becomes unreachable at startup, plus live host container reload (`HostLifecycleReloadCoordinator`).
  - Ships with **`gsx-setup`**, a companion CLI that connects to a running host over local authenticated IPC (Named Pipes on Windows, Unix Domain Sockets on Linux/macOS) or falls back to an offline headless worker when the web host is stopped.

---

## Deployment Guide

### Option 1: Prebuilt Self-Contained Binaries (Windows / Linux / macOS)

Each GitHub Release provides **self-contained** archives for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, and `osx-arm64` (no `.NET 11` runtime installation required). Every archive bundles both executables in the **same directory**:
- `Gsx.BambuLabPrinter.Web.Unified` (`.exe` on Windows) — Unified Web UI + HTTP API host.
- `gsx-setup` (`.exe` on Windows) — Interactive setup wizard and maintenance CLI.

```bash
# Linux / macOS example
mkdir -p bambulab-printer
tar -xzf bambulab-printer-v0.2.0-linux-x64.tar.gz -C bambulab-printer
cd bambulab-printer

# Start the web host (defaults to http://localhost:5000 or ASPNETCORE_URLS)
ASPNETCORE_URLS="http://0.0.0.0:8080" ./Gsx.BambuLabPrinter.Web.Unified
```

Open `http://localhost:8080` to complete the Web Setup Wizard, or run `./gsx-setup` from the **same directory** to initialize/inspect the host via CLI.

---

### Option 2: Docker Deployment (`linux/amd64` & `linux/arm64`)

Multi-architecture images are published to GitHub Container Registry (`ghcr.io/sayhellogsx/bambulab.net`) and include both `Gsx.BambuLabPrinter.Web.Unified` (listening on port `8080`) and `/usr/local/bin/gsx-setup`.

#### Critical Docker Persistence & Volume Mounting Details

> **Read carefully before deploying in Docker** — improper volume mounts will cause setup resets or SQLite database loss across container restarts/upgrades.

1. **`/app/App_Data` MUST be mounted to a persistent host directory (or Docker named volume)**
   The host stores all runtime setup state and local IPC credentials inside `/app/App_Data`:
   - `setup-state.json`: Records whether the system is initialized (`IsInitialized`) and tracks completed setup steps. **If `/app/App_Data` is not persisted, recreating the container resets the app back into First-Run Setup Wizard mode.**
   - `appsettings.setup.json`: Stores the active `Database:Provider` (`Sqlite` or `PostgreSql`) and `ConnectionStrings:Default` written by the Setup Wizard or `gsx-setup`.
   - `setup-endpoint.json`, `setup.ipc.token`, and `setup.sock`: Local authenticated Unix Domain Socket endpoint used by `docker exec -it <container> gsx-setup`.

2. **SQLite database files (`*.db`, `*.db-wal`, `*.db-shm`) MUST reside inside a mounted directory**
   - **Default path caveat**: The default SQLite connection string (`Data Source=BambuLabPrinter_Unified.db`) resolves relative to `/app` (`/app/BambuLabPrinter_Unified.db`), which is **outside** `/app/App_Data` and will be lost when the container is removed unless redirected or mounted.
   - **NEVER bind-mount a single `.db` file** (e.g., `-v ./BambuLabPrinter_Unified.db:/app/BambuLabPrinter_Unified.db`):
     1. If the file does not already exist on the host, Docker creates an **empty directory** at that path, causing SQLite to fail on open.
     2. `SqliteSetupDatabaseProvider` enables **SQLite WAL mode** (`PRAGMA journal_mode=WAL`), which dynamically creates and removes sibling `BambuLabPrinter_Unified.db-wal` and `BambuLabPrinter_Unified.db-shm` files in the **same directory**. File-mounting only the `.db` file leaves `-wal` and `-shm` inside the ephemeral container layer, risking data loss or database corruption on restart.
   - **Recommended SQLite setup in Docker**: Mount `/app/App_Data` to a host directory, and during the Setup Wizard (or via `gsx-setup`) set the SQLite connection string to:
     ```text
     Data Source=App_Data/BambuLabPrinter_Unified.db
     ```
     This keeps `setup-state.json`, `appsettings.setup.json`, and `BambuLabPrinter_Unified.db` (`+ -wal / -shm`) together inside one persisted directory. Alternatively, mount a dedicated directory (e.g., `-v ./db:/app/db`) and use `Data Source=db/BambuLabPrinter_Unified.db`.
   - **NEVER mount `/app` itself** to an empty host directory — `/app` contains the compiled application binaries.

3. **Filesystem & LAN networking notes**
   - **Use a native local filesystem or Docker named volume** for `/app/App_Data` and SQLite data. Avoid SMB/CIFS/NFS network shares (and on Windows Docker Desktop, prefer WSL2 native paths or named volumes over `/mnt/c` bind mounts), because `/app/App_Data/setup.sock` binds a Unix Domain Socket and SQLite WAL mode requires POSIX file locking / shared-memory semantics.
   - **`/app/Logs` (optional)**: Mount `/app/Logs` to persist rolling Serilog files (`Logs/logs.txt`).
   - **LAN / Hybrid printer access**: Ensure the container host can route outbound TCP to your printers on the LAN (`8883` for LAN MQTT, `990` + passive ports for Implicit FTPS, `6000` for P1/A1 camera, or `322` for X1/H2D RTSPS). On Linux hosts requiring direct L2 subnet access, `--network host` can also be used.

#### Quick Start with Docker + SQLite

```bash
mkdir -p ./bambulab-data/app_data ./bambulab-data/logs

docker run -d \
  --name bambulab-printer \
  --restart unless-stopped \
  -p 8080:8080 \
  -v "$(pwd)/bambulab-data/app_data:/app/App_Data" \
  -v "$(pwd)/bambulab-data/logs:/app/Logs" \
  ghcr.io/sayhellogsx/bambulab.net:latest
```

Then either:
- **Via Browser**: Open `http://localhost:8080`, select **SQLite**, set **Connection String** to `Data Source=App_Data/BambuLabPrinter_Unified.db`, create the initial admin user, and finish setup; **or**
- **Via CLI (`gsx-setup`) inside the container**:
  ```bash
  # Interactive TUI setup wizard
  docker exec -it bambulab-printer gsx-setup

  # Or non-interactive CLI provisioning
  docker exec -it bambulab-printer gsx-setup status
  docker exec -it bambulab-printer gsx-setup steps
  ```

#### Docker Compose Example (with PostgreSQL)

```yaml
services:
  postgres:
    image: postgres:16-alpine
    container_name: bambulab-postgres
    restart: unless-stopped
    environment:
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: change_me_strong_password
      POSTGRES_DB: BambuLabPrinter_Unified
    volumes:
      - pgdata:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U postgres -d BambuLabPrinter_Unified"]
      interval: 5s
      timeout: 5s
      retries: 5

  web:
    image: ghcr.io/sayhellogsx/bambulab.net:latest
    container_name: bambulab-printer
    restart: unless-stopped
    depends_on:
      postgres:
        condition: service_healthy
    ports:
      - "8080:8080"
    volumes:
      - ./app_data:/app/App_Data
      - ./logs:/app/Logs

volumes:
  pgdata:
```

When completing setup against the Compose PostgreSQL service above, select **PostgreSQL** and use:
```text
Host=postgres;Port=5432;Database=BambuLabPrinter_Unified;Username=postgres;Password=change_me_strong_password
```

---

## `gsx-setup` CLI Reference

`gsx-setup` is bundled alongside `Gsx.BambuLabPrinter.Web.Unified` in all release archives and at `/usr/local/bin/gsx-setup` in the Docker image:

```text
gsx-setup [wizard] [options]                                   # Launch interactive setup wizard
gsx-setup status [--json]                                      # Show initialization & Safe Mode status
gsx-setup steps [--json]                                       # List setup steps and field schemas
gsx-setup get --step <stepId> [--field <key>]                  # Read current (masked) step configuration
gsx-setup test --step <stepId> --set <Key=Value> [...]         # Validate & test step settings (e.g. DB ping)
gsx-setup set --step <stepId> --set <Key=Value> [--complete]   # Persist step values (and optionally lock setup)
gsx-setup apply --file <config.json> [--complete]              # Batch-apply steps from a JSON file
gsx-setup complete                                             # Finalize setup & lock public Web Setup Wizard
gsx-setup reload                                               # Trigger live host container reload
```

---

## Local Development, Build & Testing

### Prerequisites
- **.NET 11 SDK** (`11.0.100` or later; `.NET 8` / `.NET 10` optional if multi-targeting SDK tests)
- **Node.js 22+** & **Yarn**
- **ABP CLI** (`dotnet tool install -g Volo.Abp.Cli`) to populate `wwwroot/libs` (ignored by git)

> **Note on Package Feeds**: The repository's root `NuGet.Config` and `Web.Unified/yarn.lock` reference internal proxy feeds used in the primary development environment. When building on an external machine, point `NuGet.Config` to `https://api.nuget.org/v3/index.json` and rewrite `yarn.lock` tarball URLs to `https://registry.npmjs.org/` (see `Dockerfile` for the exact one-line commands).

### Restore Frontend Assets & Build

```bash
# 1. Restore static frontend libraries into Web.Unified/wwwroot/libs
abp install-libs -wd BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified

# 2. Build and run BambuLab.Sdk & MiHome.Sdk unit tests
dotnet test BambuLab.Sdk/BambuLab.Sdk.sln
dotnet test MiHome.Sdk/tests/MiHome.Sdk.Tests/MiHome.Sdk.Tests.csproj

# 3. Build the ABP solution and run module tests
dotnet build BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/Gsx.BambuLabPrinter.sln
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/test/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests.csproj
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Setup/test/Gsx.BambuLabPrinter.Setup.Tests/Gsx.BambuLabPrinter.Setup.Tests.csproj

# 4. Run the Unified Web Host locally
dotnet run --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified/Gsx.BambuLabPrinter.Web.Unified.csproj
```

### Engineering Conventions (EF Core Multi-Provider Migrations & Background Localization)

When modifying persisted entities or background notification workflows in `Gsx.BambuLabPrinter` / `Gsx.MiHome`, follow these repository conventions:

1. **Multi-Provider EF Core Migrations (`SQLite` + `PostgreSQL` Coexistence)**
   - Keep module EF Core mappings in `*.EntityFrameworkCore` provider-agnostic (no SQLite/PostgreSQL-only column types or raw DDL; always bind string lengths to `Domain.Shared` `*Consts`).
   - `Web.Unified` shares `UnifiedDbContext` in `host/Gsx.BambuLabPrinter.Unified.EntityFrameworkCore` and isolates provider migrations into two dedicated assemblies mapped via `BambuLabPrinterSetupOptions.MapMigrationsAssembly(...)`:
     - `host/Gsx.BambuLabPrinter.Unified.Migrations.Sqlite`
     - `host/Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql`
   - Whenever any entity mapping changes, generate incremental migrations for **both** `Unified` migration assemblies (plus `HttpApi.Host` if maintaining the standalone SQLite API host):
     ```bash
     # 1. Unified Host — SQLite incremental migration (append Sqlite suffix by convention)
     dotnet ef migrations add <MigrationName>Sqlite \
       --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.Sqlite \
       --startup-project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.Sqlite \
       --output-dir Migrations

     # 2. Unified Host — PostgreSQL incremental migration
     dotnet ef migrations add <MigrationName> \
       --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql \
       --startup-project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql \
       --output-dir Migrations

     # 3. Standalone HttpApi.Host — SQLite incremental migration
     dotnet ef migrations add <MigrationName>Sqlite \
       --project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.HttpApi.Host \
       --startup-project BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.HttpApi.Host \
       --output-dir Migrations
     ```
   - Never check migration support solely by migration name substrings; verify `IMigrationsAssembly.ModelSnapshot` `_Abp_DatabaseProvider` metadata (`EfCoreDatabaseProvider.PostgreSql` vs `EfCoreDatabaseProvider.Sqlite`).

2. **Background Notification & Event Localization Discipline**
   - Background MQTT/event handlers (`PrinterNotificationEventHandler`) execute without an HTTP request or `ICurrentUser`, so `ISettingProvider` cannot resolve per-user `Abp.Localization.DefaultLanguage`.
   - Persist the user's effective UI culture (`CultureName`) on user-configured rules (`DeviceNotificationRule`) at save time:
     - Validate explicit `CultureName` inputs on DTOs (`IValidatableObject` + `CultureInfo.GetCultureInfo`).
     - When a privileged administrator (`ManageAll`, `CurrentUser.Id != device.OwnerId`) edits another user's rules without passing an explicit `CultureName`, preserve the existing rule/owner `CultureName` instead of overwriting it with the admin's UI language.
   - During background dispatch, enter `using var cultureScope = CultureHelper.Use(culture, culture)` **per rule** across both template/placeholder rendering (`{PreviousState}`, `{CurrentState}`, `TriggerStateDisplayName`) and `await provider.SendAsync(context)`, expose the resolved `CultureName` on `PrinterNotificationContext`, and catch `CultureNotFoundException` to fall back gracefully to tenant/default language without dropping notifications.

---

## Automated CI/CD Release Pipeline

Defined in `.github/workflows/release.yml`, triggered automatically whenever a `v*` tag (e.g., `v0.2.0`) is pushed:
1. **`main` Branch Ancestry Guard (`verify-tag`)**: Verifies via `git merge-base --is-ancestor` that the tagged commit belongs to `origin/main` (tags pushed on non-`main` branches are skipped cleanly).
2. **Frontend Asset Bundle (`prepare-web-assets`)**: Restores `wwwroot/libs` once via `Volo.Abp.Cli` against official public registries.
3. **6-Platform Self-Contained Matrix (`build-binaries`)**: Publishes and merges `Gsx.BambuLabPrinter.Web.Unified` + `gsx-setup` for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, and `osx-arm64` (`osx-*` cross-compiled on `ubuntu-latest` to avoid hosted macOS runner capacity bottlenecks), running native CLI smoke tests on host-matching runners (`win-x64` and `linux-x64`).
4. **Multi-Arch GHCR Docker Push (`build-docker`)**: Cross-compiles `linux/amd64` and `linux/arm64` images using `$BUILDPLATFORM` and pushes to `ghcr.io/<owner>/<repo>` (`latest` tag is only updated on non-prerelease tags).
5. **GitHub Release (`publish-release`)**: Publishes all platform archives together with `SHA256SUMS.txt` and deployment instructions.

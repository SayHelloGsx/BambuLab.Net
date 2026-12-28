# Hosts, Multi-Provider Migrations, Docker & CI/CD Details

---

## 1. `Gsx.BambuLabPrinter.Web.Unified` Architecture

Path: `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified/`

### Bootstrap, Hot-Reload Loop & Safe Mode (`Program.cs` + `Gsx.Setup.Hosting`)
- `Program.cs` detects `--setup-headless` (`SetupHostRunner.IsHeadlessInvocation(args)`): suppresses Serilog console sink/banner in headless mode while always logging async to `Logs/logs.txt`. Rethrows `HostAbortedException` for EF tooling compatibility.
- Delegates execution to `SetupHostRunner.RunWebHostAsync<BambuLabPrinterWebUnifiedModule>(args, ...)`:
  1. Loads `App_Data/appsettings.setup.json` (`optional: true, reloadOnChange: false`) before `AddAppSettingsSecretsJson().UseAutofac().UseSerilog()`.
  2. Registers `HostLifecycleReloadCoordinator` (`ISetupHostReloadCoordinator`) and attaches `app.Lifetime`.
  3. On `RequestReload()` (e.g., DB provider/connection change from Setup Wizard or `gsx-setup`), waits `250ms` and stops Kestrel; the outer loop disposes the host and rebuilds a clean DI container with the updated `appsettings.setup.json`.
  4. When launched offline by `gsx-setup` with `--setup-headless`, boots a non-Kestrel ABP app with `SetupOptions.EnableIpcServer = false` and serves an ephemeral IPC socket (`ExitAfterClientDisconnect = true`, `IdleShutdownTimeout = 60s`).
- **Pre-setup DB bypass (`ConfigurePreSetupDatabaseBypass`)**: When `!setupState.IsInitialized`, `services.ConfigureWhenUninitialized<TOptions>` disables `PermissionManagementOptions`, `FeatureManagementOptions`, `SettingManagementOptions` static DB writes & dynamic stores, `AbpBackgroundWorkerOptions.IsEnabled`, and `BambuLabPrinterOptions.EnableBackgroundWorker`. Simultaneously, `SetupSafeSettingStoreDecorator` bypasses DB setting reads when uninitialized or in Safe Mode.
- **Startup migration & Safe Mode (`OnApplicationInitializationAsync`)**:
  - `SetupHostInitializationHelper.SeedWhenInitializedOrEnterSafeModeAsync(...)` skips migration/seeding while uninitialized.
  - Once initialized, resolves `UnifiedDbContext` + active `ISetupDatabaseProvider` -> `InitializeSchemaAsync(db)` -> `IDataSeeder.SeedAsync()` -> `diagnostics.ClearSafeMode()`. Any exception transitions to **Safe Mode** (`diagnostics.EnterSafeMode(...)`) so the host stays up for `gsx-setup` CLI repair.
  - **Admin Seeder Guard**: `BambuLabPrinterSetupModule` replaces `IIdentityDataSeeder` with `SetupAwareIdentityDataSeeder`, which no-ops whenever the `"admin"` role already has at least one member (preventing recreation of a default weak `admin` user on restarts).

### Module Composition (`BambuLabPrinterWebUnifiedModule`, 47 `[DependsOn]` modules)
- **Local modules**: `BambuLabPrinter{Web,Application,HttpApi,EntityFrameworkCore}`, `BambuLabPrinterUnifiedEntityFrameworkCoreModule`, `MiHome{Web,Application,HttpApi,EntityFrameworkCore}`, `BambuLabPrinterNotifications{MiHome,Email}`, `Setup{Application,HttpApi,Web,Hosting}`, `BambuLabPrinterSetupModule`.
- **ABP modules (`11.0.1`)**: Account (`Web/Application/HttpApi`), Identity (`Web/Application/HttpApi/EF`), PermissionManagement (`Application/HttpApi/EF/Domain.Identity`), SettingManagement (`Web/Application/HttpApi/EF`), FeatureManagement (`Web/Application/HttpApi/EF`), TenantManagement (`Web/Application/HttpApi/EF`), AuditLogging (`EF`), `AbpAutofacModule`, `AbpEntityFrameworkCoreSqliteModule`, `AbpEntityFrameworkCorePostgreSqlModule`, `AbpAspNetCoreMvcUiLeptonXLiteThemeModule` (`6.0.0`), `AbpAspNetCoreSerilogModule`, `AbpMailKitModule`, `AbpSwashbuckleModule`.
- **Setup & Provider Binding**:
  - `SetupOptions.ApplicationName = "BambuLab.Net"`
  - `BambuLabPrinterSetupOptions.UseDbContext<UnifiedDbContext>(...)` + `MapMigrationsAssembly("Sqlite", ...)` + `MapMigrationsAssembly("PostgreSql", ...)`.
  - `SetupDatabaseProviderHelper.ConfigureHostDatabase(context, configuration)` reads `Database:Provider` (default `"Sqlite"`):
    - SQLite: calls `AddAlwaysDisableUnitOfWorkTransaction()`, attaches `SqliteSetupWalInterceptor` (`WAL`, `synchronous=NORMAL`, `busy_timeout=15000`), binds SQLite migrations assembly.
    - PostgreSQL: enables `Npgsql.EnableLegacyTimestampBehavior`, binds PostgreSQL migrations assembly (keeps UOW transactions active).
- **Middleware Order**: `UseForwardedHeaders` (clears `KnownIPNetworks`/`KnownProxies`) -> Dev/ErrorPage+Hsts -> `UseHttpsRedirection` -> `MapAbpStaticAssets` -> `UseRouting` -> **`UseSetupEnforcement`** -> `UseAuthentication` -> optional `UseMultiTenancy` (`MultiTenancyConsts.IsEnabled = false`) -> `UseAbpRequestLocalization` -> `UseAuthorization` -> Swagger (`/swagger/v1/swagger.json`) -> `UseAuditing` -> `UseAbpSerilogEnrichers` -> `UseConfiguredEndpoints`.
- **Auth, Localization & Proxy Settings**:
  - Cookie auth (no OpenIddict, no JwtBearer, no Redis); `AbpAntiForgeryOptions` sets `SameSite=Lax` & `SecurePolicy=SameAsRequest`.
  - Languages: `zh-Hans`, `en`; `appsettings.json` defaults `Abp.Localization.DefaultLanguage` to `"zh-Hans"`.
  - Development VFS replaces embedded files with physical `src/` paths for `BambuLabPrinter` (5 modules), `MiHome` (5 modules), and conditionally `SetupDomainShared`, `SetupWeb`, `BambuLabPrinterSetup`.

### Branding, LeptonXLite 6.0 Overrides & Frontend Assets
- `BambuLabPrinterUnifiedBrandingProvider` (`[Dependency(ReplaceServices = true)]`) sets `AppName = "BambuLab.Net"`.
- `wwwroot/global-styles.css` is added to `LeptonXLiteThemeBundles.Styles.Global`. Under `@media (max-width: 767px)`, fixes LeptonXLite 6.0 mobile layout (where `.lpx-mobile-navbar` is 72px at the **top**) by setting `.lpx-footbar-container { bottom: 0 !important; padding-bottom: env(safe-area-inset-bottom, 0px); }` and adjusting `min-height` on `#lpx-wrapper`, `.lpx-content-container`, and `.lpx-content`.
- `package.json` depends only on `"@abp/aspnetcore.mvc.ui.theme.leptonxlite": "~6.0.0"`; `abp.resourcemapping.js` maps `@node_modules` -> `./wwwroot/libs` (`clean: ["@libs"]`).
- `Pages/Index.cshtml` links unauthenticated visitors to `~/Account/Login` and authenticated users to `/BambuLabPrinter/Devices`, `/BambuLabPrinter/Accounts`, and `/swagger`.

---

## 2. Multi-Provider EF Core Schema & Migrations

- **`UnifiedDbContext`** (`host/Gsx.BambuLabPrinter.Unified.EntityFrameworkCore`, `[ConnectionStringName("Default")]`):
  - Calls 8 `Configure*()` extensions: `PermissionManagement`, `SettingManagement`, `AuditLogging`, `Identity`, `FeatureManagement`, `TenantManagement`, `BambuLabPrinter`, `MiHome` (39 tables; **no OpenIddict**).
  - Registered via `AddAbpDbContext<UnifiedDbContext>()` without `ReplaceDbContext<...>()` — module DbContexts remain independently registered and resolve to `ConnectionStrings:Default`.
- **Design-Time Factories**:
  - `SqliteUnifiedDbContextFactory`: falls back to `"Data Source=BambuLabPrinter_Unified.db"`.
  - `PostgreSqlUnifiedDbContextFactory`: sets `Npgsql.EnableLegacyTimestampBehavior = true`; only accepts `ConnectionStrings:Default` if it contains `"Host="` (avoiding accidental SQLite string pickup), otherwise falls back to `Host=127.0.0.1;Port=5432;Database=bambulab;Username=postgres;Password=postgres`.
- **Existing Migrations Inventory**:
  - `Unified.Migrations.Sqlite`: `20261210083211_InitialSqlite`, `20261221050417_AddNotificationRuleCultureNameSqlite`, `20261225061731_AddNotificationRuleScheduleCronAndTimeZoneSqlite`.
  - `Unified.Migrations.PostgreSql`: `20261222074740_InitialPostgreSql` (includes `CultureName`), `20261225061742_AddNotificationRuleScheduleCronAndTimeZonePostgreSql`.
  - `HttpApi.Host`: `20261210083223_InitialSqlite` (6 module tables only), `20261221050407_AddNotificationRuleCultureNameSqlite`, `20261225061806_AddNotificationRuleScheduleCronAndTimeZoneSqlite`.

---

## 3. `Web.Unified` vs `HttpApi.Host` Comparison

| Feature | `Web.Unified` (`https://localhost:44398`) | `HttpApi.Host` (`https://localhost:44308`) |
|---|---|---|
| Purpose | All-in-one production UI + API host | Standalone headless REST API / microservice host (`/` -> `/swagger`) |
| Auth | Embedded ABP Identity + Account cookies | External AuthServer JWT Bearer (`Audience=BambuLabPrinter`) + Swagger OAuth (`BambuLabPrinter_Swagger`) |
| Database | SQLite or PostgreSQL via `Database:Provider` | SQLite only + local `SqliteWalConnectionInterceptor` (`busy_timeout=5000`, `AddAlwaysDisableUnitOfWorkTransaction`) |
| Migrations | `UnifiedDbContext` (39 tables), auto-migrates & seeds on boot | `BambuLabPrinterHttpApiHostMigrationsDbContext` (6 module tables only), manual migration |
| Setup / Reload / Safe Mode | Full `Gsx.Setup` + `Gsx.BambuLabPrinter.Setup` | None |
| Caching / CORS / Email | In-memory cache, no CORS, `AbpMailKitModule` | Redis cache + Redis DataProtection (non-Dev), CORS (`App:CorsOrigins`), no `AbpMailKitModule` |

---

## 4. Docker & Release Pipeline (`Dockerfile`, `.github/workflows/release.yml`)

- **Root `Dockerfile`**:
  - Multi-stage `mcr.microsoft.com/dotnet/sdk:11.0` (`--platform=$BUILDPLATFORM`) -> `mcr.microsoft.com/dotnet/aspnet:11.0`.
  - Installs Node/Yarn + `Volo.Abp.Cli`, replaces `/src/NuGet.Config` with `nuget.org`, rewrites `yarn.lock` to `https://registry.npmjs.org/`, runs `abp install-libs`.
  - Publishes **both** `Gsx.Setup.Cli` (`gsx-setup`) and `Gsx.BambuLabPrinter.Web.Unified` (`--self-contained false`) into `/app`, adds `/usr/local/bin/gsx-setup` wrapper (`cd /app && exec /app/gsx-setup "$@"`), exposes `8080`, declares `VOLUME ["/app/App_Data", "/app/Logs"]`.
- **`.github/workflows/release.yml` (triggered on `v*` tags)**:
  1. `verify-tag`: requires tagged commit to be an ancestor of `origin/main` (`git merge-base --is-ancestor`).
  2. `prepare-web-assets`: restores `wwwroot/libs` once and uploads `web-unified-wwwroot-libs`.
  3. `build-binaries`: 6 self-contained RIDs (`win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64` — `osx-*` cross-compiled on `ubuntu-latest`), merges `gsx-setup` + `Web.Unified` + `wwwroot/libs`, strips runtime `App_Data`/`Logs`/`*.db`/`*.sqlite`, smoke-tests `gsx-setup --help` on `win-x64`/`linux-x64`, computes SHA256.
  4. `build-docker`: multi-arch (`linux/amd64`, `linux/arm64`) push to `ghcr.io/<owner>/<repo>` (`latest` only on non-prerelease tags).
  5. `publish-release`: creates GitHub Release with all archives + `SHA256SUMS.txt`.

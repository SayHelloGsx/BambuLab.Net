# `Gsx.Setup` — IPC Protocol, Hosting Lifecycle, Web Middleware & `gsx-setup` CLI

Module root: `BambuLab.Net/abp/modules/Gsx.Setup/`

---

## 1. Local IPC Protocol & Security (`Gsx.Setup.Protocol` + `Gsx.Setup.Hosting`)

- **Wire Framing (`SetupIpcFraming`)**: 4-byte big-endian `Int32` length prefix + UTF-8 camelCase JSON body (`MaxFrameBytes = 4 MB`). Clean EOF returns `default`; truncated or invalid lengths throw `EndOfStreamException` / `InvalidDataException`.
- **Commands (`SetupIpcCommandNames`)**: `ping`, `get-status`, `get-schema`, `validate-step`, `apply-step`, `complete-setup`, `reload-host`.
- **Files in `<DataDir>` (default `App_Data/`)**:
  - `setup-state.json`: `SetupState` (`IsInitialized`, `InitializedAtUtc`, `LastUpdatedAtUtc`, `ConcurrencyStamp`, `CompletedSteps`), atomically written via temp file + Unix `0600` + `File.Move(..., overwrite: true)`.
  - `setup-endpoint.json`: `SetupEndpointManifest` (`Transport`, `Address`, `TokenFilePath`, `HostAssemblyPath`, `ContentRootPath`, `DataDirectory`, `ApplicationName`, `ProcessId`, `UpdatedAtUtc`).
  - `setup.ipc.token`: 32 random bytes as 64 lowercase hex chars (reused if length `>= 32`), restricted to current user + Administrators ACL on Windows or `0600` on Unix. Verified on every IPC call with `CryptographicOperations.FixedTimeEquals` (failure returns `"Setup:UnauthorizedIpc"`).
  - `setup.sock` (Unix): created at `<DataDir>/setup.sock` if UTF-8 path length `<= 96` bytes (`sun_path` limit), else `<Temp>/gsx-setup-<UserName>/<sha256(fullDataDir)[..16]>.sock`, mode `0600`.
- **Windows Named Pipe**: `gsx-setup-<sha256(normalizedLowercaseDataDir)[..16]>`, ACL granting current user `FullControl` + `BuiltinAdministrators` `ReadWrite` (fallback `PipeOptions.CurrentUserOnly`).
- **Dispatcher (`SetupIpcRequestDispatcher`)**: Activates `CultureHelper.Use(request.Culture)`, opens an async DI scope, invokes `SetupManager` on `SetupExecutionChannel.LocalCli` (auto-fetching current `ConcurrencyStamp` if omitted on `apply-step`/`complete-setup`), or triggers `_reloadCoordinator.RequestReload(...)` on `reload-host`. Maps `BusinessException` -> `bex.Code`, `AbpDbConcurrencyException` -> `"Setup:ConcurrencyConflict"`.
- **Connection String Masking**: `SetupIpcFraming.MaskConnectionStringSecrets` splits on `;` and replaces values of keys `Password`, `Pwd`, `Secret`, `AccessKey` (case-insensitive) with `******`.

---

## 2. `SetupManager` Validation, Step Lifecycle & Error Codes

- **Error Codes (`SetupErrorCodes`) & HTTP Mappings (`SetupHttpApiModule`)**:
  - `Setup:010001` `AlreadyInitializedWebLocked` -> `403`
  - `Setup:010002` `StepNotFound` -> `404`
  - `Setup:010003` `StepNotAllowedOnChannel` -> `403`
  - `Setup:010004` `ValidationFailed` -> `400`
  - `Setup:010005` `ExecutionFailed` -> *(default 500/403 ABP mapping)*
  - `Setup:010006` `RequiredStepsIncomplete` -> `400`
  - `Setup:010007` `StateMutationBusy` -> `409`
  - `Setup:010008` `ConcurrencyStampRequired` -> `400`
- **Field Types (`SetupFieldInputType`)**: `Text`, `Password`, `Number`, `Boolean`, `Select`, `MultiSelect`, `Textarea`.
- **Formal Validation (`ValidateFormalFieldRules`)**: skips fields whose `Visibility` (`DependsOnFieldKey` + `AllowedValues`) is unsatisfied; skips `IsRequired` when `IsSecret && HasExistingValue`; checks `MinLength`, `MaxLength`, numeric parsing, `Select`/`MultiSelect` (comma-separated tokens), and `RegexPattern` (1s timeout).
- **Execution Order on `ApplyStepAsync`**:
  1. Acquire distributed lock `"Gsx.Setup:StateMutation"` (`SetupOptions.StateLockTimeout`, default 30s).
  2. Require non-empty `concurrencyStamp`.
  3. Run formal validation -> `contributor.ValidateAndTestAsync` -> `contributor.ApplyAsync`.
  4. Mark step completed; if `completeSetupAfterApply`, ensure all required steps are complete and mark initialized.
  5. Save `SetupState` with optimistic concurrency stamp check.
  6. If `applyResult.RequiresHostReload`, invoke `_reloadCoordinator.RequestReload(...)`.

---

## 3. Hosting Helpers (`Gsx.Setup.Hosting`)

- **`SetupHostRunner.RunWebHostAsync<TStartupModule>`**:
  - Detects `--setup-headless` (`SetupConsts.HeadlessCliFlag`).
  - **Online Web Host**: loops while `!ct.IsCancellationRequested`, loading `App_Data/appsettings.setup.json` (`optional: true, reloadOnChange: false`), registering `HostLifecycleReloadCoordinator` (250ms stop delay to flush HTTP/IPC response), running Kestrel, and rebuilding the entire DI container in-process whenever `IsReloadPending == true`.
  - **Offline Headless Worker**: parses `--setup-ipc-address` & `--setup-ipc-token`, boots non-Kestrel `AbpApplicationFactory.CreateAsync<TStartupModule>` with `SetupOptions.EnableIpcServer = false`, runs ephemeral `SetupIpcServer` (`ExitAfterClientDisconnect = true`, `IdleShutdownTimeout = 60s`), and supports in-process reload via `HeadlessReloadCoordinator` (200ms cancel delay).
- **`SetupHostInitializationHelper.SeedWhenInitializedOrEnterSafeModeAsync`**:
  - Skips custom DB initializer + `IDataSeeder.SeedAsync()` while `!state.IsInitialized`.
  - Once initialized, runs both and clears Safe Mode; on any exception, calls `ISetupRuntimeDiagnostics.EnterSafeMode(ex.Message, ex)` so the host stays alive for CLI repair.
- **`ConfigureWhenUninitialized<TOptions>`**: Uses `PreSetupInitializationCache` (one read of `ISetupStateStore` per container lifecycle) so hosts can disable DB-touching ABP startup options until setup completes.

---

## 4. `SetupEnforcementMiddleware` & Standalone Web Wizard (`Gsx.Setup.Web`)

- **Always Pass-Through Paths**: `/libs/`, `/_content/`, `/_framework/`, `/__bundles/`, `/css/`, `/js/`, `/images/`, `/favicon.ico`. Applies `?culture=...` query param when present.
- **When `IsInitialized == false`**:
  - `/Setup`, `/Setup/*`, `/api/setup/wizard/*` -> allowed.
  - `/api/*` or JSON-accepting non-HTML requests -> **`503 Service Unavailable`** (`{ error: { code: "Setup:Required", message } }`).
  - Browser requests -> **`302 Found`** redirect to `/Setup`.
- **When `IsInitialized == true`**:
  - `GET /api/setup/wizard/status` -> allowed (returns redacted status for post-reload polling).
  - `/Setup`, `/Setup/*`, `/api/setup/wizard/*` -> **`403 Forbidden`** (`Setup:010001` JSON for APIs, standalone locked HTML card for browsers).
  - All other paths -> allowed.
- **Wizard Page (`Pages/Setup/Index.cshtml`, `setup-wizard.js`, `setup-wizard.css`)**:
  - `@page "/Setup"`, `Layout = null` (zero LeptonXLite/jQuery/DB dependency); `IndexModel.OnGetAsync` returns `Forbid()` if already initialized.
  - Sends CSRF token (`RequestVerificationToken`) from `<meta name="csrf-token">`, renders all 7 field input types + conditional visibility + Safe Mode banner, sets `completeSetupAfterApply: true` on the final step, and polls `GET /api/setup/wizard/status` (`waitForHostReload`: 900ms delay + 600ms interval up to 45s) before reloading schema or redirecting to `/`.
- **REST Routes (`SetupWizardController`, `api/setup/wizard`)**: `GET status`, `GET schema`, `POST validate-step`, `POST apply-step`, `POST complete`.

---

## 5. `gsx-setup` CLI (`cli/Gsx.Setup.Cli`)

- **Connection Resolution (`SetupIpcClientSession`)**:
  1. Direct `--ipc-address` + `--ipc-token` (3s timeout).
  2. `<hostDir>/App_Data/setup-endpoint.json` + token file (1.5s timeout + `ping`).
  3. Unless `--online-only`, auto-discovers host `.dll` (`--host-dll` -> `manifest.HostAssemblyPath` -> `*.runtimeconfig.json` excluding `gsx-setup.runtimeconfig.json` in `hostDir`, `bin/Release/net11.0`, `bin/Debug/net11.0`), spawns `dotnet <hostDll> --setup-headless --setup-ipc-address ... --setup-ipc-token ...`, polls `ping` up to 25s.
  4. `WaitForReloadAsync`: closes pipe/socket, waits 750ms, reconnects (re-reading `setup.ipc.token`), polls `get-status` until `!PendingHostReload` (35s timeout).
- **Commands**: `wizard` / `ui` (default interactive TUI with arrow-key menu + masked `*` password input), `status`, `steps`/`list`, `get`/`show`, `test`/`validate`, `set`, `apply` (JSON file `{ "<stepId>": { "<field>": "<val>" } }`), `complete`, `reload`, `help`.
- **Key Flags**: `--host-dir`, `--host-dll`, `--ipc-transport`, `--ipc-address`, `--ipc-token`, `-s`/`--step`, `-f`/`--field`, `--file`, `--stamp`, `-l`/`--lang <zh-Hans|en>`, `--set <Key=Value>`, `--complete`, `--online-only`, `--no-wait-reload`, `--json`, `-h`/`--help`.
- **Exit Codes**: `0` success/help, `1` CLI/validation/apply error, `2` IPC/headless connection failure, `130` `Ctrl+C`.

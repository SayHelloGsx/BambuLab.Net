# Repository AI Guidelines (`BambuLab.Net`)

For ABP Framework C# work, load and follow `.agents/skills/abp-framework-development/SKILL.md`.

Respect the project's ABP version (`.NET 11`, **ABP `11.0.1`**, `Volo.Abp.Mapperly`, `LeptonXLite 6.0.0`) and existing conventions. Keep domain behavior in Domain, contracts in Application.Contracts, use-case orchestration in Application, and EF Core details in the provider project.

For mutable aggregate updates, preserve the `ConcurrencyStamp` flow: include it in read and update DTOs, assign the incoming value to the loaded entity before update, and do not suppress concurrency conflicts.

---

## Module & Subsystem Handover Skills (`.agents/skills/`)

This repository ships modular AI handover skills covering every project, module, host, migration assembly, CLI, and release workflow. Before modifying a subsystem, read its matching `SKILL.md` (and any linked `references/*.md` files as needed):

| Scope / Path | Skill | Covers (`.csproj` Projects & Subsystems) |
|---|---|---|
| Cross-cutting ABP conventions | [abp-framework-development](.agents/skills/abp-framework-development/SKILL.md) | DDD layers, Mapperly, EF Core, concurrency, permissions, localization, UOW, Razor/JS (`NUglify`), LeptonXLite 6.0, testing |
| `BambuLab.Sdk/` | [bambulab-sdk](.agents/skills/bambulab-sdk/SKILL.md) | `BambuLab.Sdk` (`net8.0;net10.0;net11.0`), `BambuLab.Sdk.Tests`, `ExampleConsole`, `MiHomeNotification` — Cloud auth/2FA, MQTT/state reducer, commands, implicit FTPS, Port 6000/RTSPS camera, `.3mf` |
| `MiHome.Sdk/` | [mihome-sdk](.agents/skills/mihome-sdk/SKILL.md) | `MiHome.Sdk` (`net8.0;net10.0;net11.0`, zero deps), `MiHome.Sdk.Tests` — Xiaomi Passport QR login, RC4-drop1024 MIoT Cloud RPC, MIoT-Spec XiaoAi TTS |
| `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/{src,test}/` | [gsx-bambulab-printer](.agents/skills/gsx-bambulab-printer/SKILL.md) | `Domain.Shared`, `Domain`, `Application.Contracts`, `Application`, `EntityFrameworkCore`, `HttpApi`, `HttpApi.Client`, `Web`, `Installer`, plus 5 test projects — `BambuLabAccount`, `Device`, `PrinterSessionManager`, notifications, 47 REST endpoints, Razor workbench |
| `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/`, `Dockerfile`, `.github/workflows/release.yml` | [gsx-bambulab-printer-hosts](.agents/skills/gsx-bambulab-printer-hosts/SKILL.md) | `Host.Shared`, `Unified.EntityFrameworkCore`, `Unified.Migrations.{Sqlite,PostgreSql}`, `Web.Unified`, `HttpApi.Host`, Docker persistence, multi-provider EF migrations, CI/CD release pipeline |
| `BambuLab.Net/abp/modules/Gsx.MiHome/` | [gsx-mihome](.agents/skills/gsx-mihome/SKILL.md) | 7 `src/*` layers + `EntityFrameworkCore.Tests` — `MiHomeAccount`, `MiHomeSpeaker`, QR login cache, auto-refresh, `IMiHomeVoiceIntegrationService`, `/MiHome/*` Razor UI |
| `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Notifications.{Email,MiHome}/` | [gsx-bambulab-printer-notifications](.agents/skills/gsx-bambulab-printer-notifications/SKILL.md) | `EmailNotificationProvider` (`IEmailSender`), `XiaoAiNotificationProvider` (`IMiHomeVoiceIntegrationService`), `IBambuNotificationProvider` plugin boundary, adding new channels |
| `BambuLab.Net/abp/modules/Gsx.Setup/` | [gsx-setup](.agents/skills/gsx-setup/SKILL.md) | `Protocol`, `Domain.Shared`, `Domain`, `Application.Contracts`, `Application`, `Hosting`, `HttpApi`, `Web`, `cli/Gsx.Setup.Cli` (`gsx-setup`), 2 test projects — first-run wizard, IPC, Safe Mode, live reload |
| `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Setup/` | [gsx-bambulab-printer-setup](.agents/skills/gsx-bambulab-printer-setup/SKILL.md) | `Gsx.BambuLabPrinter.Setup`, `Gsx.BambuLabPrinter.Setup.Tests` — `DatabaseSetupStepContributor`, `AdminAccountSetupStepContributor`, SQLite WAL/UOW lock protection, PostgreSQL snapshot checks, `SetupAwareIdentityDataSeeder` |

---

## Repository-Wide Guardrails

- **Multi-provider EF Core migrations**: Keep module EF Core mappings provider-agnostic. Any entity/mapping change in `Gsx.BambuLabPrinter` or `Gsx.MiHome` requires regenerating migrations for **both** `Unified.Migrations.Sqlite` and `Unified.Migrations.PostgreSql` (plus `HttpApi.Host` if keeping the standalone API host current). See [gsx-bambulab-printer-hosts](.agents/skills/gsx-bambulab-printer-hosts/SKILL.md).
- **Zero-dependency boundaries**: Keep `MiHome.Sdk`, `Gsx.Setup.Protocol`, and `Gsx.Setup.Cli` free of external NuGet dependencies (`BambuLab.Net/abp/Directory.Build.props` intentionally excludes `Gsx.Setup.Protocol` and `Gsx.Setup.Cli` from `Microsoft.Bcl.Cryptography`). Keep `BambuLab.Sdk` and `MiHome.Sdk` compatible with `net8.0;net10.0;net11.0`.
- **Internal feeds & frontend libs**: `Web.Unified/wwwroot/libs` is git-ignored (restore with `abp install-libs`). Do not commit internal NuGet feed overrides into `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/NuGet.Config` (nearest-file precedence breaks Docker builds).
- **Production JS minification**: In `<abp-script>` files, never place an early `if (!root) return;` guard ahead of `const`/`let` + `function` declarations (`NUglify` hoists `function` declarations in Production); wrap logic in `function init(root) { ... }`.

---
name: gsx-bambulab-printer-notifications
description: "Develop, configure, debug, or extend the notification provider plugins for `Gsx.BambuLabPrinter` (`Gsx.BambuLabPrinter.Notifications.Email` and `Gsx.BambuLabPrinter.Notifications.MiHome`) or build a new `IBambuNotificationProvider` channel plugin. Use whenever modifying `EmailNotificationProvider`, `XiaoAiNotificationProvider`, `IBambuNotificationProvider`, `BambuNotificationProviderResolver`, `PrinterNotificationEventHandler` plugin dispatch, SMTP/MailKit host wiring, or adding a new notification integration channel (e.g., Webhook, Telegram, WeCom, Push)."
metadata:
  short-description: Email & XiaoAi notification provider plugins
---

# `Gsx.BambuLabPrinter` Notification Plugins Handover Guide

`Gsx.BambuLabPrinter` uses a pluggable, convention-discovered notification provider architecture. Two first-party plugin modules ship in this repository alongside the built-in `ConsoleNotificationProvider`:

- **`Gsx.BambuLabPrinter.Notifications.Email`** (`BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Notifications.Email/`) — SMTP/plain-text email delivery via ABP `IEmailSender`.
- **`Gsx.BambuLabPrinter.Notifications.MiHome`** (`BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Notifications.MiHome/`) — XiaoAi smart speaker TTS voice broadcasts via `IMiHomeVoiceIntegrationService`.

Both plugins import `..\Gsx.BambuLabPrinter\common.props` (`Version=0.2.0`, `net11.0`, `Nullable=enable`, empty `RootNamespace`), are included in `Gsx.BambuLabPrinter.sln`, and require **zero UI edits** in `Gsx.BambuLabPrinter.Web` (the notification settings modal dynamically renders providers and their parameters).

## Plugin Project Inventory

| Plugin | `.csproj` & Module Class | `[DependsOn]` / ProjectRefs | Provider Class & `Name` |
|---|---|---|---|
| **Email** | `Gsx.BambuLabPrinter.Notifications.Email.csproj` / `BambuLabPrinterNotificationsEmailModule` | `BambuLabPrinterApplicationModule`, `AbpEmailingModule` (`Volo.Abp.Emailing` `11.0.1`). Does **not** directly depend on `Volo.Abp.MailKit`. | `EmailNotificationProvider` (`Name = "Email"`, `SupportsCustomContent = true`) |
| **MiHome (XiaoAi)** | `Gsx.BambuLabPrinter.Notifications.MiHome.csproj` / `BambuLabPrinterNotificationsMiHomeModule` | `BambuLabPrinterApplicationModule`, `MiHomeApplicationContractsModule` (decoupled from `Gsx.MiHome.Application` & `MiHome.Sdk`). | `XiaoAiNotificationProvider` (`Name = "XiaoAi"`, `SupportsCustomContent = true`) |

## Core Plugin Boundary (Exact Names in `Gsx.BambuLabPrinter.Application`)

- **Interface**: `IBambuNotificationProvider` (`Gsx.BambuLabPrinter.Application/Gsx/BambuLabPrinter/Notifications/IBambuNotificationProvider.cs`) — *not `IPrinterNotificationProvider`*.
  - Members: `Name`, `SupportsCustomContent`, `ParameterDescriptors`, `GetDisplayName(IStringLocalizer)`, `GetDescription(IStringLocalizer)`, default method `GetParametersAsync(Guid ownerId, IStringLocalizer defaultLocalizer, CancellationToken)` (maps descriptors to `"text"`/`"password"`), and `SendAsync(PrinterNotificationContext, CancellationToken)`.
- **Built-in provider**: `ConsoleNotificationProvider` (`Name = "Console"`, `SupportsCustomContent = true`, virtual `OutputWriter => Console.Out`).
- **Auto-discovery & Override**: `BambuNotificationProviderConventionalRegistrar` auto-registers every concrete `IBambuNotificationProvider` as Transient (`TryAddEnumerable`). `BambuNotificationProviderResolver` deduplicates by `Name` (`OrdinalIgnoreCase`), keeps the **last** registration (enabling host/test overrides), and sorts `"Console"` first then alphabetically.
- **Storage**: `DeviceNotificationRule` has **no** separate `Target` column — all provider-specific parameters (`To`, `Subject`, `SpeakerIds`, etc.) are stored in `ParametersJson` (max `4096` chars, parsed case-insensitively by `PrinterNotificationTemplateRenderer`).
- **Dispatch (`PrinterNotificationEventHandler`)**:
  - Subscribes to `PrinterStatusChangedEto`, `PrinterOnlineStateChangedEto`, and `PrinterHmsFaultEto`.
  - Evaluates per-rule `ActiveScheduleCron` in the rule's timezone, enters `using var tenantScope = _currentTenant.Change(tenantId)` and per-rule `using var cultureScope = CultureHelper.Use(...)`, renders `RenderedContent` (when `SupportsCustomContent == true`), and calls `await provider.SendAsync(context)` inside a per-rule `try/catch` (isolating provider failures).
  - Test button (`POST /api/bambulab-printer/devices/{id}/notifications/test`) sets `context.IsTest = true`, bypasses Cron schedules, and propagates exceptions directly to the caller.

## First-Party Plugin Details

### 1. `EmailNotificationProvider` (`Gsx.BambuLabPrinter.Notifications.Email`)
- **Localization & Errors**: Embeds `Localization/{en,zh-Hans}.json` merged directly into `BambuLabPrinterResource` and maps exception namespace `"BambuLabPrinterEmail"` -> `BambuLabPrinterResource`.
  - `EmailNotificationErrorCodes.RecipientRequired` (`BambuLabPrinterEmail:0001`)
  - `EmailNotificationErrorCodes.InvalidRecipientEmail` (`BambuLabPrinterEmail:0002`, `WithData("Email", ...)`)
- **Parameters**:
  - `To` (required, `"text"`): comma/semicolon-separated addresses, trimmed & deduplicated case-insensitively, validated via `MailAddress.TryCreate` + exact match + `Host.Contains('.')`.
  - `Subject` (optional, `"text"`): defaults to `$"[{context.DeviceName}] {context.TriggerStateDisplayName}"`; prefixed with `Notification:Email:TestPrefix` (`"[TEST] "` / `"[测试] "`) when `context.IsTest`.
- **Delivery**: Sends plain-text email (`isBodyHtml: false`) sequentially per recipient via `IEmailSender.SendAsync(...)`.
- **Host Requirement**: `Web.Unified` adds `Volo.Abp.MailKit` (`AbpMailKitModule`) + `AbpSettingManagementWebModule` to configure `Abp.Mailing.*` SMTP settings. `HttpApi.Host` does **not** include `Volo.Abp.MailKit` by default.

### 2. `XiaoAiNotificationProvider` (`Gsx.BambuLabPrinter.Notifications.MiHome`)
- **Localization**: Uses `IStringLocalizer<MiHomeResource>` (keys live in `Gsx.MiHome.Domain.Shared`: `Notification:Provider:XiaoAi`, `Notification:Provider:XiaoAiDesc`, `Notification:Param:SpeakerIds`, `Notification:Param:SpeakerIdsEmptyHint`, `Notification:TestPrefix`).
- **Dynamic Parameters**: Overrides `GetParametersAsync(ownerId, ...)` to query `IMiHomeVoiceIntegrationService.GetAvailableTargetsForOwnerAsync(_currentTenant.Id, ownerId, ct)` and return:
  - `Key = "SpeakerIds"`, `IsRequired = true`, `InputType = "multiselect"`, `Options = [{ Value = speakerId, Label = "{Name} ({Online|Offline})" }]`, `EmptyOptionsHint`.
  - Note: `DeviceAppService.GetNotificationSettingsAsync` passes `device.OwnerId` (NOT `CurrentUser.Id`), so `ManageAll` admins see the device owner's speakers.
- **Delivery**: Parses comma-separated GUIDs from `Parameters["SpeakerIds"]` (throws `MiHomeErrorCodes.Speakers.NotSelected` if empty), prepends `Notification:TestPrefix` when `context.IsTest`, and calls `IMiHomeVoiceIntegrationService.SpeakToTargetsAsync(..., ThrowOnAnyFailure = context.IsTest)`.

## How to Add a New Notification Provider Plugin

1. Create `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter.Notifications.<Channel>/` importing `..\Gsx.BambuLabPrinter\common.props`, targeting `net11.0`, referencing `Gsx.BambuLabPrinter.Application` (and only `Application.Contracts` of any external domain module).
2. Implement `IBambuNotificationProvider` with `[ExposeServices(typeof(IBambuNotificationProvider), typeof(MyProvider))]` and `ITransientDependency`:
   - Choose a unique, stable `Name` (`<= 64` chars).
   - Return static `ParameterDescriptors` OR override `GetParametersAsync` for dynamic `"select"` / `"multiselect"` options (UI renders `"text"`, `"password"`, `"select"`, `"multiselect"` automatically).
   - Use only `context.TenantId`, `context.OwnerId`, `context.Parameters`, `context.RenderedContent`, `context.IsTest` inside `SendAsync`.
3. Create `*Module : AbpModule` (`[DependsOn(typeof(BambuLabPrinterApplicationModule), ...)]`), embed localization into `BambuLabPrinterResource` if needed, and register via `TryAddEnumerable(ServiceDescriptor.Transient<IBambuNotificationProvider, MyProvider>())`.
4. Add the project to `Gsx.BambuLabPrinter.sln` and add `[DependsOn]` to target host(s) (`Web.Unified`, `HttpApi.Host`).

## Critical Gotchas

- **No `ICurrentUser` in `SendAsync`**: Background MQTT events execute outside HTTP requests. Never inject `ICurrentUser` or call `[Authorize]` AppServices from a provider — use `[IntegrationService]` + `context.TenantId`/`context.OwnerId`.
- **Host Wiring for MiHome Plugin**: Because `Gsx.BambuLabPrinter.Notifications.MiHome` only references `Gsx.MiHome.Application.Contracts`, hosts MUST also include `MiHomeApplicationModule` + `MiHomeEntityFrameworkCoreModule` + `modelBuilder.ConfigureMiHome()`.
- **`ParametersJson` is Plaintext**: `IsSecret = true` only masks the Web UI input (`type="password"`). Do not store long-lived sensitive credentials in `ParametersJson`; store them in a dedicated encrypted entity (`IStringEncryptionService`) as `Gsx.MiHome` does.
- **`AutoConnect` Prerequisite**: Real-time background alerts only fire while the printer's MQTT session is active (`Device.AutoConnect == true && Device.IsEnabled == true` and `BambuLabPrinterOptions.EnableBackgroundWorker == true`).
- **XiaoAi Speech Sanitization**: `MiHomeSpeakerAppService.NormalizeSpeechText` strips punctuation other than `,`，`.`。; write XiaoAi templates using commas/periods for pauses.
- **Duplicate `Name` Shadowing**: Last registration per `Name` wins in `BambuNotificationProviderResolver`.

## Test Commands

```bash
# Email provider unit/integration tests (3 [Fact]s in EmailNotificationProvider_Tests)
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/test/Gsx.BambuLabPrinter.Application.Tests/Gsx.BambuLabPrinter.Application.Tests.csproj

# Core notification dispatch, culture, Cron/timezone & multi-provider tests
dotnet test BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/test/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests/Gsx.BambuLabPrinter.EntityFrameworkCore.Tests.csproj

# XiaoAi provider + MiHome integration tests
dotnet test BambuLab.Net/abp/modules/Gsx.MiHome/test/Gsx.MiHome.EntityFrameworkCore.Tests/Gsx.MiHome.EntityFrameworkCore.Tests.csproj
```

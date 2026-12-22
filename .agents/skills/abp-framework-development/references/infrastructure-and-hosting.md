# Infrastructure services, security, background execution, and hosting

Read this file when working with ABP DI/interception, localization/VFS, encryption/auth/blob storage, options/settings/features, distributed events/outbox/inbox, caching, distributed locking, background jobs/workers, or host startup and middleware composition.

## DI, conventional registration, and interception

- Use `Clock`/`IClock`, `GuidGenerator`/`IGuidGenerator`, `CurrentUser`, and `CurrentTenant` instead of static system APIs or ambient globals.
- Prefer ABP conventional DI (`ApplicationService`, `DomainService`, `ITransientDependency`, `IScopedDependency`, `ISingletonDependency`).
- **Default interface-exposure suffix rule**: ABP exposes a class by itself plus any interface whose name ends with a suffix of the class name (e.g., `PdfExporter` automatically exposes `IPdfExporter` and `IExporter`, **not** `ICanExport`). Use `[ExposeServices(typeof(...))]` or register a `ConventionalRegistrarBase` in `PreConfigureServices` (as `Gsx.BambuLabPrinter` does for `IBambuNotificationProvider`) when interfaces do not share a suffix.
- **`[Dependency]` precedence**: `[Dependency(Lifetime = ..., TryRegister = true, ReplaceServices = true)]` takes precedence over `I*Dependency` marker interfaces.
- **Keyed DI services (ABP 8.1+)**: Use `[ExposeKeyedService<TService>("key")]` on conventional classes to expose native .NET keyed services cleanly.
- Automatic authorization, validation, UOW, and action auditing depend on DI interception; resolve services through DI and invoke via interface or `virtual` method.
- Reuse `CancellationTokenProvider.Token` when a contract omits a `CancellationToken` parameter.

## Options, settings, features, permissions, and invariants

Use the mechanism that matches the question:

| Mechanism | Answers | Typical API |
|---|---|---|
| Options / Configuration | How is this process deployed or tuned? | `IOptions<T>` / `Configure<T>` |
| Setting | What mutable value applies at global, tenant, or user scope? | `ISettingProvider` (read); `ISettingManager` (management only) |
| Feature | Is a tenant/edition capability enabled or what quota applies? | `IFeatureChecker`, `[RequiresFeature]` |
| Permission | May this current principal perform the operation? | `[Authorize]`, `IPermissionChecker` |
| Domain invariant | Is this state transition valid regardless of caller or config? | Aggregate root / domain service |

- Define `SettingDefinitionProvider` and `FeatureDefinitionProvider` with localized display metadata and appropriate `ValueType` (e.g., `ToggleStringValueType`, `FreeTextStringValueType` with validators) so management UIs render valid editors.
- Parse typed setting/feature values deterministically and fail explicitly on invalid persisted values.
- Do not inject `ISettingManager` into public or domain code just to read settings; use read-only `ISettingProvider` or pass a domain-facing capability value.

## Localization and Virtual File System (VFS)

- Embed JSON localization files and static module assets via `<EmbeddedResource>` + `AbpVirtualFileSystemOptions.FileSets.AddEmbedded<TModule>()`.
- In development hosts, map embedded module files back to physical source paths with `ReplaceEmbeddedByPhysical<TModule>(...)` so localization/view edits take effect without rebuilding dependent assemblies.
- Configure resources in `Domain.Shared`:

```csharp
Configure<AbpLocalizationOptions>(options =>
{
    options.Resources
        .Add<MyModuleResource>("en")
        .AddBaseTypes(typeof(AbpValidationResource))
        .AddVirtualJson("/Localization/MyModule");
});
```

- Inherit shared keys with `AddBaseTypes(...)` (e.g., `AbpUiResource` in `HttpApi`/UI modules) rather than duplicating standard strings.
- Follow ABP naming conventions for automatic UI/validation lookup: `DisplayName:<PropertyName>`, `Enum:<EnumType>.<MemberName>`, and full namespaced error codes (`Module:010001`) mapped via `AbpExceptionLocalizationOptions.MapCodeNamespace(...)`.
- Culture fallback resolves specific culture → neutral culture → resource default culture → key itself (`zh-Hans` → `zh` → `en` → key). Keep `DefaultCulture` entries complete.
- **Background localization outside HTTP requests**: Distributed event handlers, MQTT callbacks, and background jobs/workers have no ambient HTTP request culture and `CurrentUser.Id == null` (so `ISettingProvider` cannot read per-user `Abp.Localization.DefaultLanguage`). For user-facing background notifications (such as `DeviceNotificationRule` in `Gsx.BambuLabPrinter`):
  - Persist `CultureName` on the rule/entity when the owner saves settings (validate explicit DTO `CultureName` inputs formally via `IValidatableObject` + `CultureInfo.GetCultureInfo`), and preserve existing owner `CultureName` when a `ManageAll` administrator updates another user's resource without specifying an explicit `CultureName`.
  - During dispatch, wrap template/placeholder localization (including state placeholders like `{PreviousState}` / `{CurrentState}`) and `await provider.SendAsync(context)` inside a per-rule `CultureHelper.Use(culture, culture)` scope, propagate the effective `CultureName` on the notification context for downstream/queued providers, lazy-load tenant/global `DefaultLanguage` only when a rule lacks a valid `CultureName`, and catch `CultureNotFoundException` to fall back without dropping notifications.

## Security: encryption, authentication, dynamic claims, and blobs

- **Secrets at rest (`IStringEncryptionService`)**: Never store external passwords, API keys, refresh tokens, or device access codes in plaintext in the database. Encrypt them with `IStringEncryptionService` (as `Gsx.BambuLabPrinter` does for Bambu accounts and device access codes), mark DTO/entity secret members with `[DisableAuditing]`, and configure a strong production `AbpStringEncryptionOptions` passphrase/salt from secret configuration (never rely on a hardcoded fallback key in production).
- **Authentication server (OpenIddict)**: Modern ABP uses **OpenIddict** (not legacy IdentityServer4). Development templates may use dev/ephemeral signing & encryption keys, but production hosts must configure explicit X.509 certificates for token signing and encryption and persist Data Protection keys (e.g., Redis) across instances.
- **Dynamic Claims**: Modern ABP supports `AbpClaimsPrincipalFactoryOptions.IsDynamicClaimsEnabled = true` with `app.UseDynamicClaims()` so role/security claim updates take effect without forcing users to log out and re-authenticate. Enable deliberately and understand the cache/refresh cost per host.
- **Blob Storing (`IBlobContainer<T>`)**: Store user uploads, images, reports, and binary files through ABP's tenant-aware Blob Storing abstraction (FileSystem, Azure, S3/S3-compatible, MinIO, DB) rather than large binary columns in aggregate tables.

## Distributed events, outbox, and inbox

- Use `ILocalEventBus` for in-process handlers in the same bounded context. Use `IDistributedEventBus` with serialization-safe ETOs and stable `[EventName]` for module/service integration.
- ABP's default `LocalDistributedEventBus` runs in-process inside the publisher's UOW — do not assume it proves broker behavior.
- Keep `onUnitOfWorkComplete: true` (default) so rolled-back transactions do not publish events.
- With a real broker (RabbitMQ, Kafka, Azure Service Bus, Rebus), configure **Transactional Outbox** in the same DB/transaction as domain data when committed changes must eventually publish, and **Transactional Inbox** when consumers need transactional handling + duplicate suppression.
- Outbox/inbox require provider entity mappings, migrations, and a real distributed-lock provider in multi-instance hosts. Keep each configured lock/DB name unique. Do not bypass outbox (`useOutbox: false`) merely for latency.
- Always design handlers to be idempotent and resilient to retries, duplicates, and out-of-order delivery.

## Caching: `IEntityCache` vs `IDistributedCache`

- **Entity Cache (`IEntityCache<TEntity, TKey>` / `IEntityCache<TEntity, TCacheItem, TKey>`)**: Register with `context.Services.AddEntityCache<...>()` for read-heavy single-entity lookups. ABP provides automatic cache-aside loading and automatic invalidation on entity change events (ABP 10.3+ also includes batch APIs).
- **Typed Distributed Cache (`IDistributedCache<TCacheItem, TKey>`)**: Use for custom, composite, external-API, or telemetry snapshots (e.g., printer state snapshots in `Gsx.BambuLabPrinter`). Annotate cache item classes with `[CacheName("...")]`.
- The default distributed cache is process-local memory; configure Redis or another shared provider in multi-instance hosts.
- ABP's `DistributedCacheKeyNormalizer` includes cache name, `KeyPrefix`, and current tenant ID by default. Use `[IgnoreMultiTenancy]` only for truly global/host cache items, and include every other visibility dimension (user/owner, locale, audience, version) in the key.
- Cache serializable DTO-like items — never tracked entities or service instances.
- Treat cache as derived state: pass `considerUow: true` when cache mutations should wait for UOW completion, or invalidate post-commit so uncommitted data never leaks into shared cache.
- `AbpDistributedCacheOptions.HideErrors` defaults to `true`. For correctness/security-sensitive paths, decide explicitly whether cache outages may degrade to the source of truth or must fail fast.

## Distributed locks

- Acquire locks via `IAbpDistributedLock.TryAcquireAsync(key, timeout, cancellationToken)` with a namespaced key including tenant/host and resource ID, disposed via `await using`.
- A `null` handle means acquisition failed: retry per policy or fail explicitly — never enter the critical section without a handle.
- When protecting a database invariant, hold the lock until the owning UOW commits (releasing inside an inner method while an outer UOW still holds the transaction can race).
- A distributed lock coordinates concurrency; it never replaces DB unique constraints, `ConcurrencyStamp`, or idempotency keys.
- `Volo.Abp.DistributedLocking.Abstractions` falls back to an in-process lock unless the host configures a real provider (Redis, SQL, ZooKeeper, etc.).

## Background jobs vs background workers

| Dimension | Background job (`AsyncBackgroundJob<TArgs>`) | Background worker (`AsyncPeriodicBackgroundWorkerBase`) |
|---|---|---|
| Shape | One queued, finite operation | Recurring or long-lived schedule |
| Durability / retry | Provider-backed queue with retry/abandon policy | Recurring trigger; state re-read each run |
| Payload | Small serialization-safe args (IDs + scalars) | None — resolve current state per tick |
| Examples | Emails, exports, deferred webhooks | Session reconciliation, cleanup, polling |

### Background jobs

- Pass identifiers and small immutable scalars — never entities, streams, or DI services.
- Make jobs idempotent; let retryable exceptions bubble so the provider retries/abandons according to policy.
- Include a trusted `TenantId` when tenant-scoped, then re-read fresh state inside `CurrentTenant.Change(args.TenantId)` and an explicit/ambient UOW.
- Enqueue safely with transaction boundaries: `IUnitOfWork.OnCompleted` is not durable across process crashes; use a transactional job store or outbox when guaranteed enqueue is required.
- **ABP 10.6 enhancements (`AbpBackgroundJobWorkerOptions`)**: Opt-in support for `StoreSuccessfulJobs` + `SuccessfulJobRetentionTime` (adds `CompletionTime` column in EF Core), per-arg dedicated workers (`AddDedicatedWorker<TArgs>(...)`), `MaxParallelJobExecutionCount`, and application-name isolation (ABP 9.2+). Check migration requirements when enabling `StoreSuccessfulJobs`.

### Background workers

- Workers are singleton-like; always resolve scoped repositories/services from `PeriodicBackgroundWorkerContext.ServiceProvider` (which creates a scope per tick).
- Open and complete an explicit UOW when repository calls are not already wrapped by an intercepted boundary.
- Register workers in `OnApplicationInitializationAsync` via `await context.AddBackgroundWorkerAsync<TWorker>()`, gated by an options flag so tests and non-worker hosts can disable them cleanly.
- Every cluster replica runs the worker unless partitioned, guarded by `IAbpDistributedLock`, or isolated to a dedicated worker host. Do not assume the default timer provides Quartz/Hangfire persistence or cron semantics.

## Host startup and middleware composition

- Modern ABP uses minimal hosting (`Program.cs` with `await builder.AddApplicationAsync<THostModule>()` and `await app.InitializeApplicationAsync()`), not legacy `Startup.cs`. For local multi-service orchestration, use .NET Aspire or Docker Compose (Tye is retired).
- **Static assets**: Use `app.MapAbpStaticAssets()` (introduced in ABP 9/10 for .NET static web asset delivery, replacing `app.UseStaticFiles()`). Razor Runtime Compilation was removed in ABP 10 / .NET 10 in favor of Hot Reload.
- **Canonical ASP.NET Core middleware order** in host `OnApplicationInitialization(Async)`:
  1. Exception page / `UseErrorPage()` / `UseHsts()`
  2. `UseHttpsRedirection()`
  3. `UseCorrelationId()`
  4. `MapAbpStaticAssets()`
  5. `UseRouting()`
  6. `UseCors()`
  7. `UseAuthentication()`
  8. `UseMultiTenancy()` *(after authentication, before authorization & localization)*
  9. `UseAbpRequestLocalization()`
  10. `UseDynamicClaims()` *(when enabled)*
  11. `UseAuthorization()`
  12. `UseSwagger()` / `UseAbpSwaggerUI()`
  13. `UseAuditing()`
  14. `UseAbpSerilogEnrichers()`
  15. `UseConfiguredEndpoints()`
- Keep reusable modules free of host middleware calls, connection strings, or provider selection.

## Official ABP 10.6 sources

- Docs: [DI](https://abp.io/docs/10.6/framework/fundamentals/dependency-injection), [localization](https://abp.io/docs/10.6/framework/fundamentals/localization), [virtual file system](https://abp.io/docs/10.6/framework/infrastructure/virtual-file-system), [string encryption](https://abp.io/docs/10.6/framework/infrastructure/string-encryption), [blob storing](https://abp.io/docs/10.6/framework/infrastructure/blob-storing), [dynamic claims](https://abp.io/docs/10.6/framework/fundamentals/dynamic-claims), [distributed events & outbox/inbox](https://abp.io/docs/10.6/framework/infrastructure/event-bus/distributed), [caching](https://abp.io/docs/10.6/framework/fundamentals/caching), [entity cache](https://abp.io/docs/10.6/framework/fundamentals/entity-cache), [distributed locking](https://abp.io/docs/10.6/framework/infrastructure/distributed-locking), [background jobs](https://abp.io/docs/10.6/framework/infrastructure/background-jobs), [background workers](https://abp.io/docs/10.6/framework/infrastructure/background-workers), [ABP 10.6 migration guide](https://abp.io/docs/10.6/release-info/migration-guides/abp-10-6).
- Source: [`DistributedCacheKeyNormalizer`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Caching/Volo/Abp/Caching/DistributedCacheKeyNormalizer.cs), [`DistributedCache<TCacheItem,TCacheKey>`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Caching/Volo/Abp/Caching/DistributedCache.cs), [ABP 10.6 skills](https://github.com/abpframework/abp/tree/10.6.0/.claude/skills).

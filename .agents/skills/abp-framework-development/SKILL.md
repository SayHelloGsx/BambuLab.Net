---
name: abp-framework-development
description: "Implement, modify, review, or refactor C# and MVC/Razor UI code in an ABP Framework solution using its DDD, modular, application-service, persistence, testing, UI, bundling/minification, LeptonXLite theme, and infrastructure conventions. Use for modules, entities, aggregates, repositories, DTOs, Mapperly mappers, application services, Admin/Public or integration surfaces, EF Core, permissions, validation, tenancy, data filters, auditing, localization, UOW, events, caching, settings, features, background execution, HTTP APIs, client proxies, Razor Pages/MVC UI, client scripts, LeptonXLite layout/styling, SignalR, concurrency, or ABP tests; not for plain ASP.NET Core projects that do not use ABP."
metadata:
  short-description: ABP Framework development conventions
---

# ABP Framework Development

Build the requested feature within the existing solution's ABP version, module boundaries, conventions, and enabled providers. Prefer ABP services and base classes over hand-rolled equivalents, but do not add a framework abstraction where ordinary domain code is clearer.

## Repository baseline

Re-detect these facts before every change rather than assuming this section is permanently current:

- Projects target `.NET 11` (`net11.0`) and currently pin ABP packages to `11.0.1` (with `Volo.Abp.AspNetCore.Mvc.UI.Theme.LeptonXLite` `6.0.0` in `Web.Unified`) in individual `.csproj` files.
- `BambuLab.Net/abp/modules/Gsx.BambuLabPrinter` is a standard layered ABP module (`Domain.Shared`, `Domain`, `Application.Contracts`, `Application`, `EntityFrameworkCore`, `HttpApi`, `HttpApi.Client`, `Web`, `Installer`) with `Host.Shared`, `HttpApi.Host`, and `Web.Unified` hosts (backed by shared `Unified.EntityFrameworkCore` plus isolated `Unified.Migrations.Sqlite` and `Unified.Migrations.PostgreSql` migration assemblies), plus `TestBase`, `Domain.Tests`, `Application.Tests`, and `EntityFrameworkCore.Tests`.
- `Volo.Abp.Mapperly` (`Riok.Mapperly`) is the configured object mapper (`MapperBase<TSource, TDestination>` registered via `AddMapperlyObjectMapper<TModule>()`). Do not introduce AutoMapper or a second mapping path.
- `Web.Unified` supports both **SQLite** (`Volo.Abp.EntityFrameworkCore.Sqlite` + WAL mode) and **PostgreSQL** (`Volo.Abp.EntityFrameworkCore.PostgreSql`) switched dynamically by `Gsx.BambuLabPrinter.Setup` (`BambuLabPrinterSetupOptions.MapMigrationsAssembly(...)`); `HttpApi.Host` uses SQLite, and EF Core integration tests use SQLite in-memory (`AbpUnitTestSqliteConnection`). Keep module mappings and queries provider-agnostic and generate migrations for all active migration assemblies whenever schemas change.
- HTTP APIs use explicit thin controllers with stable `[Area]`, `[RemoteService(Name = ...)]`, and `[Route]` attributes. The Web module uses ASP.NET Core MVC / Razor Pages (`AbpPageModel`, embedded VFS, `IMenuContributor`, `AuthorizePage`), and `HttpApi.Client` uses dynamic HTTP client proxies.
- The module already uses `IMultiTenant`, `ConcurrencyStamp`, `IStringEncryptionService` for secrets at rest, user-ownership isolation with `ManageAll` permission penetration (preserving owner metadata such as per-rule `CultureName` during admin edits), typed distributed caching, `IDistributedEventBus` ETOs with per-rule `CultureHelper.Use(...)` background localization, `IAbpDistributedLock`, `AsyncPeriodicBackgroundWorkerBase`, and custom `ConventionalRegistrarBase`. Reuse those local patterns before inventing alternatives.

## Before changing code

1. Identify the exact ABP package version, target module and host, database provider, mapper, API style, UI stack, and existing test base. Treat local code as the source of truth where it intentionally specializes ABP defaults.
2. Trace the use case through `.Domain.Shared`, `.Domain`, `.Application.Contracts`, `.Application`, provider (`.EntityFrameworkCore`), `.HttpApi`, `.HttpApi.Client`, `.Web`/UI, host composition, and tests. Include `.Common.*`, `.Admin.*`, and `.Public.*` if the target module splits surfaces.
3. Confirm aggregate ownership, tenant/host scope, permission and resource-ownership rules, setting/feature dependencies, audit/soft-delete/encryption behavior, concurrency contract, transaction boundary, and external side effects.
4. Search for an existing aggregate behavior, repository query, mapper, error code, permission, cache key, lock, worker, or test fixture before adding one.
5. Read every relevant reference below. Verify exact APIs against the installed package or matching official source tag; never infer an overload from another ABP major/minor version, and do not reintroduce retired ABP 5.x patterns (IdentityServer4, AutoMapper, `Startup.cs`, `UseStaticFiles()`, Tye) into an ABP 10.x solution.

## Architecture and dependencies

ABP's DDD model separates presentation, application, domain, and infrastructure. Keep business invariants in Domain; application services coordinate one use case; infrastructure implements persistence and external technical concerns.

- `.Domain.Shared`: constants, enums, error codes, localization resources, and serialization-safe event/shared contracts that must be referenced without depending on Domain. Keep permission definitions in the owning `Application.Contracts` unless the repository deliberately places constants in `Domain.Shared`.
- `.Domain`: aggregates, entities, value objects, domain services, specifications, repository interfaces, and domain events. Must not depend on Application, HttpApi, UI, or EF Core.
- `.Application.Contracts`: DTOs, application-service interfaces, permissions, and remotely exposed contracts. Never expose entities.
- `.Application`: application-service implementations, use-case authorization, Mapperly/explicit mapping, and orchestration.
- `.HttpApi`: thin transport adapters delegating to `Application.Contracts` interfaces. Never inject repositories or domain services into controllers.
- `.HttpApi.Client`: dynamic or static C# API client proxies over `Application.Contracts`.
- `.EntityFrameworkCore`: `DbContext`, mappings, custom repositories, data filters, migrations, and provider-specific queries. Do not leak EF types or `IQueryable` into Domain/Application contracts.
- `.Web` (or other UI layer): Razor Pages/views, menus, bundles, and client scripts calling `Application.Contracts`.
- Host projects compose modules, select providers, configure auth/middleware, and own migrations. Reusable business modules must not depend on a host.

Project references and `[DependsOn]` declarations must express the exact same direct dependency graph. Never compensate for a wrong graph with `AdditionalAssembly`, scan unrelated assemblies, or create cycles. Across business modules, use a public application contract or `[IntegrationService]` for synchronous boundaries, a distributed ETO for asynchronous coupling, or an ID reference instead of another module's entity, repository, or `DbContext`.

## Core ABP conventions

- Use `Clock`/`IClock` for current time and `GuidGenerator`/`IGuidGenerator` for new GUID identities. Avoid `DateTime.Now`, `DateTime.UtcNow`, and `Guid.NewGuid()` in domain/application logic unless a documented low-level exception requires it.
- Prefer ABP conventional DI (`ApplicationService`, `DomainService`, `ITransientDependency`, `IScopedDependency`, `ISingletonDependency`, `[Dependency]`, `[ExposeServices]`, `[ExposeKeyedService]`). Register explicitly when selecting/replacing implementations, configuring options, or using custom `ConventionalRegistrarBase`.
- Reuse base-class services (`CurrentUser`, `CurrentTenant`, `Clock`, `GuidGenerator`, `AuthorizationService`, `FeatureChecker`, `DataFilter`, `LazyServiceProvider`) instead of injecting duplicates.
- Keep async code async and propagate `CancellationToken` (or `CancellationTokenProvider.Token`) through repository, cache, lock, job, and external calls.
- Automatic validation, authorization, UOW, and method auditing rely on DI interception: always resolve services from DI and invoke through an interface or `virtual` method. Make public/protected extension points `virtual` in reusable modules.
- Use namespaced `BusinessException` codes mapped to localization resources plus `.WithData(...)` for expected domain failures. Do not leak infrastructure exceptions or flatten all errors into `UserFriendlyException`.

## Domain model

- Model each consistency boundary as an aggregate root. Keep aggregates small; split unbounded or independently changing collections into separate aggregate roots to prevent performance and concurrency hotspots.
- Enforce minimum valid state in constructors/factory methods and express mutations as domain-language methods. Make constructors `internal` when creation must go through a `DomainService` for external invariant checks; keep ORM constructors `protected`. Do not wrap trivial properties with no invariants in pointless methods.
- Reference other aggregates by ID, not navigation properties. Use value objects for identity-less types with validation/normalization rules.
- Put single-aggregate rules on the entity/root; put cross-aggregate or dependency-requiring rules in a stateless `DomainService` (`*Manager`). Domain services accept domain entities/values (not DTOs or raw IDs just to load/update) and do not call `InsertAsync`/`UpdateAsync` — leave persistence orchestration to the application service. Pass actor/tenant facts into Domain rather than coupling to `CurrentUser`.
- Default repositories cover aggregate roots. Define custom repository interfaces only for meaningful domain queries; never return `IQueryable` from custom repository or application contracts.

Read [domain models and modules](./references/domain-and-modules.md) for entity selection, aggregate sizing, domain services, repositories, specifications, module lifecycle, and events.

## Application contracts and services

- Keep service interfaces (`IApplicationService`) and DTOs in `Application.Contracts`; implementations in `Application`. Never reuse input DTOs across distinct use cases, never leave unused input properties, and never auto-map input DTOs directly onto rich aggregates.
- Validate transport shape with data annotations or `IValidatableObject` (formal input checks only — never DB/business rules). Enforce domain invariants in Domain even if DTO validation checks similar bounds.
- An application service coordinates one use case: authorize, resolve caller context, load aggregate, enforce ownership/visibility, invoke domain behavior/services, persist, and map output DTOs. Never call a sibling application service in the same module to share business logic.
- Use CRUD base services only when their default flow matches the use case; otherwise write explicit methods or override the proper hooks.
- Use the module's Mapperly mappers (`MapperBase` / `TwoWayMapperBase`) or explicit mapping. Explicitly govern `Id`, `TenantId`, audit fields, `ExtraProperties` (`[MapExtraProperties]` or `MapExtraPropertiesTo`), secrets, and `ConcurrencyStamp`.
- Keep projections, paging, and sorting deterministic and provider-compatible; allow-list client sort fields.

Read [application and cross-cutting behavior](./references/application-and-crosscutting.md) for DTO discipline, validation, authorization, Mapperly, UOW, multi-tenancy, audit logging, exceptions, and HTTP/integration exposure.

## Admin and Public application surfaces

Split a module into Admin and Public surfaces only when privileged management and audience-facing operations have materially different authorization, DTO shapes, visibility states, or deployment boundaries. Do not create empty parallel projects for symmetry (single-surface modules such as `Gsx.BambuLabPrinter` may instead use ownership isolation plus privileged permissions like `ManageAll`).

Read [Admin and Public application surfaces](./references/admin-and-public-apps.md) whenever designing or modifying split Admin/Public contracts, applications, HTTP APIs/clients, UI modules, or selective hosts.

## Concurrency is a required mutation contract

For mutable aggregate roots (`AggregateRoot` and audited variants implement `IHasConcurrencyStamp`), every update use case must:

1. Return `ConcurrencyStamp` in the read/output DTO.
2. Require it in the update/action DTO (typically via `IHasConcurrencyStamp`).
3. Load the entity and assign `entity.ConcurrencyStamp = input.ConcurrencyStamp` before domain mutations.
4. Persist inside the ambient UOW; save before mapping (`autoSave: true` or `CurrentUnitOfWork.SaveChangesAsync()`) when returning the refreshed stamp.
5. Let `AbpDbConcurrencyException` follow the configured `409` conflict path; never swallow, overwrite, or blindly retry it.

Apply the same stamp contract to deletes when stale-delete protection is required. Avoid `DeleteDirectAsync`, `ExecuteUpdateAsync`/`ExecuteDeleteAsync`, or raw SQL when per-row optimistic concurrency, soft-delete, audit, or domain events are required.

Read [concurrency and EF Core](./references/concurrency-and-efcore.md) before changing mutation flows, EF Core mappings, custom data filters, multi-DbContext setup, migrations, or seeders.

## Infrastructure, UI, clients, and testing

- **Infrastructure & hosting**: Keep UOW boundaries clean, defer irreversible side effects until commit (or use Outbox/Inbox with a real broker), distinguish options/settings/features/permissions/invariants, use `IEntityCache` or UOW-aware `IDistributedCache`, encrypt stored secrets with `IStringEncryptionService`, hold distributed locks through UOW completion, and keep background jobs/workers idempotent and cluster-aware. Read [infrastructure and hosting](./references/infrastructure-and-hosting.md).
- **UI, client proxies, and real-time**: Keep Razor Pages (`AbpPageModel`), MVC menus/bundles, dynamic/static C# HTTP client proxies, and SignalR hubs (`AbpHub`) thin and aligned with `Application.Contracts`. In `<abp-script>` JS files, never combine an early `if (!root) return;` guard with `const`/`let` and `function` declarations (`NUglify` in Production hoists `function` outside the rewritten `if (root) { ... }` block, throwing `ReferenceError`); wrap page logic in `function init(root) { ... }` instead, always render context-appropriate localized empty states and `try/catch` error fallbacks, and keep LeptonXLite 6.0 mobile layout overrides (`bottom: 0` on `.lpx-footbar-container`) in the host's `LeptonXLiteThemeBundles.Styles.Global`. Read [UI, client proxies, and real-time](./references/ui-clients-and-realtime.md).
- **Testing**: Write pure unit tests for domain invariants/events and `AbpIntegratedTest<TStartupModule>` tests with SQLite (`AbpUnitTestSqliteConnection`) for proxied validation, authorization/ownership, tenancy/filters, two-writer `ConcurrencyStamp` conflicts, and EF Core mappings. Always wrap direct repository/LINQ test calls in `WithUnitOfWorkAsync`. Read [testing ABP modules](./references/testing.md).

## Version and source discipline

Architectural principles are stable, but package names, overloads, mapping integration, static asset APIs, and provider helpers vary by version:

- **Current repository baseline**: `.NET 11` + **ABP `11.0.1`** — verify exact APIs against [ABP 11.0 docs](https://abp.io/docs/11.0/) and [`abpframework/abp` tag `11.0.1`](https://github.com/abpframework/abp/tree/11.0.1) (including [official ABP skills](https://github.com/abpframework/abp/tree/11.0.1/.claude/skills)).
- **ABP `11.0` capabilities**: includes `IQueryProjector<TEntity, TDto>`, `IAsyncEnumerable<T>` interceptor/client-proxy streaming, and `Volo.Abp.Http.FluentValidation`.
- If package versions change, update the baseline here and check the matching ABP migration guide (`https://abp.io/docs/latest/release-info/migration-guides`).

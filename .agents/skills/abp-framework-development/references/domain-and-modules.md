# Domain model, repositories, modules, and events

Read this file when designing an aggregate, adding a repository, specification, or domain service, configuring module lifecycle/dependencies, or choosing an event boundary.

## Entity and aggregate selection

Choose the least broad ABP base type that supplies the required behavior:

| Type | Use |
|---|---|
| `Entity<TKey>` | Child entity or standalone entity identity without aggregate-root semantics |
| `BasicAggregateRoot<TKey>` | Aggregate root that intentionally does not need extra properties or a concurrency stamp |
| `AggregateRoot<TKey>` | Aggregate root with `IHasExtraProperties` and `IHasConcurrencyStamp` |
| Audited aggregate-root variants | Add only the creation, modification, or deletion audit fields (`CreationAudited*`, `Audited*`, `FullAudited*`) the use case needs |

ABP 10.6's `AggregateRoot<TKey>` initializes `ConcurrencyStamp` and `ExtraProperties`; do not reimplement them.

### Constructors, encapsulation, and aggregate sizing

- **Minimum valid state**: Constructors and factory methods must establish a valid aggregate and accept the ID generated outside the entity (`GuidGenerator.Create()`). Keep the parameterless ORM constructor `protected`.
- **Internal constructors for external invariants**: When creating an aggregate requires an external check (such as tenant-scoped uniqueness via a repository), make the primary constructor `internal` and create instances through a `DomainService` (`*Manager`). That prevents application services from bypassing the check.
- **Pragmatic encapsulation**: Prefer `private`/`protected` setters and domain-language methods (`Publish`, `Revoke`, `AddNotificationRule`, `ChangeConnection`) whenever mutation carries an invariant or side effect. Do not wrap simple properties with no business rules in ceremonial setter methods or domain services.
- **Expose child collections read-only**: Keep child collections encapsulated behind root methods that preserve uniqueness, counts, totals, and lifecycle transitions.
- **Keep aggregates small**: Aggregates are loaded and saved as consistency units. Keep sub-collections bounded (ideally dozens, rarely above ~100–150 items). Model unbounded or independently growing sets (e.g., registrations, audit trails, print job logs, telemetry history) as separate aggregate roots referencing the parent by ID to avoid memory pressure and optimistic-concurrency contention.
- **Reference other aggregates by ID**: Never add navigation properties across aggregate boundaries just to simplify a join query; join by ID in a repository/application query instead.
- **Value objects**: Derive from `ValueObject` when equality is value-based and the type owns normalization/validation rules. Keep value objects immutable and persistence-neutral; configure EF Core owned/complex mappings in `.EntityFrameworkCore`.

## Domain services

Place a stateless `DomainService` (commonly named `*Manager`) in Domain when a business rule spans multiple aggregates or requires a domain-facing dependency (repository, `IClock`, `IGuidGenerator`, capability/policy abstraction).

- **Entity vs DomainService**: If a rule only needs the aggregate's own state, put it on the entity/root.
- **Domain language & types**: Accept and return domain entities and values, never DTOs.
- **No hidden persistence**: Factory methods on a domain service (e.g., `CreateAsync(...)`) must construct and return the valid entity — **do not** call `InsertAsync` inside them. Similarly, mutating domain-service methods should accept loaded entity instances (not raw IDs) and **must not** call `UpdateAsync`. Leave persistence calls to the application service so one use case does not trigger redundant database reads or premature writes.
- **No UI/auth coupling**: Pass actor ID, tenant ID, or capability facts from Application rather than making domain rules depend on `CurrentUser` or HTTP context.
- Reuse `GuidGenerator` and `Clock` exposed by `DomainService`; avoid `Guid.NewGuid()` and `DateTime.UtcNow`.

## Repositories, loading strategies, and specifications

Define a custom repository interface in Domain only for meaningful domain queries or persistence operations. Keep interfaces provider-neutral: no EF Core types, `IQueryable`, tracking APIs, or provider exceptions.

### Repository usage and registration

- One repository per aggregate root; mutate child entities through their root.
- Generic `IRepository<TEntity, TKey>` is sufficient for standard aggregate CRUD. Reusable modules targeting non-LINQ stores may depend on `IBasicRepository<TEntity, TKey>`.
- ABP exposes `GetQueryableAsync()` on `IRepository`; using it inside an application-service UOW is supported for ordinary queries when executed asynchronously via `AsyncExecuter`. Never return `IQueryable` from a custom repository or application contract.
- **Custom repository override pitfall**: If a custom repository overrides base `EfCoreRepository` methods (such as `WithDetailsAsync`), register it with `options.AddRepository<TEntity, TCustomRepository>()` inside `AddAbpDbContext`. Otherwise consumers injecting generic `IRepository<TEntity, TKey>` bypass the override.
- `AddDefaultRepositories()` creates default repositories for aggregate roots only. Use `includeAllEntities: true` only for deliberate compatibility needs, never to mutate child entities directly. In `Gsx.BambuLabPrinter.EntityFrameworkCore`, aggregate repositories are registered explicitly via `options.AddRepository<...>()`.
- Accept `CancellationToken cancellationToken = default` on custom async repository methods and forward `GetCancellationToken(cancellationToken)` in EF Core implementations.

### Loading related data

- **Eager loading (preferred for aggregate details)**:
  - `WithDetailsAsync(x => x.Children)` only supports top-level property selectors (no `ThenInclude`).
  - For nested `Include`/`ThenInclude` graphs, configure `AbpEntityOptions.DefaultWithDetailsFunc` inside `AddAbpDbContext` (as `Gsx.BambuLabPrinter` does for `Device.NotificationRules`) or override `WithDetailsAsync()` in a custom repository.
  - Preserve ABP's `includeDetails` convention: single-entity reads (`GetAsync`, `FindAsync`) default to `includeDetails: true`; list reads (`GetListAsync`) default to `includeDetails: false`.
- **Explicit loading**: Use `EnsureCollectionLoadedAsync(entity, x => x.Children)` or `EnsurePropertyLoadedAsync(entity, x => x.Ref)` when details are only needed conditionally. Both are idempotent and avoid loading unused graphs on every fetch.
- **Lazy loading**: Avoid EF Core lazy-loading proxies. They issue synchronous blocking DB calls, hide N+1 queries, and fail unpredictably once a UOW/DbContext closes.

### Specifications

Use `Specification<TEntity>` when a domain predicate is reused across queries/invariants and translates cleanly to the database provider (do not hide one-off UI search filters behind specifications).

- **Composite specification pitfall**: `Specification<T>` defines an implicit conversion to `Expression<Func<T, bool>>`, but composing specifications with `.And(...)`, `.Or(...)`, or `.Not()` returns `ISpecification<T>`. C# does not permit implicit user-defined conversions from interfaces, so call `.ToExpression()` explicitly when passing a composed specification to LINQ (`Where(spec.ToExpression())`).

## Modules, lifecycle, and dependency direction

Each module class declares direct runtime dependencies with `[DependsOn]`, matching the project reference graph. Never rely on transitive references as if they were direct.

### Module lifecycle (`AbpModule`)

ABP executes lifecycle methods in dependency order (leaf dependencies first during startup, reverse order on shutdown). Prefer the `*Async` overloads when performing async work:

1. `PreConfigureServices` / `PreConfigureServicesAsync` — run before `ConfigureServices`; use `PreConfigure<TOptions>`, `AddConventionalRegistrar(...)`, `IMvcBuilder.AddApplicationPartIfNotExists(...)`, and provider switches.
2. `ConfigureServices` / `ConfigureServicesAsync` — register services, mappers, options, VFS, localization, repositories, and contributors.
3. `PostConfigureServices` / `PostConfigureServicesAsync` — inspect or adjust registrations made by other modules.
4. `OnPreApplicationInitialization` / `OnPreApplicationInitializationAsync`
5. `OnApplicationInitialization` / `OnApplicationInitializationAsync` — host configures ASP.NET Core middleware pipeline; reusable modules register background workers (`await context.AddBackgroundWorkerAsync<TWorker>()`).
6. `OnPostApplicationInitialization` / `OnPostApplicationInitializationAsync`
7. `OnApplicationShutdown` / `OnApplicationShutdownAsync` — gracefully dispose long-lived runtime connections or sessions (e.g., disconnecting MQTT/SDK sessions).

Set `SkipAutoServiceRegistration = true` only when a module intentionally disables conventional DI scanning for its assembly. `AdditionalAssembly` is an escape hatch when multiple assemblies intentionally form one module; prefer giving each assembly its own `AbpModule` and `[DependsOn]`.

### Layer direction and cross-module boundaries

- `Domain.Shared` → no dependency on `Domain`.
- `Domain` → `Domain.Shared` and domain-level abstractions only.
- `Application.Contracts` → `Domain.Shared` (never `Domain`).
- `Application` → `Application.Contracts` + `Domain`.
- `HttpApi` → `Application.Contracts` (never concrete `Application`).
- `HttpApi.Client` → `Application.Contracts`.
- `EntityFrameworkCore` → `Domain`.
- `Web` → `Application.Contracts` (and `HttpApi` if self-hosted in-process; hosts may alternatively supply `HttpApi.Client`).
- Hosts compose application, HTTP API, provider, auth, and UI modules. Reusable modules must never call host middleware APIs or depend on a host.

When one business module needs another, choose the lowest-coupling integration that fits:

1. **ID reference or narrow domain-facing abstraction** (e.g., `IExternalUserLookupServiceProvider`) when only identity or capability lookup is needed.
2. **Distributed event ETO** (`IDistributedEventBus`) for asynchronous eventual consistency or future microservice extraction.
3. **Public `Application.Contracts` or `[IntegrationService]`** for synchronous cross-module calls when runtime coupling is intentional.
4. Never reach into another module's entity, repository, `DbContext`, or internal application service. Keep dependencies strictly acyclic.

Module isolation ranges from tightly coupled feature modules (sharing one host DB via `[ReplaceDbContext]`), to bounded-context modules (own schema or separate DB with `[ConnectionStringName]`), to reusable/generic modules and dynamic plugins (`PlugInSources`). Match the isolation level to actual deployment and ownership boundaries rather than over-splitting prematurely.

## Domain and integration events

An aggregate registers events via `AddLocalEvent(...)` and `AddDistributedEvent(...)` (from `BasicAggregateRoot`). `AbpDbContext` collects and publishes them during `SaveChanges` / UOW completion.

- **Local events (`ILocalEventBus`)**: In-process handlers that participate in the current UOW by default. Use for same-bounded-context side effects. Built-in entity events (`EntityCreatedEventData<T>`, `EntityUpdatedEventData<T>`, `EntityDeletedEventData<T>`, `EntityChangedEventData<T>`) are published automatically for tracked changes.
- **Distributed events (`IDistributedEventBus`)**: Cross-module or cross-service integration using serialization-safe ETOs annotated with stable `[EventName("...")]`. Never put entities, proxies, or DI services in an ETO.
  - Built-in automatic entity ETOs (`EntityCreatedEto<T>`, `EntityUpdatedEto<T>`, `EntityDeletedEto<T>`) are opt-in via `AbpDistributedEntityEventOptions.AutoEventSelectors` (prefer explicit domain/integration ETOs over broadcasting raw entity changes unless consumers truly need full entity sync).
  - ABP's default `LocalDistributedEventBus` runs in-process inside the publisher's UOW; always test real broker semantics separately.
  - Events published inside a UOW defer until UOW completion by default (`onUnitOfWorkComplete: true`). Keep this default so rolled-back transactions do not emit ghost events.
  - Configure Transactional Outbox/Inbox in the host when DB state and broker delivery must be durable; always make handlers idempotent and tolerant of retries/duplicates.
  - Never execute irreversible external side effects (sending notifications, charging cards, remote device commands) directly inside an aggregate method — record intent as an event or orchestrate post-commit.

## Official ABP 10.6 sources

- Docs: [DDD](https://abp.io/docs/10.6/framework/architecture/domain-driven-design), [entities](https://abp.io/docs/10.6/framework/architecture/domain-driven-design/entities), [repositories](https://abp.io/docs/10.6/framework/architecture/domain-driven-design/repositories), [domain services](https://abp.io/docs/10.6/framework/architecture/domain-driven-design/domain-services), [specifications](https://abp.io/docs/10.6/framework/architecture/domain-driven-design/specifications), [modularity](https://abp.io/docs/10.6/framework/architecture/modularity/basics), [event bus](https://abp.io/docs/10.6/framework/infrastructure/event-bus).
- Source: [`AggregateRoot<TKey>`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Ddd.Domain/Volo/Abp/Domain/Entities/AggregateRoot.cs), [`AbpModule`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Core/Volo/Abp/Modularity/AbpModule.cs), [`AbpDbContext`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.EntityFrameworkCore/Volo/Abp/EntityFrameworkCore/AbpDbContext.cs).

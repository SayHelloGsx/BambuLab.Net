# Concurrency, EF Core, data filters, and migrations

Read this file before implementing an update/delete contract, bulk mutation, EF Core mapping, custom data filter, repository, multi-DbContext integration, migration, or data seeder.

## Why the concurrency assignment is required

`AggregateRoot<TKey>` implements `IHasConcurrencyStamp`. In ABP 10.6:

1. `ConfigureByConvention()` maps `ConcurrencyStamp` as an EF Core concurrency token.
2. Before saving a modified/deleted entity, `AbpDbContext.UpdateConcurrencyStamp` copies the entity's current `ConcurrencyStamp` into EF Core's `OriginalValue`.
3. ABP generates a new stamp for the outgoing write.
4. EF Core appends `WHERE ConcurrencyStamp = @originalStamp`; a zero-row affected result raises `DbUpdateConcurrencyException`, which ABP wraps as `AbpDbConcurrencyException` (HTTP `409 Conflict`).

Therefore, the client-supplied stamp **must** be assigned to the loaded entity before saving. Comparing stamps on a detached DTO or generating a new stamp in application code does not replace EF Core's atomic concurrency token check.

## Required mutation contract

```csharp
public class UpdateOrderDto : IHasConcurrencyStamp
{
    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;
}

public virtual async Task<OrderDto> UpdateAsync(Guid id, UpdateOrderDto input)
{
    var order = await _orderRepository.GetAsync(id);

    order.ConcurrencyStamp = input.ConcurrencyStamp;
    order.ChangeShippingAddress(input.ShippingAddress);

    await _orderRepository.UpdateAsync(order, autoSave: true);
    return ObjectMapper.Map<Order, OrderDto>(order);
}
```

- Return `ConcurrencyStamp` in every read/output DTO used to initiate a subsequent mutation.
- Require it in update and state-changing action DTOs (typically via `IHasConcurrencyStamp` or a dedicated `ConcurrencyStampInputDto`).
- Assign `entity.ConcurrencyStamp = input.ConcurrencyStamp` explicitly before domain mutations and persistence.
- Save before mapping (`autoSave: true` or `CurrentUnitOfWork.SaveChangesAsync()`) whenever the response must return the newly generated stamp. Remember that saving flushes the current UOW without committing the ambient transaction.
- For stale-delete protection, accept a version/stamp input, assign it to the loaded entity, and delete that entity.
- Never regenerate the input stamp, silently overwrite it with the database value, swallow `AbpDbConcurrencyException`, or retry conflicts blindly.
- Preserve `409 Conflict` semantics even if a module customizes concurrency error formatting.

## Bulk operations, direct delete, and hard delete

- **`DeleteDirectAsync(predicate)`**: Executes EF Core's `ExecuteDeleteAsync` directly against the database without loading entities. It **bypasses** EF Core change tracking, `ISoftDelete`, entity audit logging, `ConcurrencyStamp` checks, and local/distributed entity events. Use it only for high-volume operational cleanup where those behaviors are explicitly not wanted — and verify multi-tenancy filter translation.
- **`ExecuteUpdateAsync` / `ExecuteDeleteAsync` / raw SQL**: Same caveat — never use where per-row optimistic concurrency, soft-delete, audit history, or domain events are required unless you explicitly include checked version predicates and assert affected rows.
- **`HardDeleteAsync(...)`**: Physically deletes entities implementing `ISoftDelete` while still participating in the repository/UOW pipeline. Use only under an explicit data-retention or purge policy.

## EF Core entity mapping

Keep all EF Core mappings, `DbContext` types, migrations, and custom EF repositories in `.EntityFrameworkCore`. Call `ConfigureByConvention()` once before custom configuration on every mapped ABP entity:

```csharp
builder.Entity<Order>(b =>
{
    b.ToTable(ModuleDbProperties.DbTablePrefix + "Orders", ModuleDbProperties.DbSchema);
    b.ConfigureByConvention();

    b.Property(x => x.Number).IsRequired().HasMaxLength(OrderConsts.MaxNumberLength);
    b.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
});
```

- `ConfigureByConvention()` configures `ConcurrencyStamp`, `ExtraProperties` (JSON column), audit properties, `IsDeleted`, and `TenantId`. Do not add a competing row-version concurrency token unless the design deliberately replaces the string stamp and is covered by integration tests.
- Map table names/schemas through the module's `*DbProperties`.
- Configure string max lengths (reusing `Domain.Shared` `*Consts`), required constraints, owned/complex value objects, cascade/restrict delete behavior, unique constraints, and indexes explicitly.
- Include `TenantId` (and soft-delete filter predicates where unique-among-active semantics apply) in unique indexes on multi-tenant entities.
- Map parent-child relationships within an aggregate (`HasMany`/`WithOne`); use ID-only scalar properties between separate aggregates.
- **Object / Module Entity Extensions**: By default, `ExtraProperties` persist in a single JSON column. When an extended property on a pre-built module entity needs SQL indexing or LINQ filtering, map it to a real column via `ObjectExtensionManager.Instance.MapEfCoreProperty(...)` in the host/EF Core extension mappings class and create a migration.
- **Multi-provider hosts & portability**: `Web.Unified` supports both SQLite (`Volo.Abp.EntityFrameworkCore.Sqlite` with WAL mode) and PostgreSQL (`Volo.Abp.EntityFrameworkCore.PostgreSql`) via shared `Gsx.BambuLabPrinter.Unified.EntityFrameworkCore` (`UnifiedDbContext`) and isolated `MigrationsAssembly` projects (`Gsx.BambuLabPrinter.Unified.Migrations.Sqlite` and `Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql`); `HttpApi.Host` and EF Core tests use SQLite. Keep reusable module mappings, indexes, `DateTime` handling, and LINQ queries provider-agnostic (no provider-specific column types or raw SQL).

## DbContext, repositories, and tracking

- Register the module `DbContext` with `context.Services.AddAbpDbContext<TDbContext>(...)`.
- Prefer `AddDefaultRepositories()` (aggregate roots only) or explicit `options.AddRepository<TEntity, TRepository>()` registrations. Use `includeAllEntities: true` only for deliberate compatibility needs.
- **Current repo pattern**: `BambuLabPrinterEntityFrameworkCoreModule` explicitly registers aggregate-root repositories (`BambuLabAccount`, `Device`, `BambuLabPrinterUser`) with `options.AddRepository<...>()` and configures `options.Entity<Device>(o => o.DefaultWithDetailsFunc = query => query.Include(x => x.NotificationRules))`.
- Inside custom EF repositories, use `GetDbSetAsync()`, `GetQueryableAsync()`, `WithDetailsAsync()`, and `GetCancellationToken(cancellationToken)`.
- **No-tracking read queries**: Use `using (repository.DisableTracking())` or `.AsNoTracking()` strictly for read-only projections/queries whose results will never be mutated. Always load tracked aggregates for commands.
- Allow-list dynamic sorting fields and append a deterministic tie-breaker (such as `Id`) for stable paging.

## Custom global data filters

To add a toggleable ABP data filter (e.g., `IIsActive`) on top of `ISoftDelete` and `IMultiTenant`:

1. Define the marker interface in `.Domain` (or `.Domain.Shared`).
2. Override `ShouldFilterEntity<TEntity>(IMutableEntityType)` and `CreateFilterExpression<TEntity>()` in `AbpDbContext`:

```csharp
protected virtual bool IsActiveFilterEnabled => DataFilter?.IsEnabled<IIsActive>() ?? true;

protected override bool ShouldFilterEntity<TEntity>(IMutableEntityType entityType)
    => typeof(IIsActive).IsAssignableFrom(typeof(TEntity)) || base.ShouldFilterEntity<TEntity>(entityType);

protected override Expression<Func<TEntity, bool>> CreateFilterExpression<TEntity>()
{
    var expression = base.CreateFilterExpression<TEntity>();

    if (typeof(IIsActive).IsAssignableFrom(typeof(TEntity)))
    {
        Expression<Func<TEntity, bool>> activeFilter =
            e => !IsActiveFilterEnabled || EF.Property<bool>(e, nameof(IIsActive.IsActive));

        expression = expression == null
            ? activeFilter
            : QueryFilterExpressionHelper.CombineExpressions(expression, activeFilter);
    }

    return expression;
}
```

- Always call `base.CreateFilterExpression<TEntity>()` and merge with `QueryFilterExpressionHelper.CombineExpressions(...)` so built-in `ISoftDelete` and `IMultiTenant` filters remain intact.
- Remember that EF Core global query filters **do not** apply to raw SQL (`FromSqlRaw`), stored procedures, or `IgnoreQueryFilters()`.

## Single-DB vs separate-DB module integration

- **Merged single database (most modular monoliths)**: Expose `I<Module>DbContext` (`[ConnectionStringName]`) in the module. In the host's unified `DbContext`, implement `I<Module>DbContext`, decorate with `[ReplaceDbContext(typeof(I<Module>DbContext))]`, and call `builder.Configure<Module>()` inside `OnModelCreating`. This enables single-transaction commits across modules and a unified migration history.
- **Separate database per module**: Keep a dedicated `DbContext` with `[ConnectionStringName("ModuleName")]`, configure its provider via `AbpDbContextOptions.Configure<TModuleDbContext>(...)`, generate migrations targeting `--context` and `--output-dir`, and register a module `IDbSchemaMigrator`.

## Migrations and data seeding

- Locate every host migration project and design-time `IDesignTimeDbContextFactory` before running `dotnet ef migrations add`. In `Gsx.BambuLabPrinter`, whenever any entity mapped in `UnifiedDbContext` changes, generate migrations in **both** `host/Gsx.BambuLabPrinter.Unified.Migrations.Sqlite` (using a `*Sqlite` name suffix by convention) and `host/Gsx.BambuLabPrinter.Unified.Migrations.PostgreSql`, plus `host/Gsx.BambuLabPrinter.HttpApi.Host` for the standalone SQLite API host. Never mix multiple providers' migrations into the same `DbContext` + assembly, and detect provider migration compatibility via `IMigrationsAssembly.ModelSnapshot` `_Abp_DatabaseProvider` (`EfCoreDatabaseProvider`) rather than migration name substrings alone.
- Inspect every generated migration operation (indexes, nullability, column types, default values, destructive drops). Never rewrite migrations already applied to shared environments.
- **Production migration safety**: Avoid running EF Core schema migrations automatically inside multi-instance web/API host startup in production (avoids DDL privileges in runtime accounts and concurrent startup migration races). Prefer a dedicated `DbMigrator` console/job that applies schema migrations across host and tenant databases and runs `IDataSeeder`.
- **Idempotent seeding (`IDataSeedContributor`)**: Always check existence before inserting, use deterministic IDs only when cross-referenced, honor `DataSeedContext.TenantId` via `CurrentTenant.Change(context.TenantId)`, and never assume a database is empty solely from an unrelated table count.

See [testing ABP modules](./testing.md) for the complete EF Core, SQLite, concurrency, and filter test workflow.

## Official ABP 10.6 sources

- Docs: [concurrency](https://abp.io/docs/10.6/framework/infrastructure/concurrency-check), [EF Core](https://abp.io/docs/10.6/framework/data/entity-framework-core), [EF Core best practices](https://abp.io/docs/10.6/framework/architecture/best-practices/entity-framework-core-integration), [data filtering](https://abp.io/docs/10.6/framework/infrastructure/data-filtering), [object extensions](https://abp.io/docs/10.6/framework/architecture/modularity/extending/customizing-application-modules-extending-entities), [data seeding](https://abp.io/docs/10.6/framework/infrastructure/data-seeding).
- Source: [`AggregateRoot<TKey>`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Ddd.Domain/Volo/Abp/Domain/Entities/AggregateRoot.cs), [`AbpEntityTypeBuilderExtensions`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.EntityFrameworkCore/Volo/Abp/EntityFrameworkCore/Modeling/AbpEntityTypeBuilderExtensions.cs), [`AbpDbContext`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.EntityFrameworkCore/Volo/Abp/EntityFrameworkCore/AbpDbContext.cs), [`EfCoreRepository`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.EntityFrameworkCore/Volo/Abp/Domain/Repositories/EntityFrameworkCore/EfCoreRepository.cs).

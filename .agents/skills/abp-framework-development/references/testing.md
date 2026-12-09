# Testing ABP modules and applications

Read this file before adding or modifying unit tests, ABP integrated tests, EF Core SQLite tests, test modules, test seeders, or concurrency/authorization/tenancy tests.

## Testing pyramid and ABP test project layout

ABP module solutions mirror the layered architecture so provider-neutral domain and application tests run automatically against real persistence providers:

- **`*.TestBase`**: `AbpIntegratedTest<TStartupModule>` base class (with `UseAutofac()` and `WithUnitOfWorkAsync` helpers), `TestBaseModule` (triggers `IDataSeeder.SeedAsync()`), fake principal/permission test doubles, and deterministic `*TestData` constants.
- **`*.Domain.Tests`**: Pure unit tests for entities/value objects/domain events plus abstract domain integration tests (`DomainTestBase<TStartupModule>`).
- **`*.Application.Tests`**: Abstract application-service tests (`ApplicationTestBase<TStartupModule>`) testing validation, authorization, ownership isolation, mapping, tenancy, events, and optimistic concurrency through proxied interfaces.
- **`*.EntityFrameworkCore.Tests`**: Concrete EF Core SQLite test module (`*EntityFrameworkCoreTestModule`) plus concrete test subclasses that inherit the abstract Domain/Application test suites and add EF-specific mapping, query, filter, and concurrency tests.

Prefer ABP integrated tests backed by real DI and SQLite over mocking internal repositories. Mock only true external boundaries (third-party SDKs, HTTP APIs, email senders, hardware/MQTT clients, message brokers).

## Pure unit tests vs `AbpIntegratedTest`

### Pure unit tests (no ABP DI container)

Use fast, container-free xUnit tests for:
- Aggregate constructors, factory invariants, state-transition rejections, and child-entity rules.
- Value object normalization and equality.
- Domain event recording directly on aggregates via `entity.GetLocalEvents()` and `entity.GetDistributedEvents()`.
- Use `SimpleGuidGenerator.Instance.Create()` or explicit `Guid` values when instantiating entities outside DI.

### ABP integrated tests (`AbpIntegratedTest<TStartupModule>`)

Inherit from the module's `*TestBase<TStartupModule>` (which extends `AbpIntegratedTest<TStartupModule>`) whenever testing:
- Application-service interception (automatic DTO validation, `[Authorize]` / permission checks, UOW, mapping).
- Domain services collaborating with repositories.
- EF Core entity configurations, `ConfigureByConvention()`, `ConcurrencyStamp`, soft delete, multi-tenancy, and custom data filters.

Always resolve application services from DI via `GetRequiredService<IMyAppService>()` — never `new MyAppService(...)` — or validation, authorization, and UOW interceptors will be bypassed.

## Critical UOW gotcha in tests

Application-service calls automatically start and complete their own UOW via `UnitOfWorkInterceptor`. However, calling repository LINQ methods (`GetQueryableAsync()`, `WithDetailsAsync()`, `FirstOrDefaultAsync`, navigation access, or direct `DbContext` queries) **directly inside a test method** runs outside any UOW and fails with disposed-context or missing-UOW errors.

Always wrap direct repository or `DbContext` assertions/setup in `WithUnitOfWorkAsync(...)`:

```csharp
await WithUnitOfWorkAsync(async () =>
{
    var persisted = await _accountRepository.GetAsync(accountId);
    persisted.EncryptedPassword.ShouldNotBe("raw-secret");
});
```

Inside `TestBase`, `WithUnitOfWorkAsync` creates a fresh DI scope, opens `IUnitOfWorkManager.Begin(options)`, executes the delegate, and calls `await uow.CompleteAsync()`.

## SQLite in-memory EF Core test module (ABP 10.6)

Prefer SQLite in-memory over EF Core's `UseInMemoryDatabase`: SQLite enforces real relational constraints (primary keys, foreign keys, unique indexes, NOT NULL, `ConcurrencyStamp` predicates), whereas EF InMemory silently ignores them.

In ABP 10.6 (the pattern in `BambuLabPrinterEntityFrameworkCoreTestModule`):

```csharp
public override void ConfigureServices(ServiceConfigurationContext context)
{
    context.Services.AddAlwaysDisableUnitOfWorkTransaction();

    var sqliteConnection = CreateDatabaseAndGetConnection();
    Configure<AbpDbContextOptions>(options =>
    {
        options.Configure(ctx => ctx.DbContextOptions.UseSqlite(sqliteConnection));
    });
}

private static SqliteConnection CreateDatabaseAndGetConnection()
{
    var connection = new AbpUnitTestSqliteConnection("Data Source=:memory:");
    connection.Open();

    new MyDbContext(
        new DbContextOptionsBuilder<MyDbContext>().UseSqlite(connection).Options
    ).GetService<IRelationalDatabaseCreator>().CreateTables();

    return connection;
}
```

- **`AbpUnitTestSqliteConnection`**: Keeps the in-memory SQLite database alive safely across multiple UOW scopes during a test run.
- **`AddAlwaysDisableUnitOfWorkTransaction()`**: Avoids SQLite in-memory nested/ambient transaction limitations in standard test suites. Because transactions are disabled in that setup, do **not** rely on SQLite tests to verify explicit transaction rollback behavior or PostgreSQL-specific SQL/index/locking semantics — test those against PostgreSQL when a feature depends on them.

## Replacing services, identity, tenants, and workers in tests

- **Test-specific mocks (`AfterAddApplication`)**: Override `AfterAddApplication(IServiceCollection services)` inside an `AbpIntegratedTest` class to replace an external dependency with a fake or NSubstitute mock for that test class only:

```csharp
protected override void AfterAddApplication(IServiceCollection services)
{
    services.AddSingleton(_fakeCloudClient);
}
```

- **Module-wide fakes**: Replace external clients or email senders in `*ApplicationTestModule.ConfigureServices` via `context.Services.Replace(...)` (and disable automatic background workers via options, e.g., `options.EnableBackgroundWorker = false`, so periodic timers never race with tests).
- **Caller identity and permissions**: Switch caller identity per test with `using (_principalAccessor.Change(principal))` (see `Gsx.BambuLabPrinter.TestBase`'s `FakeCurrentPrincipalAccessor` and `ClaimAwareTestPermissionChecker`) rather than bypassing authorization globally when testing permission or ownership enforcement.
- **Multi-tenancy switching**: Wrap tenant-scoped setup and assertions in `using (_currentTenant.Change(tenantId))` to test host vs tenant A vs tenant B isolation.
- **Test data seeding**: Use idempotent `IDataSeedContributor` classes with deterministic `*TestData` IDs invoked by `IDataSeeder.SeedAsync()` during test module initialization. Avoid static mutable fields shared across xUnit test classes running in parallel.

## Mandatory test checklist

- **Domain invariants**: Constructors and behavior methods reject invalid inputs/transitions, preserve child-entity invariants, and record expected local/distributed events.
- **Validation**: Invalid DTO shapes throw `AbpValidationException` through the proxied app-service interface.
- **Authorization and ownership**: Missing permissions throw `AbpAuthorizationException`; authenticated users without ownership are blocked (while privileged permissions like `ManageAll` work as designed); output DTOs omit restricted/secret fields.
- **Secrets at rest**: Verify encrypted fields persisted in DB are neither null nor equal to plaintext input.
- **Multi-tenancy and data filters**: Verify host vs tenant A vs tenant B isolation, soft-deleted rows hidden by default, and `IDataFilter.Disable<...>()` visibility.
- **Two-writer optimistic concurrency**: Read one aggregate twice (snapshot A and B), update/commit via writer A, assert writer A receives a refreshed `ConcurrencyStamp`, then submit writer B with the stale stamp and assert `AbpDbConcurrencyException` (or the explicitly mapped `409` contract).
- **EF Core mappings & custom queries**: Run against SQLite integration tests (`dotnet test ...EntityFrameworkCore.Tests.csproj`), plus verify PostgreSQL-specific indexes, migrations, or raw SQL against PostgreSQL.
- **Background jobs/workers**: Disable automatic timer startup in unrelated tests; invoke worker/job execution methods directly to verify idempotency, UOW boundaries, and lock/retry behavior.

## Official ABP 10.6 sources

- Docs: [testing overview](https://abp.io/docs/10.6/testing), [integration tests](https://abp.io/docs/10.6/testing/integration-tests), [unit tests](https://abp.io/docs/10.6/testing/unit-tests).
- Source: [`AbpIntegratedTest`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.TestBase/Volo/Abp/Testing/AbpIntegratedTest.cs), [`Volo.Abp.EntityFrameworkCore.Sqlite`](https://github.com/abpframework/abp/tree/10.6.0/framework/src/Volo.Abp.EntityFrameworkCore.Sqlite).

# Application services and cross-cutting ABP behavior

Read this file for application-service/API work, DTO design, validation, authorization, Mapperly object mapping, UOW, multi-tenancy, audit logging, exception status codes, and HTTP/integration API exposure.

## Contracts and DTO discipline

Keep application-service interfaces (`IApplicationService`) and DTOs in `Application.Contracts`; implementations live in `Application`. Never accept or return domain entities.

### Input DTOs vs Output DTOs

- **Never reuse input DTOs across distinct use cases** (e.g., separate create, update, connection-config, and action inputs). Do not inherit one input DTO from another solely to reuse properties — use cases inevitably diverge and create validation conflicts or over-posting bugs.
- **Never keep unused properties on input DTOs**. If a public API cannot break immediately, mark retired fields `[Obsolete]` with a removal plan.
- **Keep authoritative IDs in method parameters** when the contract uses `UpdateAsync(Guid id, UpdateDto input)`; do not duplicate the route ID in the request body.
- **Output DTOs may be reused** across endpoints only when every endpoint populates all properties with the same safe field set. Never leave properties partially populated in some endpoints; split into slim list DTOs vs detail DTOs when performance or visibility differs.
- Prefer ABP DTO bases/interfaces (`EntityDto<TKey>`, audited DTOs, `PagedAndSortedResultRequestDto`, `PagedResultDto<T>`, `IHasConcurrencyStamp`) where semantics match.
- Keep contracts transport-safe: ASP.NET Core types (`IFormFile`, `HttpContext`) belong in `HttpApi`; use `IRemoteStreamContent` when a remote application service intentionally transfers files.
- Public/restricted DTOs must expose only authorized fields; never leak `TenantId`, secrets, encrypted blobs, audit metadata, or internal `ExtraProperties` by convention.

## Validation and interception

- Use Data Annotations for structural/shape validation and `IValidatableObject` for cross-property formal validation. Inside `IValidatableObject.Validate(ValidationContext)`, resolve `IStringLocalizer<TResource>` via `validationContext.GetRequiredService<IStringLocalizer<TResource>>()` for localized validation errors — **never** query repositories or enforce business invariants inside DTO validation.
- Use `Volo.Abp.FluentValidation` only when the module already depends on it. *(Version note: `Volo.Abp.Http.FluentValidation` for exposing FluentValidation rules in API definitions is an ABP 11.0 feature, not available in 10.6.)*
- Domain invariants must still be enforced in Domain even when DTO validation rejects invalid input early.
- `ApplicationService` enables validation, authorization, UOW, and auditing via DI interception. For non-AppService classes that need automatic validation, implement `IValidationEnabled`. Interception works **only** when resolved via DI and called through an interface or `virtual` method — never instantiate services directly or rely on non-virtual self-calls.
- Propagate `CancellationToken` through async methods, or use `CancellationTokenProvider.Token` when the service interface omits a token.

### Standard application-service flow

1. Authorize the operation (attribute or `CheckPolicyAsync`).
2. Resolve trusted caller context (`CurrentUser`, `CurrentTenant`, `Clock`).
3. Load the aggregate (or call domain factory/manager).
4. Enforce resource ownership, visibility, tenant, or feature checks.
5. Assign `ConcurrencyStamp` (for updates/protected deletes) and invoke domain behavior / domain services.
6. Persist through repository (`autoSave: true` when returning refreshed DB state/stamp).
7. Map and return output DTO.

Do not call another application service in the same module to reuse business logic; move shared business rules into Domain (or a narrow internal application helper for orchestration-only mechanics). Keep controllers, page models, mappers, and DTO validators free of business logic.

## Authorization and capabilities

Define permission constants and `PermissionDefinitionProvider` in the owning `Application.Contracts` project (unless the repo intentionally shares constants in `Domain.Shared`) with localized display names.

- Protect use cases at the application-service boundary with `[Authorize(Permission)]` or `CheckPolicyAsync`; grant `[AllowAnonymous]` only deliberately.
- A permission only proves the caller may attempt an action — it does not prove resource ownership, tenant scope, aggregate state, or feature entitlement. Enforce resource ownership (and privileged overrides such as `ManageAll` in `Gsx.BambuLabPrinter`) explicitly after loading or inside server-side queries. Never trust caller-supplied user IDs or tenant IDs.
- Distinguish features (`IFeatureChecker`, `[RequiresFeature]`), settings (`ISettingProvider`), permissions (`IPermissionChecker`), and domain invariants; none substitutes for another.

## Object mapping (Mapperly)

ABP 10+ uses **Riok.Mapperly** (`Volo.Abp.Mapperly`) as the default compile-time object mapper (replacing AutoMapper). Follow the owning module's Mapperly conventions; do not add AutoMapper.

- Register module mappers in `ConfigureServices` with `context.Services.AddMapperlyObjectMapper<TModule>()` and set `ObjectMapperContext = typeof(TModule)` in the module's base `ApplicationService`.
- Inherit from `MapperBase<TSource, TDestination>` (one-way) or `TwoWayMapperBase<TSource, TDestination>` (bidirectional), decorate with `[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]`, and mark the class and generated `Map` overrides `partial`:

```csharp
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
[MapExtraProperties] // Optional: use only when both sides safely share ExtraProperties
public partial class DeviceSummaryMapper : MapperBase<Device, DeviceSummaryDto>
{
    [MapperIgnoreTarget(nameof(DeviceSummaryDto.IsOnline))]
    public override partial DeviceSummaryDto Map(Device source);

    [MapperIgnoreTarget(nameof(DeviceSummaryDto.IsOnline))]
    public override partial void Map(Device source, DeviceSummaryDto destination);

    public override void AfterMap(Device source, DeviceSummaryDto destination)
    {
        // Computed/derived assignments if needed
    }
}
```

- When custom post-mapping needs injected services (e.g., `IClock`) or controlled extra-property copying (`source.MapExtraPropertiesTo(dto, MappingPropertyDefinitionChecks.None)`), delegate from `Map` to a `private partial MapCore` method (the pattern used in `BambuLabPrinterMappers.cs`).
- **Never auto-map input DTOs onto loaded rich aggregates**: bulk mapping bypasses private setters, parameterized/internal constructors, and domain invariant methods. Call domain behavior methods explicitly with allow-listed fields.
- Explicitly control `Id`, `TenantId`, audit fields, secrets, `ExtraProperties`, and `ConcurrencyStamp`. Never map `ConcurrencyStamp` accidentally as a mapper side effect.
- For heavy read lists, project in the database query (`Select(...)`) rather than loading huge entity graphs into memory. *(Version note: `IQueryProjector<TEntity, TDto>` for automated read-only service DB projections was added in ABP 11.0, not 10.6.)*

## Unit of work

Application-service, controller, and repository methods conventionally join an ambient ABP UOW managed by `UnitOfWorkInterceptor`.

- Let nested repository calls participate in the ambient UOW.
- By default, HTTP `GET` requests run in a non-transactional UOW, whereas state-changing HTTP verbs (`POST`, `PUT`, `PATCH`, `DELETE`) use a database transaction when supported. Keep `GET` operations strictly side-effect free.
- Annotate with `[UnitOfWork(isTransactional: true)]` when convention is ambiguous or a non-HTTP entry point requires transactional guarantees.
- Do not call `SaveChangesAsync()` after every repository call. Flush early (`autoSave: true` or `CurrentUnitOfWork.SaveChangesAsync()`) only when subsequent logic needs DB-generated values, immediate constraint checks, or a refreshed `ConcurrencyStamp` before returning a DTO.
- Flushing (`autoSave: true` / `SaveChangesAsync()`) does **not** commit the ambient transaction — a later exception still rolls back the entire UOW.
- Use manual `IUnitOfWorkManager.Begin(requiresNew: ...)` only for background workers, non-intercepted entry points, or intentional transaction/isolation boundaries — never as routine boilerplate. Always `await uow.CompleteAsync()`.
- Never assume a domain-service method starts its own UOW if invoked outside a conventional boundary.
- Never return success or trigger irreversible external side effects before the owning UOW commits (`IUnitOfWork.OnCompleted(...)` or Transactional Outbox).

## Multi-tenancy, data filters, and auditing

### Multi-tenancy

- Implement `IMultiTenant` on tenant-owned aggregates. Evaluate whether multi-tenancy actually fits the domain: SaaS systems with isolated customer workspaces fit `IMultiTenant`; open cross-user marketplaces or shared social platforms usually need explicit organization/ownership models instead.
- ABP initializes `TenantId` from `CurrentTenant.Id` via conventions; never accept a caller-supplied `TenantId` as authoritative, and never move an aggregate across tenants by mutating `TenantId`.
- **Tenant resolution order**: `CurrentUserTenantResolveContributor` runs first (prevents logged-in users from spoofing another tenant), followed by `QueryString` (`__tenant`), `Route`, `Header`, `Cookie`, and any custom domain/subdomain contributors in `AbpTenantResolveOptions`.
- **Middleware placement**: In hosts, `app.UseMultiTenancy()` must run **after** `app.UseAuthentication()` and **before** `app.UseAuthorization()` and `app.UseAbpRequestLocalization()`.
- Use `CurrentTenant.Change(tenantId)` only in tightly scoped, authorized host-side operations. Disabling `IMultiTenant` via `IDataFilter.Disable<IMultiTenant>()` only reads cross-tenant rows in a shared database — in database-per-tenant setups, iterate tenants and switch with `CurrentTenant.Change(tenantId)`.

### Soft delete and data filters

- Implement `ISoftDelete` (or `FullAuditedAggregateRoot`) when retention/undo is required. Keep `IDataFilter.Disable<ISoftDelete>()` inside a narrow `using` scope with explicit authorization review.
- Hard delete (`HardDeleteAsync`) only under an explicit retention/purge policy.

### Audit logging

- Request/action auditing and Entity Change History are configured separately. `AbpAuditingOptions.EntityHistorySelectors` is **empty by default** to avoid unbounded audit table growth — opt in selectively only for entities that require property-level change history.
- Mark passwords, access codes, tokens, and sensitive DTO/entity properties or actions with `[DisableAuditing]`. Use `[Audited]` to explicitly opt in a method/entity when global auditing is off.
- For background jobs/workers or non-HTTP operations that must emit an audit log, create an explicit scope with `IAuditingManager.BeginScope()` and `await auditingScope.SaveAsync()`.
- Audit properties (`CreationTime`, `CreatorId`, etc.) are framework-managed metadata, never user-editable fields.

## Exceptions, HTTP status codes, and localization

Define stable namespaced error constants (`Module:010001`) in `Domain.Shared`, map the namespace in `AbpExceptionLocalizationOptions`, and pass parameters via `.WithData(...)`:

```csharp
throw new BusinessException(BambuLabPrinterErrorCodes.Devices.DeviceAlreadyExist)
    .WithData("Serial", serial);
```

ABP's `DefaultHttpExceptionStatusCodeFinder` maps exceptions as follows:

| Exception | Default HTTP Status | Typical Use |
|---|---|---|
| `AbpAuthorizationException` | `401` (anon) / `403` (auth) | Missing login or missing permission/policy |
| `AbpValidationException` | `400 Bad Request` | Automatic DTO/input validation failure |
| `EntityNotFoundException` | `404 Not Found` | Entity not found (`GetAsync`) |
| `BusinessException` / `UserFriendlyException` | `403 Forbidden` | Expected domain/business rule failure |
| `AbpDbConcurrencyException` | `409 Conflict` | Optimistic concurrency stamp mismatch |
| `NotImplementedException` | `501 Not Implemented` | Unimplemented capability |
| Unhandled exceptions | `500 Internal Server Error` | Unexpected infrastructure/system failure |

Override specific error codes centrally via `AbpExceptionHttpStatusCodeOptions.Map(code, HttpStatusCode.Conflict)` when the public contract requires another status (e.g., `409` or `422`). Never swallow framework exceptions, leak infrastructure error messages, or convert `AbpDbConcurrencyException` into a generic `BusinessException`.

## HTTP API and Integration Service exposure

- Choose **either** explicit controllers **or** conventional auto-API controllers per surface — never expose the same application service twice.
- In `Gsx.BambuLabPrinter`, explicit thin controllers in `HttpApi` inherit `BambuLabPrinterController` (`AbpControllerBase`), implement the `Application.Contracts` interface, carry `[Area]`, `[RemoteService(Name = ...)]`, and `[Route]`, and delegate directly to the injected interface. Use `[RemoteService(false)]` on app services when preventing duplicate conventional exposure.
- **Integration Services (`[IntegrationService]`)**: Mark application services intended solely for inter-module or inter-microservice communication with `[IntegrationService]`. They are **not** exposed as HTTP endpoints by default; when enabled (`AbpAspNetCoreMvcOptions.ExposeIntegrationServices = true`), ABP maps them under `/integration-api/...` with auditing disabled by default for machine-to-machine efficiency.
- Keep HTTP concerns (route binding, status codes, headers, `IFormFile` → `IRemoteStreamContent`) in `HttpApi`, never business logic. *(Version note: `IAsyncEnumerable<T>` interceptor and client-proxy streaming support was added in ABP 11.0.)*

## Official ABP 10.6 sources

- Docs: [application services](https://abp.io/docs/10.6/framework/architecture/domain-driven-design/application-services), [integration services](https://abp.io/docs/10.6/framework/api-development/integration-services), [validation](https://abp.io/docs/10.6/framework/fundamentals/validation), [authorization](https://abp.io/docs/10.6/framework/fundamentals/authorization), [Mapperly object mapping](https://abp.io/docs/10.6/framework/infrastructure/object-to-object-mapping), [UOW](https://abp.io/docs/10.6/framework/architecture/domain-driven-design/unit-of-work), [multi-tenancy](https://abp.io/docs/10.6/framework/architecture/multi-tenancy), [data filtering](https://abp.io/docs/10.6/framework/infrastructure/data-filtering), [audit logging](https://abp.io/docs/10.6/framework/infrastructure/audit-logging), [exception handling](https://abp.io/docs/10.6/framework/fundamentals/exception-handling), [auto controllers](https://abp.io/docs/10.6/framework/api-development/auto-controllers).
- Source: [`ValidationInterceptor`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Validation/Volo/Abp/Validation/ValidationInterceptor.cs), [`AuthorizationInterceptor`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Authorization/Volo/Abp/Authorization/AuthorizationInterceptor.cs), [`UnitOfWorkInterceptor`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.Uow/Volo/Abp/Uow/UnitOfWorkInterceptor.cs), [`DefaultHttpExceptionStatusCodeFinder`](https://github.com/abpframework/abp/blob/10.6.0/framework/src/Volo.Abp.AspNetCore/Volo/Abp/AspNetCore/ExceptionHandling/DefaultHttpExceptionStatusCodeFinder.cs).

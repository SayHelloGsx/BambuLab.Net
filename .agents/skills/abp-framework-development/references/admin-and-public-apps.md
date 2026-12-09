# Admin, Public, and Integration application surfaces

Read this file when a business module serves both privileged management users and an audience-facing application (or separate machine-to-machine integration callers), especially when those APIs can be consumed or deployed independently.

In `BambuLab.Net`, `Gsx.BambuLabPrinter` currently uses a single application surface with user-ownership isolation plus `ManageAll` management permissions. Do not split an existing single-surface module into Admin/Public projects unless the requested feature intentionally introduces separate deployment or exposure boundaries.

## Decide whether to split

Admin/Public separation is an exposure and use-case boundary, not a mandatory project layout for every module. Split when one or more of these differ materially:

- authorization policies or resource-ownership rules;
- DTO fields and allowed operations;
- public versus internal lifecycle states (e.g., published vs draft/moderated);
- HTTP exposure, remote clients, UI consumers, or deployment hosts;
- release or backward-compatibility requirements.

Keep the normal `Application.Contracts` / `Application` structure when the audiences and deployment boundary are the same. Do not create empty `Admin`, `Public`, or `Common` projects for symmetry.

- **Admin**: owns back-office creation, configuration, moderation, publication, and full lifecycle management under explicit management permissions.
- **Public**: owns audience-facing reads and explicitly supported interactions. `Public` does **not** mean anonymous — decide `[Authorize]`, `[AllowAnonymous]`, permissions, ownership, tenant, and feature checks per use case.
- **Integration (`[IntegrationService]`)**: use ABP's integration-service pattern when a surface exists exclusively for inter-module or inter-microservice calls (kept off public/admin UI routes and exposed only under `/integration-api/...` when `ExposeIntegrationServices = true`).

## Project and dependency layout

When a full Admin/Public split is justified, follow:

```text
<Module>.Common.Application.Contracts
<Module>.Common.Application
<Module>.Common.HttpApi
<Module>.Common.HttpApi.Client
<Module>.Common.Web
<Module>.Admin.Application.Contracts
<Module>.Admin.Application
<Module>.Admin.HttpApi
<Module>.Admin.HttpApi.Client
<Module>.Admin.Web
<Module>.Public.Application.Contracts
<Module>.Public.Application
<Module>.Public.HttpApi
<Module>.Public.HttpApi.Client
<Module>.Public.Web
<Module>.Application.Contracts   (optional umbrella)
<Module>.Application             (optional umbrella)
<Module>.HttpApi                 (optional umbrella)
<Module>.HttpApi.Client          (optional umbrella)
<Module>.Web                     (optional umbrella)
```

Create only the projects the module actually needs. The `Common` layer holds base application classes, shared-safe contracts, mapping helpers, options/cache infrastructure, module-wide workers, and orchestration utilities whose semantics are identical for both audiences; it must not hide audience-specific use cases.

Keep dependencies strictly one-way:

1. `Admin.Contracts` and `Public.Contracts` may depend on `Common.Contracts`; neither references the other.
2. `Admin.Application` and `Public.Application` each depend on their own Contracts and may depend on `Common.Application`; neither calls or references the other.
3. `Common.Application` depends on `Common.Contracts` and `Domain`; `Common.Contracts` depends inward on `Domain.Shared`.
4. Each `Admin`/`Public` `HttpApi` depends on its matching Contracts and `Common.HttpApi`, never the concrete `Application` assembly.
5. Each `HttpApi.Client` depends on its matching Contracts and `Common.HttpApi.Client`, registering proxies under that surface's remote-service name.
6. Each `Admin`/`Public` `Web` module depends on its matching Contracts and `Common.Web`. The host separately composes local implementations or remote clients.
7. `Domain` and persistence never depend on `Common`/`Admin`/`Public` application or presentation projects.
8. Project references and `[DependsOn]` declarations express the exact same direct graph.

If duplicate logic appears between Admin and Public, first move shared business rules into Domain (aggregate/domain service). Use `Common.Application` only for application-level orchestration mechanics.

Optional umbrella modules may compose both surfaces for an all-in-one host, containing zero audience-specific implementation. A selective host references only the surface modules it serves.

## Contracts and application behavior

- Define separate interfaces and DTOs whenever fields, validation, permissions, or compatibility can diverge. Never reuse an Admin DTO as a Public superset.
- Use explicit `Admin`/`Public` namespaces and clear naming (e.g., `ProductAdminAppService`, `ProductPublicAppService`).
- Admin reads expose draft, moderation, audit, or internal configuration fields only under explicit management permissions.
- Public queries enforce publication, visibility, ownership, tenant, soft-delete, and feature rules on the server.
- Public writes enforce the exact same domain invariants as Admin writes plus caller authentication and resource-ownership checks.
- Both surfaces operate on the same aggregates, repositories, domain services, events, and persistence mappings.
- Apply the optimistic-concurrency (`ConcurrencyStamp`) contract independently to every mutable surface.
- Keep `PermissionDefinitionProvider` with the owning contracts surface.

Share a DTO only when its meaning and safe field set are identical. Prefer a small `Common` DTO over a `Public` dependency on `Admin` contracts.

## HTTP API and host composition

- Place controllers in separate `Admin`/`Public` assemblies and namespaces so a host can load either surface independently.
- Reuse `[Area(...)]`, `[RemoteService(Name = ...)]`, stable `api/<module>/<surface>/...` routes, and the owning `*RemoteServiceConsts`.
- Explicit controllers implement and delegate to the `Application.Contracts` interface, never a concrete app service.
- Follow `[RemoteService(false)]` on app services when preventing duplicate conventional exposure alongside explicit controllers.
- If conventional controllers are intentional, configure only the owning contracts/application assembly and root path; check for route, action-name, and remote-service collisions.
- Register each controller assembly through its own module via `PreConfigure<IMvcBuilder>(b => b.AddApplicationPartIfNotExists(...))`. Do not use `AdditionalAssembly` or an umbrella module to smuggle the other surface into a selective host.
- Protect Admin at the application-service boundary even when controllers also carry `[Authorize]`. Public endpoints must explicitly declare authenticated or anonymous behavior.

## Verification

- A Public-only host cannot resolve or route Admin services/controllers (and conversely where isolation is required).
- Admin methods reject callers lacking the exact management permission.
- Public reads exclude drafts, unpublished, soft-deleted, cross-tenant, or otherwise invisible rows and omit internal fields.
- Authenticated Public mutations enforce ownership and resource authorization.
- Routes, API explorer groups, remote-service names, and generated clients remain distinct.
- Local implementations and remote client proxies satisfy the same surface contract.
- The project and `[DependsOn]` graph contains zero Admin-to-Public or Public-to-Admin references; umbrella modules contain composition only.

CMS Kit is a useful structural reference, not a template to copy blindly: [CMS Kit 10.6 source](https://github.com/abpframework/abp/tree/10.6.0/modules/cms-kit/src), [ABP modularity](https://abp.io/docs/10.6/framework/architecture/modularity/basics), [integration services](https://abp.io/docs/10.6/framework/api-development/integration-services), and [auto API controllers](https://abp.io/docs/10.6/framework/api-development/auto-controllers).

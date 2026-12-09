# UI (MVC / Razor Pages), HTTP client proxies, and real-time (SignalR)

Read this file when working on a `.Web` module (Razor Pages/MVC), `.HttpApi.Client` proxies, client-side ABP JavaScript/localization, or SignalR hubs (`Volo.Abp.AspNetCore.SignalR`).

## ASP.NET Core MVC / Razor Pages modules (`.Web`)

`Gsx.BambuLabPrinter.Web` follows ABP's reusable Razor Pages module pattern. Keep UI modules thin and decoupled from Domain and EF Core:

### Module registration (`*WebModule`)

1. **`PreConfigureServices`**:
   - Bind DataAnnotations localization for view models:
     `context.Services.PreConfigure<AbpMvcDataAnnotationsLocalizationOptions>(o => o.AddAssemblyResource(typeof(MyResource), typeof(MyWebModule).Assembly));`
   - Register Razor Pages/controllers as an MVC application part:
     `PreConfigure<IMvcBuilder>(b => b.AddApplicationPartIfNotExists(typeof(MyWebModule).Assembly));`
2. **`ConfigureServices`**:
   - Register navigation menus via `AbpNavigationOptions.MenuContributors.Add(new MyMenuContributor())`.
   - Embed Razor pages, JS, and CSS via `AbpVirtualFileSystemOptions.FileSets.AddEmbedded<MyWebModule>()`.
   - Protect pages declaratively via `RazorPagesOptions.Conventions.AuthorizePage("/Module/Path", MyPermissions.Default)` (in addition to backend authorization on application services).

### Page models, menus, bundling, and client scripts

- **Base `PageModel`**: Derive page models from a module base class extending `AbpPageModel` that sets `LocalizationResourceType` and `ObjectMapperContext`. Inject `Application.Contracts` interfaces only — never inject repositories, `DbContext`, or domain services into page models.
- **Navigation (`IMenuContributor`)**: Implement `ConfigureMenuAsync(MenuConfigurationContext context)`, check `context.Menu.Name == StandardMenus.Main`, localize menu titles with `context.GetLocalizer<MyResource>()`, and gate visibility with `.RequirePermissions(...)` (or `await context.IsGrantedAsync(...)`).
- **Tag Helpers & Bundling**: Prefer ABP Tag Helpers (`<abp-card>`, `<abp-table>`, `<abp-modal>`, `<abp-dynamic-form>`, `<abp-script-bundle>`, `<abp-style-bundle>`) and `AbpBundlingOptions` for modular CSS/JS composition. In hosts on ABP 9/10+, serve static assets via `app.MapAbpStaticAssets()` (not `UseStaticFiles()`).
- **Client-side ABP JS helpers**:
  - Localization: `abp.localization.getResource('MyResource')`
  - Permissions: `abp.auth.isGranted('MyModule.Devices.Control')`
  - Notifications/dialogs: `abp.notify.success(...)`, `abp.message.confirm(...)`
  - Dynamic JS proxies: ABP exposes service proxies via `/Abp/ServiceProxyScript` when the service is exposed remotely, keeping frontend calls aligned with backend routes and error handling.
- **Other UI frameworks**: If a host uses Blazor (WebApp Interactive Auto / MudBlazor in ABP 10.4+) or Angular, follow that host's UI stack and proxy-generation flow rather than mixing UI frameworks inside a module.

## HTTP API client proxies (`.HttpApi.Client`)

ABP provides both **Dynamic** and **Static** C# API client proxies over `Application.Contracts` interfaces. Both automatically propagate auth tokens, `__tenant`, correlation IDs, Accept-Language culture, JSON serialization, and remote error translation (`AbpRemoteCallException`).

| Mode | Registration | Trade-offs |
|---|---|---|
| **Dynamic proxies** | `context.Services.AddHttpClientProxies(typeof(MyContractsModule).Assembly, MyRemoteServiceConsts.RemoteServiceName)` | Zero codegen step; resolves API definitions at runtime. Convenient for standard modules (used by `Gsx.BambuLabPrinter.HttpApi.Client`). |
| **Static proxies** | `context.Services.AddStaticHttpClientProxies(typeof(MyContractsModule).Assembly, MyRemoteServiceConsts.RemoteServiceName)` + `abp generate-proxy -t csharp -u <url>` | Compile-time generated proxy classes; faster startup/runtime and no runtime API-definition lookup. Preferred for production microservices and high-throughput clients. |

- Always configure remote base URLs under `RemoteServices:<RemoteServiceName>:BaseUrl` (with fallback to `RemoteServices:Default:BaseUrl`) in the consuming host's configuration.
- Keep `HttpApi.Client` dependent only on `Application.Contracts` and `AbpHttpClientModule`; embed generated proxy JSON/files via `AbpVirtualFileSystemOptions` when using static proxies.
- *(Version note: `IAsyncEnumerable<T>` streaming support for dynamic and static C# client proxies was added in ABP 11.0, not 10.6.)*

## Real-time communication with SignalR

When adding live push updates (such as printer telemetry streams, job completion alerts, or progress updates) with `Volo.Abp.AspNetCore.SignalR`:

- Derive hubs from `AbpHub` or strongly-typed `AbpHub<TClient>` to get automatic endpoint convention mapping (`/signalr-hubs/<hub-name>`, customizable via `[HubRoute]`) plus pre-wired ABP base properties (`CurrentUser`, `CurrentTenant`, `Clock`, `Logger`, `LazyServiceProvider`).
- Apply `[Authorize]` (or permission/policy checks) on hubs and hub methods; validate tenant and resource-ownership boundaries before joining SignalR groups (e.g., per-tenant or per-device groups).
- Keep hub methods thin: delegate state mutations to `Application.Contracts` services rather than accessing repositories directly from a hub.
- Push real-time notifications from application-layer event handlers or a dedicated notifier using `IHubContext<THub>` — never couple Domain entities or domain services to SignalR.
- In multi-instance deployments, configure a SignalR backplane (such as Redis) or Azure SignalR Service in the host so group broadcasts reach clients across replicas.

## Official ABP 10.6 sources

- Docs: [MVC / Razor Pages](https://abp.io/docs/10.6/framework/ui/mvc-razor-pages/overall), [navigation / menus](https://abp.io/docs/10.6/framework/ui/mvc-razor-pages/navigation-menu), [bundling & minification](https://abp.io/docs/10.6/framework/ui/mvc-razor-pages/bundling-minification), [dynamic C# client proxies](https://abp.io/docs/10.6/framework/api-development/dynamic-csharp-clients), [static C# client proxies](https://abp.io/docs/10.6/framework/api-development/static-csharp-clients), [SignalR integration](https://abp.io/docs/10.6/framework/real-time/signalr).

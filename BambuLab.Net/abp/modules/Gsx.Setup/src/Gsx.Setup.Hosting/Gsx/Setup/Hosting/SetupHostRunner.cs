using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Settings;

namespace Gsx.Setup.Hosting;

public sealed class HostLifecycleReloadCoordinator : ISetupHostReloadCoordinator
{
    private readonly object _sync = new();
    private IHostApplicationLifetime? _lifetime;
    private string? _reloadReason;

    public bool IsReloadPending { get; private set; }

    public string? ReloadReason => _reloadReason;

    public void AttachLifetime(IHostApplicationLifetime lifetime)
    {
        lock (_sync)
        {
            _lifetime = lifetime;
        }
    }

    public void RequestReload(string? reason = null)
    {
        IHostApplicationLifetime? lifetime;
        lock (_sync)
        {
            if (IsReloadPending)
            {
                return;
            }

            IsReloadPending = true;
            _reloadReason = reason;
            lifetime = _lifetime;
        }

        if (lifetime != null)
        {
            // Allow current HTTP or IPC response frame to flush before stopping the host container.
            _ = Task.Run(async () =>
            {
                await Task.Delay(250);
                try
                {
                    lifetime.StopApplication();
                }
                catch
                {
                    // Ignore if application is already stopping.
                }
            });
        }
    }
}

[DependsOn(
    typeof(SetupDomainModule)
)]
public class SetupHostingModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.TryAddSingleton<SetupIpcEndpointOptions>();
        context.Services.TryAddSingleton<SetupIpcRequestDispatcher>();
        context.Services.AddHostedService<SetupIpcHostedService>();
    }

    public override void PostConfigureServices(ServiceConfigurationContext context)
    {
        var existingDescriptor = context.Services.LastOrDefault(d => d.ServiceType == typeof(ISettingStore));
        if (existingDescriptor == null)
        {
            return;
        }

        context.Services.Replace(ServiceDescriptor.Describe(
            typeof(ISettingStore),
            sp =>
            {
                var inner = InstantiateDescriptor<ISettingStore>(sp, existingDescriptor);
                return new SetupSafeSettingStoreDecorator(
                    inner,
                    sp.GetRequiredService<ISetupStateStore>(),
                    sp.GetRequiredService<ISetupRuntimeDiagnostics>());
            },
            existingDescriptor.Lifetime));
    }

    private static T InstantiateDescriptor<T>(IServiceProvider sp, ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationInstance is T instance)
        {
            return instance;
        }

        if (descriptor.ImplementationFactory != null)
        {
            return (T)descriptor.ImplementationFactory(sp);
        }

        return (T)ActivatorUtilities.GetServiceOrCreateInstance(sp, descriptor.ImplementationType!);
    }
}

public static class SetupHostInitializationHelper
{
    public const string DefaultSetupSettingsRelativePath = "App_Data/appsettings.setup.json";

    public static WebApplicationBuilder AddSetupJsonConfiguration(
        this WebApplicationBuilder builder,
        string relativePath = DefaultSetupSettingsRelativePath)
    {
        var fullPath = Path.Combine(builder.Environment.ContentRootPath, relativePath);
        builder.Configuration.AddJsonFile(fullPath, optional: true, reloadOnChange: false);
        return builder;
    }

    public static async Task SeedWhenInitializedOrEnterSafeModeAsync(
        ApplicationInitializationContext context,
        Func<IServiceProvider, Task>? customDatabaseInitializer = null)
    {
        using var scope = context.ServiceProvider.CreateScope();
        var sp = scope.ServiceProvider;
        var stateStore = sp.GetRequiredService<ISetupStateStore>();
        var diagnostics = sp.GetRequiredService<ISetupRuntimeDiagnostics>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Gsx.Setup.Hosting");

        var state = await stateStore.GetAsync();
        if (!state.IsInitialized)
        {
            logger.LogInformation(
                "System has not been initialized yet. Skipping startup database seeding and entering Setup Mode.");
            return;
        }

        try
        {
            if (customDatabaseInitializer != null)
            {
                await customDatabaseInitializer(sp);
            }

            var seeder = sp.GetService<IDataSeeder>();
            if (seeder != null)
            {
                await seeder.SeedAsync();
            }

            diagnostics.ClearSafeMode();
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Database startup initialization/seeding failed. Host is staying alive in Safe Mode so gsx-setup CLI can repair configuration.");
            diagnostics.EnterSafeMode(ex.Message, ex);
        }
    }
}

public static class SetupHostRunner
{
    public static bool IsHeadlessInvocation(string[] args)
    {
        return args.Any(a => string.Equals(a, SetupConsts.HeadlessCliFlag, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Runs an ABP ASP.NET Core host with automatic in-process container hot-reload support
    /// and built-in <c>--setup-headless</c> offline CLI worker support.
    /// </summary>
    public static async Task<int> RunWebHostAsync<TStartupModule>(
        string[] args,
        Action<WebApplicationBuilder>? configureBuilder = null,
        CancellationToken cancellationToken = default)
        where TStartupModule : AbpModule
    {
        if (IsHeadlessInvocation(args))
        {
            return await RunHeadlessIpcWorkerAsync<TStartupModule>(args, configureBuilder, cancellationToken);
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            var reloadCoordinator = new HostLifecycleReloadCoordinator();
            var builder = WebApplication.CreateBuilder(args);
            builder.AddSetupJsonConfiguration();
            configureBuilder?.Invoke(builder);

            var contentRoot = builder.Environment.ContentRootPath;
            builder.Services.Configure<SetupOptions>(opts =>
            {
                opts.ContentRootPath ??= contentRoot;
            });
            builder.Services.AddSingleton<ISetupHostReloadCoordinator>(reloadCoordinator);

            await builder.AddApplicationAsync<TStartupModule>();
            await using var app = builder.Build();

            reloadCoordinator.AttachLifetime(app.Lifetime);

            await app.InitializeApplicationAsync();
            await app.RunAsync(cancellationToken);

            if (!reloadCoordinator.IsReloadPending)
            {
                break;
            }
        }

        return 0;
    }

    private static async Task<int> RunHeadlessIpcWorkerAsync<TStartupModule>(
        string[] args,
        Action<WebApplicationBuilder>? configureBuilder,
        CancellationToken cancellationToken)
        where TStartupModule : AbpModule
    {
        var ipcAddress = ReadArgValue(args, SetupConsts.HeadlessPipeArg);
        var ipcToken = ReadArgValue(args, SetupConsts.HeadlessTokenArg);

        while (!cancellationToken.IsCancellationRequested)
        {
            var reloadSignal = new HeadlessReloadCoordinator();
            var builder = WebApplication.CreateBuilder(args);
            builder.AddSetupJsonConfiguration();
            configureBuilder?.Invoke(builder);

            var contentRoot = builder.Environment.ContentRootPath;

            var configuration = builder.Configuration;
            using var abpApp = await AbpApplicationFactory.CreateAsync<TStartupModule>(options =>
            {
                options.Services.ReplaceConfiguration(configuration);
                options.UseAutofac();
                options.Services.AddLogging();
                options.Services.Configure<SetupOptions>(opts =>
                {
                    opts.ContentRootPath ??= contentRoot;
                    // Disable background hosted service because headless mode runs an explicit ephemeral IPC loop.
                    opts.EnableIpcServer = false;
                });
                options.Services.AddSingleton<ISetupHostReloadCoordinator>(reloadSignal);
            });

            await abpApp.InitializeAsync();

            var endpointOpts = new SetupIpcEndpointOptions
            {
                ExplicitTransport = OperatingSystem.IsWindows()
                    ? SetupIpcTransportNames.NamedPipe
                    : SetupIpcTransportNames.UnixDomainSocket,
                ExplicitAddress = ipcAddress,
                ExplicitAuthToken = ipcToken,
                WriteEndpointManifest = string.IsNullOrWhiteSpace(ipcAddress),
                ExitAfterClientDisconnect = true,
                IdleShutdownTimeout = TimeSpan.FromSeconds(60)
            };

            await using (var server = new SetupIpcServer(
                abpApp.ServiceProvider.GetRequiredService<ISetupDataDirectoryResolver>(),
                abpApp.ServiceProvider.GetRequiredService<SetupIpcRequestDispatcher>(),
                abpApp.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<SetupOptions>>(),
                endpointOpts,
                abpApp.ServiceProvider.GetRequiredService<ILogger<SetupIpcServer>>()))
            {
                await server.StartAsync(cancellationToken);

                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                reloadSignal.OnReloadRequested = () =>
                {
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(200);
                        try
                        {
                            await sessionCts.CancelAsync();
                        }
                        catch
                        {
                            // Ignore cancellation race.
                        }
                    });
                };

                try
                {
                    if (server.CompletionTask != null)
                    {
                        await server.CompletionTask.WaitAsync(sessionCts.Token);
                    }
                }
                catch (OperationCanceledException) when (reloadSignal.IsReloadPending && !cancellationToken.IsCancellationRequested)
                {
                    // Fall through to rebuild the headless container with the new configuration.
                }
            }

            await abpApp.ShutdownAsync();

            if (!reloadSignal.IsReloadPending)
            {
                break;
            }
        }

        return 0;
    }

    private static string? ReadArgValue(string[] args, string flagName)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flagName, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private sealed class HeadlessReloadCoordinator : ISetupHostReloadCoordinator
    {
        public bool IsReloadPending { get; private set; }

        public Action? OnReloadRequested { get; set; }

        public void RequestReload(string? reason = null)
        {
            if (IsReloadPending)
            {
                return;
            }

            IsReloadPending = true;
            OnReloadRequested?.Invoke();
        }
    }
}

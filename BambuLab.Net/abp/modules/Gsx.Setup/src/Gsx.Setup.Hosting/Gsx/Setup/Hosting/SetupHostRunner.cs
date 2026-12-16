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

using System;
using Gsx.Setup.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp.Threading;

namespace Gsx.Setup.Hosting;

public static class SetupServiceCollectionExtensions
{
    /// <summary>
    /// Configures <typeparamref name="TOptions"/> only when setup initialization has not completed yet.
    /// </summary>
    public static IServiceCollection ConfigureWhenUninitialized<TOptions>(
        this IServiceCollection services,
        Action<TOptions> configure)
        where TOptions : class
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.TryAddSingleton<PreSetupInitializationCache>();
        services.AddOptions<TOptions>()
            .Configure<PreSetupInitializationCache>((options, cache) =>
            {
                if (!cache.IsInitialized())
                {
                    configure(options);
                }
            });

        return services;
    }

    private sealed class PreSetupInitializationCache
    {
        private readonly ISetupStateStore _stateStore;
        private readonly object _syncLock = new();
        private bool? _cachedIsInitialized;

        public PreSetupInitializationCache(ISetupStateStore stateStore)
        {
            _stateStore = stateStore;
        }

        public bool IsInitialized()
        {
            lock (_syncLock)
            {
                return _cachedIsInitialized ??= AsyncHelper.RunSync(() => _stateStore.GetAsync()).IsInitialized;
            }
        }
    }
}

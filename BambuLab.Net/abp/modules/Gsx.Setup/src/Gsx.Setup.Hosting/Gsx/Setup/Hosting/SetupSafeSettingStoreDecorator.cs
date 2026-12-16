using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gsx.Setup.State;
using Volo.Abp.Settings;

namespace Gsx.Setup.Hosting;

/// <summary>
/// Prevents ABP infrastructure (such as request localization or setting lookups) from querying
/// database tables when initialization has not completed yet or the host is in DB-degraded safe mode.
/// </summary>
public class SetupSafeSettingStoreDecorator : ISettingStore
{
    private readonly ISettingStore _inner;
    private readonly ISetupStateStore _stateStore;
    private readonly ISetupRuntimeDiagnostics _diagnostics;

    public SetupSafeSettingStoreDecorator(
        ISettingStore inner,
        ISetupStateStore stateStore,
        ISetupRuntimeDiagnostics diagnostics)
    {
        _inner = inner;
        _stateStore = stateStore;
        _diagnostics = diagnostics;
    }

    public async Task<string?> GetOrNullAsync(string name, string? providerName, string? providerKey)
    {
        if (await ShouldBypassDatabaseSettingsAsync())
        {
            return null;
        }

        try
        {
            return await _inner.GetOrNullAsync(name, providerName, providerKey);
        }
        catch
        {
            if (_diagnostics.IsDegradedSafeMode)
            {
                return null;
            }

            throw;
        }
    }

    public async Task<List<SettingValue>> GetAllAsync(string[] names, string? providerName, string? providerKey)
    {
        if (await ShouldBypassDatabaseSettingsAsync())
        {
            return names.Select(n => new SettingValue(n, null)).ToList();
        }

        try
        {
            return await _inner.GetAllAsync(names, providerName, providerKey);
        }
        catch
        {
            if (_diagnostics.IsDegradedSafeMode)
            {
                return names.Select(n => new SettingValue(n, null)).ToList();
            }

            throw;
        }
    }

    private async Task<bool> ShouldBypassDatabaseSettingsAsync()
    {
        if (_diagnostics.IsDegradedSafeMode)
        {
            return true;
        }

        var state = await _stateStore.GetAsync();
        return !state.IsInitialized;
    }
}

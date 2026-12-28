using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;

namespace Gsx.BambuLabPrinter.Settings;

/// <summary>
/// Lightweight in-memory fallback <see cref="ISettingManagementStore"/> registered automatically
/// only when a host (such as an isolated module test suite) does not load an EF Core or MongoDB
/// <see cref="ISettingRepository"/> provider.
/// </summary>
internal sealed class InMemorySettingManagementStore : ISettingManagementStore
{
    private sealed record StoreEntry(string Name, string ProviderName, string ProviderKey, string Value);

    private readonly ConcurrentDictionary<string, StoreEntry> _entries = new(StringComparer.Ordinal);

    private static string NormalizeKeyPart(string? part) => part ?? string.Empty;

    private static string BuildKey(string name, string? providerName, string? providerKey) =>
        $"{NormalizeKeyPart(providerName)}|{NormalizeKeyPart(providerKey)}|{name}";

    public Task<string?> GetOrNullAsync(string name, string? providerName, string? providerKey)
    {
        var value = _entries.TryGetValue(BuildKey(name, providerName, providerKey), out var entry)
            ? entry.Value
            : null;
        return Task.FromResult(value);
    }

    public Task<List<SettingValue>> GetListAsync(string? providerName, string? providerKey)
    {
        var normProvider = NormalizeKeyPart(providerName);
        var normKey = NormalizeKeyPart(providerKey);

        var list = _entries.Values
            .Where(e => string.Equals(e.ProviderName, normProvider, StringComparison.Ordinal) &&
                        string.Equals(e.ProviderKey, normKey, StringComparison.Ordinal))
            .Select(e => new SettingValue(e.Name, e.Value))
            .ToList();

        return Task.FromResult(list);
    }

    public Task<List<SettingValue>> GetListAsync(string[] names, string? providerName, string? providerKey)
    {
        var normProvider = NormalizeKeyPart(providerName);
        var normKey = NormalizeKeyPart(providerKey);

        var result = new List<SettingValue>(names.Length);
        foreach (var name in names)
        {
            if (_entries.TryGetValue(BuildKey(name, normProvider, normKey), out var entry))
            {
                result.Add(new SettingValue(name, entry.Value));
            }
            else
            {
                result.Add(new SettingValue(name, null));
            }
        }

        return Task.FromResult(result);
    }

    public Task SetAsync(string name, string value, string? providerName, string? providerKey)
    {
        var normProvider = NormalizeKeyPart(providerName);
        var normKey = NormalizeKeyPart(providerKey);
        _entries[BuildKey(name, normProvider, normKey)] = new StoreEntry(name, normProvider, normKey, value);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string name, string? providerName, string? providerKey)
    {
        _entries.TryRemove(BuildKey(name, providerName, providerKey), out _);
        return Task.CompletedTask;
    }
}

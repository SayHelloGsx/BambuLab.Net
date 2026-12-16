using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Gsx.BambuLabPrinter.Localization;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Notifications;

public class BambuNotificationProviderResolver : IBambuNotificationProviderResolver, ITransientDependency
{
    private readonly IReadOnlyList<IBambuNotificationProvider> _providers;

    public BambuNotificationProviderResolver(IEnumerable<IBambuNotificationProvider> providers)
    {
        // Keep last registration per Name so hosts/tests can override or extend providers cleanly
        _providers = providers
            .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last())
            .OrderBy(p => string.Equals(p.Name, DeviceNotificationConsts.ConsoleProviderName, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<IBambuNotificationProvider> GetAll() => _providers;

    public IBambuNotificationProvider? Find(string providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
        {
            return null;
        }

        var trimmed = providerName.Trim();
        return _providers.FirstOrDefault(p => string.Equals(p.Name, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public IBambuNotificationProvider GetRequired(string providerName)
    {
        var provider = Find(providerName);
        if (provider == null)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.UnknownNotificationProvider)
                .WithData("ProviderName", providerName);
        }

        return provider;
    }
}

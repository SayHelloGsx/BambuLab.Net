using System;
using System.Collections.Generic;

namespace BambuLab.Sdk;

public static class FilamentCatalog
{
    private static readonly Dictionary<string, FilamentCatalogEntry> ByCode;

    static FilamentCatalog()
    {
        ByCode = new Dictionary<string, FilamentCatalogEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in Extensions.GetEnumValues<FilamentEnum>())
        {
            if (value == FilamentEnum.Unknown)
            {
                continue;
            }

            var attr = value.GetAttribute<FilamentInfoAttribute>();
            if (attr != null && !string.IsNullOrWhiteSpace(attr.TrayInfoIdx))
            {
                ByCode[attr.TrayInfoIdx] = new FilamentCatalogEntry(
                    value,
                    attr.TrayInfoIdx,
                    value.ToString().Replace('_', ' '),
                    attr.TrayType,
                    attr.NozzleTempMin,
                    attr.NozzleTempMax);
            }
        }
    }

    public static IReadOnlyDictionary<string, FilamentCatalogEntry> Entries => ByCode;

    public static FilamentCatalogEntry Resolve(string? trayInfoIdx, string? trayType = null, int nozzleTempMin = 190, int nozzleTempMax = 240)
    {
        if (!string.IsNullOrWhiteSpace(trayInfoIdx) && ByCode.TryGetValue(trayInfoIdx.Trim(), out var match))
        {
            return match;
        }

        if (!string.IsNullOrWhiteSpace(trayType))
        {
            foreach (var entry in ByCode.Values)
            {
                if (entry.TrayInfoIdx.EndsWith("99", StringComparison.Ordinal) &&
                    string.Equals(entry.TrayType, trayType.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }
        }

        return new FilamentCatalogEntry(
            FilamentEnum.Unknown,
            trayInfoIdx ?? string.Empty,
            string.IsNullOrWhiteSpace(trayType) ? "Unknown" : trayType!,
            trayType ?? "PLA",
            nozzleTempMin,
            nozzleTempMax);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Gsx.BambuLabPrinter.Notifications;

public static class PrintProgressThresholdHelper
{
    public const int MinPercent = 1;
    public const int MaxPercent = 100;

    private static readonly char[] TokenSeparators = { ',', ';', ' ', '\t', '\r', '\n', '，', '；', '、' };

    public static bool TryNormalize(
        IEnumerable<int>? values,
        out IReadOnlyList<int> normalizedList,
        out string? normalizedCsv)
    {
        normalizedList = Array.Empty<int>();
        normalizedCsv = null;

        if (values == null)
        {
            return false;
        }

        var sortedUnique = new SortedSet<int>();
        foreach (var value in values)
        {
            if (value < MinPercent || value > MaxPercent)
            {
                return false;
            }

            sortedUnique.Add(value);
        }

        if (sortedUnique.Count == 0)
        {
            return false;
        }

        var array = sortedUnique.ToArray();
        var csv = string.Join(",", array.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        if (csv.Length > DeviceNotificationConsts.MaxProgressThresholdsLength)
        {
            return false;
        }

        normalizedList = array;
        normalizedCsv = csv;
        return true;
    }

    public static bool TryParse(
        string? rawCsv,
        out IReadOnlyList<int> normalizedList,
        out string? normalizedCsv)
    {
        normalizedList = Array.Empty<int>();
        normalizedCsv = null;

        if (string.IsNullOrWhiteSpace(rawCsv))
        {
            return false;
        }

        var tokens = rawCsv.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            return false;
        }

        var parsedValues = new List<int>(tokens.Length);
        foreach (var rawToken in tokens)
        {
            var cleaned = rawToken.EndsWith('%')
                ? rawToken[..^1].Trim()
                : rawToken;

            if (string.IsNullOrEmpty(cleaned) ||
                !int.TryParse(cleaned, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            {
                return false;
            }

            parsedValues.Add(parsed);
        }

        return TryNormalize(parsedValues, out normalizedList, out normalizedCsv);
    }

    public static IReadOnlyList<int> ParseOrEmpty(string? rawCsv)
    {
        if (string.IsNullOrWhiteSpace(rawCsv))
        {
            return Array.Empty<int>();
        }

        var sortedUnique = new SortedSet<int>();
        var tokens = rawCsv.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var rawToken in tokens)
        {
            var cleaned = rawToken.EndsWith('%')
                ? rawToken[..^1].Trim()
                : rawToken;

            if (int.TryParse(cleaned, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) &&
                parsed >= MinPercent &&
                parsed <= MaxPercent)
            {
                sortedUnique.Add(parsed);
            }
        }

        return sortedUnique.Count == 0 ? Array.Empty<int>() : sortedUnique.ToArray();
    }
}

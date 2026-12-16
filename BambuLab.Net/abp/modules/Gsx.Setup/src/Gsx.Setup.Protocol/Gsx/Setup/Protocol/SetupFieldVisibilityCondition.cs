using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

public sealed class SetupFieldVisibilityCondition
{
    public string DependsOnFieldKey { get; set; } = string.Empty;

    public List<string> AllowedValues { get; set; } = new();

    public bool IsSatisfied(IReadOnlyDictionary<string, string?>? currentValues)
    {
        if (string.IsNullOrWhiteSpace(DependsOnFieldKey) || AllowedValues.Count == 0)
        {
            return true;
        }

        if (currentValues == null)
        {
            return false;
        }

        string? actualValue = null;
        foreach (var pair in currentValues)
        {
            if (string.Equals(pair.Key, DependsOnFieldKey, StringComparison.OrdinalIgnoreCase))
            {
                actualValue = pair.Value;
                break;
            }
        }

        if (actualValue == null)
        {
            return false;
        }

        return AllowedValues.Any(v => string.Equals(v, actualValue, StringComparison.OrdinalIgnoreCase));
    }
}

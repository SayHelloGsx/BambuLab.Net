using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace BambuLab.Sdk;

public static class Extensions
{
    public static T GetEnumValueOrDefault<T>(this string? value, T defaultValue) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        if (Enum.TryParse<T>(value.Trim(), true, out var result))
        {
            return result;
        }

        return defaultValue;
    }

    public static T? GetAttribute<T>(this Enum enumValue) where T : Attribute
    {
        var member = enumValue.GetType().GetMember(enumValue.ToString()).FirstOrDefault();
        return member?.GetCustomAttribute<T>();
    }

    public static IEnumerable<T> GetEnumValues<T>() where T : struct, Enum
    {
        return Enum.GetValues<T>();
    }

    public static NozzleTypeEnum ParseNozzleType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return NozzleTypeEnum.Unknown;
        }

        var normalized = raw.Trim().ToLowerInvariant();
        switch (normalized)
        {
            case "stainless_steel":
            case "stainlesssteel":
            case "high_flow_stainless_steel":
            case "hs00":
            case "hh00":
                return NozzleTypeEnum.StainlessSteel;
            case "hardened_steel":
            case "hardenedsteel":
            case "high_flow_hardened_steel":
            case "hs01":
            case "hh01":
                return NozzleTypeEnum.HardenedSteel;
            case "tungsten_carbide":
            case "tungstencarbide":
            case "high_flow_tungsten_carbide":
            case "hs05":
            case "hh05":
            case "hn05":
                return NozzleTypeEnum.TungstenCarbide;
            case "brass":
                return NozzleTypeEnum.Brass;
            case "e3d":
            case "e3d_high_flow":
                return NozzleTypeEnum.E3DHighFlow;
        }

        // Bambu 4-char nozzle type codes (e.g. HS00, HS01, HH01, HE01, HS05):
        // normalized[1] = flow type ('s' standard, 'h'/'e' high flow, 'u' TPU high flow);
        // normalized[2..4] = material ("00" stainless steel, "01" hardened steel, "05" tungsten carbide).
        if (normalized.Length >= 4)
        {
            if (normalized[1] == 'e')
            {
                return NozzleTypeEnum.E3DHighFlow;
            }

            return normalized.Substring(2, 2) switch
            {
                "00" => NozzleTypeEnum.StainlessSteel,
                "01" => NozzleTypeEnum.HardenedSteel,
                "05" => NozzleTypeEnum.TungstenCarbide,
                _ => NozzleTypeEnum.Unknown
            };
        }

        return NozzleTypeEnum.Unknown;
    }

    public static string GetDescription(this NozzleTypeEnum nozzleType) => nozzleType switch
    {
        NozzleTypeEnum.StainlessSteel => "stainless_steel",
        NozzleTypeEnum.HardenedSteel => "hardened_steel",
        NozzleTypeEnum.TungstenCarbide => "tungsten_carbide",
        NozzleTypeEnum.Brass => "brass",
        NozzleTypeEnum.E3DHighFlow => "e3d_high_flow",
        _ => string.Empty
    };

    /// <summary>
    /// Converts Bambu Lab raw 0..15 fan speed string/int into 0..100 percentage, matching ha-bambulab.
    /// </summary>
    public static int FanGearToPercentage(int rawGear)
    {
        if (rawGear <= 0)
        {
            return 0;
        }

        if (rawGear >= 15)
        {
            return 100;
        }

        return (int)Math.Round(rawGear / 15.0 * 100.0 / 10.0, MidpointRounding.AwayFromZero) * 10;
    }

    /// <summary>
    /// Converts 0..100 percentage into 0..255 PWM value used by Bambu M106 G-code commands.
    /// </summary>
    public static int PercentageToPwm255(int percent)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        return (int)Math.Round(clamped * 255.0 / 100.0, MidpointRounding.AwayFromZero);
    }
}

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

        return raw.Trim().ToLowerInvariant() switch
        {
            "stainless_steel" or "stainlesssteel" or "hs00" => NozzleTypeEnum.StainlessSteel,
            "hardened_steel" or "hardenedsteel" or "hh00" => NozzleTypeEnum.HardenedSteel,
            "tungsten_carbide" or "tungstencarbide" => NozzleTypeEnum.TungstenCarbide,
            "brass" => NozzleTypeEnum.Brass,
            "e3d" or "e3d_high_flow" => NozzleTypeEnum.E3DHighFlow,
            _ => NozzleTypeEnum.Unknown
        };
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

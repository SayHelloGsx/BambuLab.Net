using System;
using System.Collections.Generic;

namespace BambuLab.Sdk;

public enum FilamentEnum
{
    Unknown = 0,

    [FilamentInfo("GFL00", 190, 240, "PLA")]
    POLYLITE_PLA,

    [FilamentInfo("GFL01", 190, 240, "PLA")]
    POLYTERRA_PLA,

    [FilamentInfo("GFB00", 240, 280, "ABS")]
    BAMBU_ABS,

    [FilamentInfo("GFB01", 240, 280, "ASA")]
    BAMBU_ASA,

    [FilamentInfo("GFB02", 240, 280, "ABS-GF")]
    BAMBU_ABS_GF,

    [FilamentInfo("GFN03", 260, 290, "PA-CF")]
    BAMBU_PA_CF,

    [FilamentInfo("GFN04", 260, 290, "PAHT-CF")]
    BAMBU_PAHT_CF,

    [FilamentInfo("GFN05", 260, 290, "PA6-CF")]
    BAMBU_PA6_CF,

    [FilamentInfo("GFC00", 260, 280, "PC")]
    BAMBU_PC,

    [FilamentInfo("GFA00", 190, 240, "PLA")]
    BAMBU_PLA_Basic,

    [FilamentInfo("GFA01", 190, 240, "PLA")]
    BAMBU_PLA_Matte,

    [FilamentInfo("GFA02", 190, 240, "PLA")]
    BAMBU_PLA_Metal,

    [FilamentInfo("GFA05", 190, 240, "PLA")]
    BAMBU_PLA_Silk,

    [FilamentInfo("GFA07", 190, 240, "PLA")]
    BAMBU_PLA_Marble,

    [FilamentInfo("GFA08", 190, 240, "PLA")]
    BAMBU_PLA_Sparkle,

    [FilamentInfo("GFA09", 190, 240, "PLA")]
    BAMBU_PLA_Tough,

    [FilamentInfo("GFA11", 190, 240, "PLA-Aero")]
    BAMBU_PLA_Aero,

    [FilamentInfo("GFA50", 190, 240, "PLA-CF")]
    BAMBU_PLA_CF,

    [FilamentInfo("GFG00", 230, 260, "PETG")]
    BAMBU_PETG_Basic,

    [FilamentInfo("GFG01", 230, 260, "PETG")]
    BAMBU_PETG_Translucent,

    [FilamentInfo("GFG02", 230, 260, "PETG")]
    BAMBU_PETG_HF,

    [FilamentInfo("GFG50", 240, 270, "PETG-CF")]
    BAMBU_PETG_CF,

    [FilamentInfo("GFT01", 260, 290, "PET-CF")]
    BAMBU_PET_CF,

    [FilamentInfo("GFS01", 190, 250, "PA-S")]
    SUPPORT_G,

    [FilamentInfo("GFS00", 190, 250, "PLA-S")]
    SUPPORT_W,

    [FilamentInfo("GFS02", 190, 240, "PLA-S")]
    BAMBU_SUPPORT_PLA,

    [FilamentInfo("GFS03", 250, 280, "PA-S")]
    BAMBU_SUPPORT_PA_PET,

    [FilamentInfo("GFS04", 210, 240, "PVA")]
    BAMBU_PVA,

    [FilamentInfo("GFU00", 220, 240, "TPU-AMS")]
    BAMBU_TPU_FOR_AMS,

    [FilamentInfo("GFU01", 200, 250, "TPU")]
    BAMBU_TPU_95A,

    [FilamentInfo("GFU02", 200, 240, "TPU")]
    BAMBU_TPU_95A_HF,

    [FilamentInfo("GFB99", 240, 270, "ABS")]
    ABS,

    [FilamentInfo("GFB98", 240, 270, "ASA")]
    ASA,

    [FilamentInfo("GFN99", 270, 300, "PA")]
    PA,

    [FilamentInfo("GFN98", 270, 300, "PA-CF")]
    PA_CF,

    [FilamentInfo("GFC99", 260, 280, "PC")]
    PC,

    [FilamentInfo("GFG99", 220, 260, "PETG")]
    PETG,

    [FilamentInfo("GFG98", 230, 270, "PETG-CF")]
    PETG_CF,

    [FilamentInfo("GFL99", 190, 240, "PLA")]
    PLA,

    [FilamentInfo("GFL98", 190, 240, "PLA-CF")]
    PLA_CF,

    [FilamentInfo("GFS99", 190, 240, "PVA")]
    PVA,

    [FilamentInfo("GFU99", 200, 250, "TPU")]
    TPU
}

public sealed record FilamentCatalogEntry(
    FilamentEnum Filament,
    string TrayInfoIdx,
    string Name,
    string TrayType,
    int NozzleTempMin,
    int NozzleTempMax);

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

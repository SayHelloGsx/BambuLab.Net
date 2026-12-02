using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace BambuLab.Sdk.Packaging;

public sealed record ThreeMfFilamentRequirement(
    int Id,
    string Type,
    string ColorHex,
    float UsedGrams,
    float UsedMeters);

public sealed record ThreeMfPlateInfo(
    int PlateNumber,
    string Name,
    int EstimatedTimeSeconds,
    float TotalWeightGrams,
    bool HasGcode,
    byte[]? ThumbnailPng,
    IReadOnlyList<ThreeMfFilamentRequirement> Filaments);

public sealed record ThreeMfPackageSummary(
    IReadOnlyList<ThreeMfPlateInfo> Plates);

/// <summary>
/// Pure BCL (.NET ZipArchive + XDocument) reader for Bambu Studio / OrcaSlicer .3mf packages.
/// Extracts plate thumbnails ('Metadata/plate_X.png') and slice metadata ('Metadata/slice_info.config').
/// </summary>
public static class ThreeMfPackageReader
{
    public static async Task<ThreeMfPackageSummary> ReadAsync(Stream threeMfStream, CancellationToken cancellationToken = default)
    {
        using var archive = new ZipArchive(threeMfStream, ZipArchiveMode.Read, leaveOpen: true);

        var plateMeta = new Dictionary<int, (string Name, int PredictionSec, float WeightG, List<ThreeMfFilamentRequirement> Filaments)>();

        var sliceConfigEntry = archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName, "Metadata/slice_info.config", StringComparison.OrdinalIgnoreCase));

        if (sliceConfigEntry != null)
        {
            await using var configStream = sliceConfigEntry.Open();
            var xdoc = await XDocument.LoadAsync(configStream, LoadOptions.None, cancellationToken);

            foreach (var plateEl in xdoc.Descendants("plate"))
            {
                int plateIndex = 1;
                string plateName = string.Empty;
                int prediction = 0;
                float weight = 0f;

                foreach (var meta in plateEl.Elements("metadata"))
                {
                    var key = meta.Attribute("key")?.Value;
                    var val = meta.Attribute("value")?.Value ?? string.Empty;
                    switch (key)
                    {
                        case "index":
                            int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out plateIndex);
                            break;
                        case "plater_name":
                            plateName = val;
                            break;
                        case "prediction":
                            int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out prediction);
                            break;
                        case "weight":
                            float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out weight);
                            break;
                    }
                }

                var filaments = new List<ThreeMfFilamentRequirement>();
                foreach (var fil in plateEl.Elements("filament"))
                {
                    int.TryParse(fil.Attribute("id")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fid);
                    var fType = fil.Attribute("type")?.Value ?? string.Empty;
                    var fColor = fil.Attribute("color")?.Value ?? string.Empty;
                    float.TryParse(fil.Attribute("used_g")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var usedG);
                    float.TryParse(fil.Attribute("used_m")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var usedM);
                    filaments.Add(new ThreeMfFilamentRequirement(fid, fType, fColor, usedG, usedM));
                }

                plateMeta[plateIndex] = (plateName, prediction, weight, filaments);
            }
        }

        // Discover plate numbers from slice_info, gcode entries, or plate_N.png entries
        var plateNumbers = new SortedSet<int>(plateMeta.Keys);
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.StartsWith("Metadata/plate_", StringComparison.OrdinalIgnoreCase))
            {
                var suffix = entry.FullName.Substring("Metadata/plate_".Length);
                var dotIdx = suffix.IndexOf('.');
                if (dotIdx > 0 && int.TryParse(suffix.AsSpan(0, dotIdx), NumberStyles.Integer, CultureInfo.InvariantCulture, out var pNum))
                {
                    plateNumbers.Add(pNum);
                }
            }
        }

        if (plateNumbers.Count == 0)
        {
            plateNumbers.Add(1);
        }

        var results = new List<ThreeMfPlateInfo>(plateNumbers.Count);
        foreach (var plateNo in plateNumbers)
        {
            var gcodeExists = archive.Entries.Any(e =>
                string.Equals(e.FullName, $"Metadata/plate_{plateNo}.gcode", StringComparison.OrdinalIgnoreCase));

            var thumbEntry = archive.Entries.FirstOrDefault(e =>
                string.Equals(e.FullName, $"Metadata/plate_{plateNo}.png", StringComparison.OrdinalIgnoreCase));

            byte[]? pngBytes = null;
            if (thumbEntry != null)
            {
                await using var ts = thumbEntry.Open();
                using var ms = new MemoryStream();
                await ts.CopyToAsync(ms, cancellationToken);
                pngBytes = ms.ToArray();
            }

            if (plateMeta.TryGetValue(plateNo, out var meta))
            {
                results.Add(new ThreeMfPlateInfo(
                    plateNo,
                    string.IsNullOrWhiteSpace(meta.Name) ? $"Plate {plateNo}" : meta.Name,
                    meta.PredictionSec,
                    meta.WeightG,
                    gcodeExists,
                    pngBytes,
                    meta.Filaments));
            }
            else
            {
                results.Add(new ThreeMfPlateInfo(
                    plateNo,
                    $"Plate {plateNo}",
                    0,
                    0f,
                    gcodeExists,
                    pngBytes,
                    Array.Empty<ThreeMfFilamentRequirement>()));
            }
        }

        return new ThreeMfPackageSummary(results);
    }

    public static async Task<byte[]?> ExtractPlateThumbnailAsync(
        Stream threeMfStream,
        int plateNumber = 1,
        CancellationToken cancellationToken = default)
    {
        using var archive = new ZipArchive(threeMfStream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName, $"Metadata/plate_{plateNumber}.png", StringComparison.OrdinalIgnoreCase));

        if (entry == null)
        {
            return null;
        }

        await using var entryStream = entry.Open();
        using var ms = new MemoryStream();
        await entryStream.CopyToAsync(ms, cancellationToken);
        return ms.ToArray();
    }
}

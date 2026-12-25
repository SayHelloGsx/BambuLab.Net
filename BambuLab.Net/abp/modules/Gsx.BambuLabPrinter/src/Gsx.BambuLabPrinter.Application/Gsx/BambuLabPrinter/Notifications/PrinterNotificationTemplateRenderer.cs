using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Gsx.BambuLabPrinter.Localization;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Notifications;

public class PrinterNotificationTemplateRenderer : ITransientDependency
{
    public static readonly IReadOnlyList<string> SupportedPlaceholders = new[]
    {
        "{DeviceName}",
        "{Serial}",
        "{PreviousState}",
        "{CurrentState}",
        "{Stage}",
        "{FileName}",
        "{Progress}",
        "{Faults}",
        "{Time}"
    };

    private readonly IStringLocalizer<BambuLabPrinterResource> _localizer;

    public PrinterNotificationTemplateRenderer(IStringLocalizer<BambuLabPrinterResource> localizer)
    {
        _localizer = localizer;
    }

    public string GetStateDisplayName(PrinterNotificationTriggerState state) =>
        _localizer[$"Notification:State:{state}"];

    public string GetDefaultTemplate(PrinterNotificationTriggerState state) =>
        _localizer[$"Notification:DefaultTemplate:{state}"];

    public string LocalizeStateOrFallback(string? rawState, string fallback = "-")
    {
        if (string.IsNullOrWhiteSpace(rawState))
        {
            return fallback;
        }

        var trimmed = rawState.Trim();
        if (!int.TryParse(trimmed, out _) &&
            Enum.TryParse<PrinterNotificationTriggerState>(trimmed, ignoreCase: true, out var mapped) &&
            Enum.IsDefined(typeof(PrinterNotificationTriggerState), mapped))
        {
            return GetStateDisplayName(mapped);
        }

        return trimmed;
    }

    public string Render(
        string? customTemplate,
        PrinterNotificationTriggerState triggerState,
        string deviceName,
        string serial,
        string? previousState,
        string? currentState,
        string? stage,
        string? fileName,
        int? progressPercent,
        IReadOnlyList<string>? faultCodes,
        DateTime occurredAtUtc,
        TimeZoneInfo? timeZone = null)
    {
        var template = string.IsNullOrWhiteSpace(customTemplate)
            ? GetDefaultTemplate(triggerState)
            : customTemplate.Trim();

        var utc = occurredAtUtc.Kind == DateTimeKind.Local
            ? occurredAtUtc.ToUniversalTime()
            : DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
        var localTime = timeZone != null
            ? TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone)
            : utc.ToLocalTime();
        var localTimeText = localTime.ToString("yyyy-MM-dd HH:mm:ss");
        var progressText = progressPercent.HasValue ? $"{progressPercent.Value}%" : "-";
        var fileText = string.IsNullOrWhiteSpace(fileName) ? "-" : fileName!;
        var prevText = LocalizeStateOrFallback(previousState, "-");
        var currText = string.IsNullOrWhiteSpace(currentState)
            ? GetStateDisplayName(triggerState)
            : LocalizeStateOrFallback(currentState, GetStateDisplayName(triggerState));
        var stageText = string.IsNullOrWhiteSpace(stage) ? "-" : stage!;
        var faultsText = faultCodes is { Count: > 0 } ? string.Join(", ", faultCodes) : "-";

        var result = template;
        result = result.Replace("{DeviceName}", deviceName, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{Serial}", serial, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{PreviousState}", prevText, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{CurrentState}", currText, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{Stage}", stageText, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{FileName}", fileText, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{Progress}", progressText, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{Faults}", faultsText, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{Time}", localTimeText, StringComparison.OrdinalIgnoreCase);
        return result;
    }

    public static string? SerializeParameters(IDictionary<string, string>? parameters)
    {
        if (parameters == null || parameters.Count == 0)
        {
            return null;
        }

        var cleaned = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, val) in parameters)
        {
            if (!string.IsNullOrWhiteSpace(key) && val != null)
            {
                cleaned[key.Trim()] = val.Trim();
            }
        }

        return cleaned.Count == 0 ? null : JsonSerializer.Serialize(cleaned);
    }

    public static Dictionary<string, string> DeserializeParameters(string? parametersJson)
    {
        if (string.IsNullOrWhiteSpace(parametersJson))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(parametersJson);
            return parsed != null
                ? new Dictionary<string, string>(parsed, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}

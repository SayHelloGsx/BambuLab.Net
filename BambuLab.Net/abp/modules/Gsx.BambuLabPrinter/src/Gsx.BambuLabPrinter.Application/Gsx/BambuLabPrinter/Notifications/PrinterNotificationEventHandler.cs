using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BambuLab.Sdk;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Events;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Localization;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Gsx.BambuLabPrinter.Notifications;

public class PrinterNotificationEventHandler :
    IDistributedEventHandler<PrinterStatusChangedEto>,
    IDistributedEventHandler<PrinterProgressReachedEto>,
    IDistributedEventHandler<PrinterOnlineStateChangedEto>,
    IDistributedEventHandler<PrinterHmsFaultEto>,
    ITransientDependency
{
    private readonly IDeviceRepository _deviceRepository;
    private readonly IBambuNotificationProviderResolver _providerResolver;
    private readonly PrinterNotificationTemplateRenderer _templateRenderer;
    private readonly ICurrentTenant _currentTenant;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ISettingProvider _settingProvider;
    private readonly IOptions<AbpLocalizationOptions> _localizationOptions;
    private readonly ILogger<PrinterNotificationEventHandler> _logger;

    public PrinterNotificationEventHandler(
        IDeviceRepository deviceRepository,
        IBambuNotificationProviderResolver providerResolver,
        PrinterNotificationTemplateRenderer templateRenderer,
        ICurrentTenant currentTenant,
        IUnitOfWorkManager unitOfWorkManager,
        ISettingProvider settingProvider,
        IOptions<AbpLocalizationOptions> localizationOptions,
        ILogger<PrinterNotificationEventHandler> logger)
    {
        _deviceRepository = deviceRepository;
        _providerResolver = providerResolver;
        _templateRenderer = templateRenderer;
        _currentTenant = currentTenant;
        _unitOfWorkManager = unitOfWorkManager;
        _settingProvider = settingProvider;
        _localizationOptions = localizationOptions;
        _logger = logger;
    }

    public virtual async Task HandleEventAsync(PrinterStatusChangedEto eventData)
    {
        // Suppress initial baseline state report (UNKNOWN -> X) and intra-state stage updates (X -> X)
        if (string.IsNullOrWhiteSpace(eventData.PreviousGcodeState) ||
            string.Equals(eventData.PreviousGcodeState, nameof(GcodeStateEnum.UNKNOWN), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(eventData.PreviousGcodeState, eventData.CurrentGcodeState, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!TryMapGcodeState(eventData.CurrentGcodeState, out var triggerState))
        {
            return;
        }

        await DispatchRulesAsync(
            eventData.TenantId,
            eventData.DeviceId,
            eventData.OwnerId,
            eventData.DeviceName,
            eventData.Serial,
            triggerState,
            previousState: eventData.PreviousGcodeState,
            currentState: eventData.CurrentGcodeState,
            currentStage: eventData.CurrentStage,
            fileName: eventData.FileName,
            progressPercent: eventData.ProgressPercent,
            faultCodes: Array.Empty<string>(),
            occurredAtUtc: NormalizeUtc(eventData.OccurredAtUtc));
    }

    public virtual async Task HandleEventAsync(PrinterOnlineStateChangedEto eventData)
    {
        var triggerState = eventData.IsOnline
            ? PrinterNotificationTriggerState.Online
            : PrinterNotificationTriggerState.Offline;

        await DispatchRulesAsync(
            eventData.TenantId,
            eventData.DeviceId,
            eventData.OwnerId,
            eventData.DeviceName,
            eventData.Serial,
            triggerState,
            previousState: eventData.IsOnline ? "Offline" : "Online",
            currentState: eventData.IsOnline ? "Online" : "Offline",
            currentStage: "-",
            fileName: null,
            progressPercent: null,
            faultCodes: Array.Empty<string>(),
            occurredAtUtc: NormalizeUtc(eventData.OccurredAtUtc));
    }

    public virtual async Task HandleEventAsync(PrinterHmsFaultEto eventData)
    {
        if (eventData.FaultCodes == null || eventData.FaultCodes.Count == 0)
        {
            return;
        }

        await DispatchRulesAsync(
            eventData.TenantId,
            eventData.DeviceId,
            eventData.OwnerId,
            eventData.DeviceName,
            eventData.Serial,
            PrinterNotificationTriggerState.HmsFault,
            previousState: "-",
            currentState: "HmsFault",
            currentStage: "-",
            fileName: null,
            progressPercent: null,
            faultCodes: eventData.FaultCodes,
            occurredAtUtc: NormalizeUtc(eventData.OccurredAtUtc));
    }

    public virtual async Task HandleEventAsync(PrinterProgressReachedEto eventData)
    {
        if (eventData.ProgressPercent <= 0 ||
            eventData.ProgressPercent <= eventData.PreviousProgressPercent)
        {
            return;
        }

        await DispatchRulesAsync(
            eventData.TenantId,
            eventData.DeviceId,
            eventData.OwnerId,
            eventData.DeviceName,
            eventData.Serial,
            PrinterNotificationTriggerState.PrintProgress,
            previousState: string.IsNullOrWhiteSpace(eventData.CurrentGcodeState)
                ? nameof(GcodeStateEnum.RUNNING)
                : eventData.CurrentGcodeState,
            currentState: nameof(PrinterNotificationTriggerState.PrintProgress),
            currentStage: string.IsNullOrWhiteSpace(eventData.CurrentStage) ? "-" : eventData.CurrentStage,
            fileName: eventData.FileName,
            progressPercent: eventData.ProgressPercent,
            faultCodes: Array.Empty<string>(),
            occurredAtUtc: NormalizeUtc(eventData.OccurredAtUtc),
            ruleFilter: rule =>
            {
                var thresholds = rule.GetProgressThresholdPercentages();
                return thresholds.Count > 0 &&
                       thresholds.Any(t => t > eventData.PreviousProgressPercent && t <= eventData.ProgressPercent);
            });
    }

    private async Task DispatchRulesAsync(
        Guid? tenantId,
        Guid deviceId,
        Guid ownerId,
        string deviceName,
        string serial,
        PrinterNotificationTriggerState triggerState,
        string previousState,
        string currentState,
        string currentStage,
        string? fileName,
        int? progressPercent,
        IReadOnlyList<string> faultCodes,
        DateTime occurredAtUtc,
        Func<DeviceNotificationRule, bool>? ruleFilter = null)
    {
        List<DeviceNotificationRule> rules;
        string? defaultLanguage = null;
        string? configuredTimeZone = null;
        using (_currentTenant.Change(tenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            rules = await _deviceRepository.GetEnabledNotificationRulesAsync(deviceId, triggerState);
            if (ruleFilter != null && rules.Count > 0)
            {
                rules = rules.FindAll(r => ruleFilter(r));
            }

            if (rules.Count > 0 && rules.Exists(r => !IsUsableCultureName(r.CultureName)))
            {
                defaultLanguage = await _settingProvider.GetOrNullAsync(LocalizationSettingNames.DefaultLanguage);
            }

            if (rules.Count > 0 && rules.Exists(r => !r.IsAllDay && string.IsNullOrWhiteSpace(r.TimeZoneId)))
            {
                configuredTimeZone = await _settingProvider.GetOrNullAsync(TimingSettingNames.TimeZone);
            }

            await uow.CompleteAsync();
        }

        if (rules.Count == 0)
        {
            return;
        }

        using var tenantScope = _currentTenant.Change(tenantId);

        foreach (var rule in rules)
        {
            var effectiveTimeZone = ResolveRuleTimeZone(rule.TimeZoneId, configuredTimeZone);
            var ruleLocalTime = ConvertUtcToTimeZone(occurredAtUtc, effectiveTimeZone);
            if (!rule.IsActiveAt(ruleLocalTime))
            {
                _logger.LogDebug(
                    "Skipping printer notification rule {RuleId} ({ProviderName}) on device {DeviceId}: event time {LocalTime} ({TimeZoneId}) does not match active schedule Cron '{ActiveScheduleCron}'.",
                    rule.Id,
                    rule.ProviderName,
                    deviceId,
                    ruleLocalTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    effectiveTimeZone.Id,
                    rule.ActiveScheduleCron);
                continue;
            }

            var provider = _providerResolver.Find(rule.ProviderName);
            if (provider == null)
            {
                _logger.LogWarning(
                    "Skipping printer notification rule {RuleId} on device {DeviceId}: provider '{ProviderName}' is not registered.",
                    rule.Id,
                    deviceId,
                    rule.ProviderName);
                continue;
            }

            using var cultureScope = UseNotificationCulture(rule.CultureName, defaultLanguage);
            var stateDisplayName = _templateRenderer.GetStateDisplayName(triggerState);

            string? renderedContent = null;
            if (provider.SupportsCustomContent)
            {
                renderedContent = _templateRenderer.Render(
                    rule.CustomTemplate,
                    triggerState,
                    deviceName,
                    serial,
                    previousState,
                    currentState,
                    currentStage,
                    fileName,
                    progressPercent,
                    faultCodes,
                    occurredAtUtc,
                    !string.IsNullOrWhiteSpace(rule.TimeZoneId) ? effectiveTimeZone : null);
            }

            var context = new PrinterNotificationContext
            {
                TenantId = tenantId,
                DeviceId = deviceId,
                OwnerId = ownerId,
                DeviceName = deviceName,
                Serial = serial,
                TriggerState = triggerState,
                TriggerStateDisplayName = stateDisplayName,
                PreviousState = previousState,
                CurrentState = currentState,
                CurrentStage = currentStage,
                FileName = fileName,
                ProgressPercent = progressPercent,
                FaultCodes = faultCodes,
                OccurredAtUtc = occurredAtUtc,
                IsTest = false,
                CultureName = GetEffectiveCultureName(),
                CustomTemplate = provider.SupportsCustomContent ? rule.CustomTemplate : null,
                RenderedContent = renderedContent,
                Parameters = PrinterNotificationTemplateRenderer.DeserializeParameters(rule.ParametersJson)
            };

            try
            {
                await provider.SendAsync(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send printer notification via provider '{ProviderName}' for device {Serial} ({DeviceId}) on state {TriggerState}.",
                    provider.Name,
                    serial,
                    deviceId,
                    triggerState);
            }
        }
    }

    private static bool TryMapGcodeState(string? rawGcodeState, out PrinterNotificationTriggerState triggerState)
    {
        triggerState = default;
        if (string.IsNullOrWhiteSpace(rawGcodeState) ||
            !Enum.TryParse<GcodeStateEnum>(rawGcodeState, ignoreCase: true, out var parsed))
        {
            return false;
        }

        switch (parsed)
        {
            case GcodeStateEnum.PREPARE:
                triggerState = PrinterNotificationTriggerState.Prepare;
                return true;
            case GcodeStateEnum.RUNNING:
                triggerState = PrinterNotificationTriggerState.Running;
                return true;
            case GcodeStateEnum.PAUSE:
                triggerState = PrinterNotificationTriggerState.Pause;
                return true;
            case GcodeStateEnum.FINISH:
                triggerState = PrinterNotificationTriggerState.Finish;
                return true;
            case GcodeStateEnum.FAILED:
                triggerState = PrinterNotificationTriggerState.Failed;
                return true;
            case GcodeStateEnum.IDLE:
                triggerState = PrinterNotificationTriggerState.Idle;
                return true;
            default:
                return false;
        }
    }

    private IDisposable? UseNotificationCulture(string? ruleCultureName, string? defaultLanguage)
    {
        if (!string.IsNullOrWhiteSpace(ruleCultureName))
        {
            var normalized = ruleCultureName.Trim();
            try
            {
                return CultureHelper.Use(normalized, normalized);
            }
            catch (CultureNotFoundException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Notification rule culture '{RuleCultureName}' is not a valid culture; falling back to default language.",
                    ruleCultureName);
            }
        }

        var (culture, uiCulture) = ResolveNotificationCultureNames(defaultLanguage);
        if (string.IsNullOrWhiteSpace(culture))
        {
            return null;
        }

        try
        {
            return CultureHelper.Use(culture, uiCulture);
        }
        catch (CultureNotFoundException ex)
        {
            _logger.LogWarning(
                ex,
                "Configured notification default language '{DefaultLanguage}' is not a valid culture; falling back to current culture.",
                defaultLanguage);
            return null;
        }
    }

    private (string? Culture, string? UiCulture) ResolveNotificationCultureNames(string? defaultLanguage)
    {
        if (!string.IsNullOrWhiteSpace(defaultLanguage))
        {
            var parts = defaultLanguage.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length >= 2)
            {
                return (parts[0], parts[1]);
            }

            if (parts.Length == 1)
            {
                return (parts[0], parts[0]);
            }
        }

        var languages = _localizationOptions.Value.Languages;
        if (languages.Count > 0)
        {
            var primary = languages[0];
            var culture = primary.CultureName;
            var uiCulture = string.IsNullOrWhiteSpace(primary.UiCultureName) ? culture : primary.UiCultureName;
            return (culture, uiCulture);
        }

        return (null, null);
    }

    private static bool IsUsableCultureName(string? cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName))
        {
            return false;
        }

        try
        {
            var culture = CultureInfo.GetCultureInfo(cultureName.Trim());
            return !string.IsNullOrWhiteSpace(culture.Name);
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private static string? GetEffectiveCultureName()
    {
        var uiCulture = CultureInfo.CurrentUICulture.Name;
        if (!string.IsNullOrWhiteSpace(uiCulture))
        {
            return uiCulture;
        }

        var culture = CultureInfo.CurrentCulture.Name;
        return string.IsNullOrWhiteSpace(culture) ? null : culture;
    }

    private TimeZoneInfo ResolveRuleTimeZone(string? ruleTimeZoneId, string? configuredTimeZone)
    {
        if (!string.IsNullOrWhiteSpace(ruleTimeZoneId))
        {
            var tzId = ruleTimeZoneId.Trim();
            if (TimeZoneInfo.TryFindSystemTimeZoneById(tzId, out var ruleTz))
            {
                return ruleTz;
            }

            _logger.LogWarning(
                "Notification rule timezone '{RuleTimeZoneId}' could not be resolved; falling back to default timezone.",
                ruleTimeZoneId);
        }

        if (!string.IsNullOrWhiteSpace(configuredTimeZone))
        {
            var tzId = configuredTimeZone.Trim();
            if (TimeZoneInfo.TryFindSystemTimeZoneById(tzId, out var configuredTz))
            {
                return configuredTz;
            }

            _logger.LogWarning(
                "Configured timezone '{ConfiguredTimeZone}' could not be resolved; falling back to host local timezone.",
                configuredTimeZone);
        }

        return TimeZoneInfo.Local;
    }

    private static DateTime ConvertUtcToTimeZone(DateTime occurredAtUtc, TimeZoneInfo timeZone)
    {
        var utc = NormalizeUtc(occurredAtUtc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone);
    }

    private static DateTime NormalizeUtc(DateTime dt) =>
        dt.Kind == DateTimeKind.Local ? dt.ToUniversalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
}

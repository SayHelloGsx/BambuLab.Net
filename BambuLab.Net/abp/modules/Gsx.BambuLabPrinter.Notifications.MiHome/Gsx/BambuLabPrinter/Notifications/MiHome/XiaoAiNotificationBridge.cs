using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.MiHome;
using Gsx.MiHome.Integration;
using Gsx.MiHome.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;

namespace Gsx.BambuLabPrinter.Notifications.MiHome;

[DependsOn(
    typeof(BambuLabPrinterApplicationModule),
    typeof(MiHomeApplicationContractsModule)
)]
public class BambuLabPrinterNotificationsMiHomeModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.TryAddEnumerable(
            ServiceDescriptor.Transient<IBambuNotificationProvider, XiaoAiNotificationProvider>());
    }
}

[ExposeServices(typeof(IBambuNotificationProvider), typeof(XiaoAiNotificationProvider))]
public class XiaoAiNotificationProvider : IBambuNotificationProvider, ITransientDependency
{
    public const string ProviderName = "XiaoAi";
    public const string SpeakerIdsParameterKey = "SpeakerIds";

    private readonly IMiHomeVoiceIntegrationService _voiceIntegrationService;
    private readonly IStringLocalizer<MiHomeResource> _miHomeLocalizer;
    private readonly ICurrentTenant _currentTenant;

    public XiaoAiNotificationProvider(
        IMiHomeVoiceIntegrationService voiceIntegrationService,
        IStringLocalizer<MiHomeResource> miHomeLocalizer,
        ICurrentTenant currentTenant)
    {
        _voiceIntegrationService = voiceIntegrationService;
        _miHomeLocalizer = miHomeLocalizer;
        _currentTenant = currentTenant;
    }

    public virtual string Name => ProviderName;

    public virtual bool SupportsCustomContent => true;

    public virtual IReadOnlyList<NotificationProviderParameterDescriptor> ParameterDescriptors =>
        Array.Empty<NotificationProviderParameterDescriptor>();

    public virtual string GetDisplayName(IStringLocalizer localizer) =>
        _miHomeLocalizer["Notification:Provider:XiaoAi"];

    public virtual string? GetDescription(IStringLocalizer localizer) =>
        _miHomeLocalizer["Notification:Provider:XiaoAiDesc"];

    public virtual async Task<IReadOnlyList<NotificationProviderParameterDto>> GetParametersAsync(
        Guid ownerId,
        IStringLocalizer defaultLocalizer,
        CancellationToken cancellationToken = default)
    {
        var targets = await _voiceIntegrationService.GetAvailableTargetsForOwnerAsync(
            _currentTenant.Id,
            ownerId,
            cancellationToken);

        var statusOnline = _miHomeLocalizer["Common:Online"].Value;
        var statusOffline = _miHomeLocalizer["Common:Offline"].Value;

        var options = targets.Select(t => new NotificationProviderParameterOptionDto
        {
            Value = t.SpeakerId.ToString(),
            Label = $"{t.Name} ({(t.IsOnline ? statusOnline : statusOffline)})"
        }).ToList();

        return new[]
        {
            new NotificationProviderParameterDto
            {
                Key = SpeakerIdsParameterKey,
                DisplayName = _miHomeLocalizer["Notification:Param:SpeakerIds"].Value,
                IsRequired = true,
                IsSecret = false,
                InputType = "multiselect",
                Options = options,
                EmptyOptionsHint = _miHomeLocalizer["Notification:Param:SpeakerIdsEmptyHint"].Value
            }
        };
    }

    public virtual async Task SendAsync(
        PrinterNotificationContext context,
        CancellationToken cancellationToken = default)
    {
        var speakerIds = ParseSpeakerIds(context.Parameters);
        if (speakerIds.Count == 0)
        {
            throw new BusinessException(MiHomeErrorCodes.Speakers.NotSelected);
        }

        var rawContent = string.IsNullOrWhiteSpace(context.RenderedContent)
            ? $"{context.DeviceName}，{context.TriggerStateDisplayName}"
            : context.RenderedContent!;

        var speechText = context.IsTest
            ? $"{_miHomeLocalizer["Notification:TestPrefix"].Value}{rawContent}"
            : rawContent;

        await _voiceIntegrationService.SpeakToTargetsAsync(
            new MiHomeVoiceBroadcastInputDto
            {
                TenantId = context.TenantId,
                OwnerId = context.OwnerId,
                SpeakerIds = speakerIds,
                Text = speechText,
                ThrowOnAnyFailure = context.IsTest
            },
            cancellationToken);
    }

    public static List<Guid> ParseSpeakerIds(IReadOnlyDictionary<string, string>? parameters)
    {
        var list = new List<Guid>();
        if (parameters == null)
        {
            return list;
        }

        string? raw = null;
        foreach (var kv in parameters)
        {
            if (string.Equals(kv.Key, SpeakerIdsParameterKey, StringComparison.OrdinalIgnoreCase))
            {
                raw = kv.Value;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return list;
        }

        foreach (var token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(token, out var parsed) && !list.Contains(parsed))
            {
                list.Add(parsed);
            }
        }

        return list;
    }
}

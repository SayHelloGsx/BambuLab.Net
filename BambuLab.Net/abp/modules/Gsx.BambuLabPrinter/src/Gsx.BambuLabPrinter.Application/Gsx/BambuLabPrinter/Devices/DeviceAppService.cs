using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Http;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Permissions;
using Gsx.BambuLabPrinter.Runtime;
using Gsx.BambuLabPrinter.Security;
using Gsx.BambuLabPrinter.Users;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Timing;

namespace Gsx.BambuLabPrinter.Devices;

[Authorize(BambuLabPrinterPermissions.Devices.Default)]
[RemoteService(false)]
public class DeviceAppService : BambuLabPrinterAppServiceBase, IDeviceAppService
{
    protected IDeviceRepository DeviceRepository { get; }
    protected IBambuLabAccountRepository AccountRepository { get; }
    protected DeviceManager DeviceManager { get; }
    protected IBambuLabPrinterUserLookupService UserLookupService { get; }
    protected IBambuCredentialProtector CredentialProtector { get; }
    protected BambuResourceAccessChecker AccessChecker { get; }
    protected IBambuCloudClientFactory CloudClientFactory { get; }
    protected IPrinterSessionManager SessionManager { get; }

    protected IBambuNotificationProviderResolver NotificationProviderResolver =>
        LazyServiceProvider.LazyGetRequiredService<IBambuNotificationProviderResolver>();

    protected PrinterNotificationTemplateRenderer NotificationTemplateRenderer =>
        LazyServiceProvider.LazyGetRequiredService<PrinterNotificationTemplateRenderer>();

    protected IPrinterLedAutoOffScheduler LedAutoOffScheduler =>
        LazyServiceProvider.LazyGetRequiredService<IPrinterLedAutoOffScheduler>();

    private static readonly PrinterNotificationTriggerState[] OrderedTriggerStates =
    {
        PrinterNotificationTriggerState.Prepare,
        PrinterNotificationTriggerState.Running,
        PrinterNotificationTriggerState.PrintProgress,
        PrinterNotificationTriggerState.Pause,
        PrinterNotificationTriggerState.Finish,
        PrinterNotificationTriggerState.Failed,
        PrinterNotificationTriggerState.Idle,
        PrinterNotificationTriggerState.Online,
        PrinterNotificationTriggerState.Offline,
        PrinterNotificationTriggerState.HmsFault
    };

    public DeviceAppService(
        IDeviceRepository deviceRepository,
        IBambuLabAccountRepository accountRepository,
        DeviceManager deviceManager,
        IBambuLabPrinterUserLookupService userLookupService,
        IBambuCredentialProtector credentialProtector,
        BambuResourceAccessChecker accessChecker,
        IBambuCloudClientFactory cloudClientFactory,
        IPrinterSessionManager sessionManager)
    {
        DeviceRepository = deviceRepository;
        AccountRepository = accountRepository;
        DeviceManager = deviceManager;
        UserLookupService = userLookupService;
        CredentialProtector = credentialProtector;
        AccessChecker = accessChecker;
        CloudClientFactory = cloudClientFactory;
        SessionManager = sessionManager;
    }

    public virtual async Task<DeviceDto> GetAsync(Guid id)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        var dto = ObjectMapper.Map<Device, DeviceDto>(device);
        await EnrichDeviceDtosAsync(new[] { (device, dto) }, ct);
        return dto;
    }

    public virtual async Task<PagedResultDto<DeviceDto>> GetListAsync(DeviceGetListInput input)
    {
        var ct = CancellationTokenProvider.Token;
        var effectiveOwnerId = await AccessChecker.ResolveEffectiveDeviceOwnerFilterAsync(input.OwnerId);

        var totalCount = await DeviceRepository.GetCountAsync(
            effectiveOwnerId,
            input.AccountId,
            input.ConnectionMode,
            input.Filter,
            ct);

        var devices = await DeviceRepository.GetListAsync(
            effectiveOwnerId,
            input.AccountId,
            input.ConnectionMode,
            input.Filter,
            input.Sorting,
            input.MaxResultCount,
            input.SkipCount,
            ct);

        var dtos = ObjectMapper.Map<List<Device>, List<DeviceDto>>(devices);
        await EnrichDeviceDtosAsync(devices.Zip(dtos, (d, dto) => (d, dto)).ToList(), ct);

        return new PagedResultDto<DeviceDto>(totalCount, dtos);
    }

    public virtual async Task<List<DeviceFromCloudDto>> GetCloudDevicesAsync(Guid accountId)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await AccountRepository.GetAsync(accountId, cancellationToken: ct);
        await AccessChecker.EnsureAccountAccessAsync(account);

        using var cloud = await CreateAuthenticatedCloudClientAsync(account, ct);
        var boundDevices = await cloud.GetBoundDevicesAsync(ct);

        var existingDevices = await DeviceRepository.GetListAsync(accountId: account.Id, cancellationToken: ct);
        var importedSerials = existingDevices.Select(d => d.Serial).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return boundDevices.Select(d => new DeviceFromCloudDto
        {
            Serial = d.DevId,
            Name = d.Name,
            ModelName = d.DevModelName,
            ProductName = d.DevProductName,
            Online = d.Online,
            PrintStatus = d.PrintStatus,
            AlreadyImported = importedSerials.Contains(d.DevId)
        }).ToList();
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Create)]
    public virtual async Task<List<DeviceDto>> ImportFromCloudAsync(ImportCloudDevicesDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await AccountRepository.GetAsync(input.AccountId, cancellationToken: ct);
        await AccessChecker.EnsureAccountAccessAsync(account);

        using var cloud = await CreateAuthenticatedCloudClientAsync(account, ct);
        var boundBySerial = (await cloud.GetBoundDevicesAsync(ct))
            .ToDictionary(d => d.DevId, StringComparer.OrdinalIgnoreCase);

        var created = new List<Device>();
        foreach (var item in input.Items)
        {
            if (!boundBySerial.TryGetValue(item.Serial.Trim(), out var cloudDevice))
            {
                throw new BusinessException(BambuLabPrinterErrorCodes.Devices.NotFoundFromCloud)
                    .WithData("Serial", item.Serial);
            }

            var encryptedCode = CredentialProtector.Encrypt(cloudDevice.DevAccessCode) ?? CredentialProtector.Encrypt("00000000")!;
            var device = await DeviceManager.CreateCloudDeviceAsync(
                account,
                cloudDevice.DevId,
                string.IsNullOrWhiteSpace(cloudDevice.Name) ? cloudDevice.DevId : cloudDevice.Name,
                cloudDevice.DevModelName,
                cloudDevice.DevProductName,
                encryptedCode,
                item.LanIpAddress,
                item.AutoConnect,
                ct);

            created.Add(device);
        }

        await DeviceRepository.InsertManyAsync(created, autoSave: true, cancellationToken: ct);
        var dtos = ObjectMapper.Map<List<Device>, List<DeviceDto>>(created);
        await EnrichDeviceDtosAsync(created.Zip(dtos, (d, dto) => (d, dto)).ToList(), ct);
        return dtos;
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Create)]
    public virtual async Task<DeviceDto> CreateLanDeviceAsync(CreateLanDeviceDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var ownerId = AccessChecker.GetRequiredCurrentUserId();
        await UserLookupService.FindByIdAsync(ownerId, ct);

        var encryptedCode = CredentialProtector.Encrypt(input.AccessCode.Trim())!;
        var device = await DeviceManager.CreateLanDeviceAsync(
            ownerId,
            input.Serial,
            input.Name,
            input.ModelName,
            input.ProductName,
            input.IpAddress,
            encryptedCode,
            input.AutoConnect,
            ct);

        await DeviceRepository.InsertAsync(device, autoSave: true, cancellationToken: ct);
        var dto = ObjectMapper.Map<Device, DeviceDto>(device);
        await EnrichDeviceDtosAsync(new[] { (device, dto) }, ct);
        return dto;
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Update)]
    public virtual async Task<DeviceDto> UpdateAsync(Guid id, UpdateDeviceDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        device.ConcurrencyStamp = input.ConcurrencyStamp;
        device.SetName(input.Name);
        device.SetEnabled(input.IsEnabled);
        device.SetAutoConnect(input.AutoConnect);

        await DeviceRepository.UpdateAsync(device, autoSave: true, cancellationToken: ct);

        if (!device.IsEnabled)
        {
            LedAutoOffScheduler.CancelDevicePending(device.TenantId, device.Id);
            await SessionManager.DisconnectDeviceAsync(device.TenantId, device.Id, ct);
        }

        var dto = ObjectMapper.Map<Device, DeviceDto>(device);
        await EnrichDeviceDtosAsync(new[] { (device, dto) }, ct);
        return dto;
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Update)]
    public virtual async Task<DeviceDto> ConfigureConnectionAsync(Guid id, ConfigureDeviceConnectionDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        var encryptedAccessCode = !string.IsNullOrWhiteSpace(input.AccessCode)
            ? CredentialProtector.Encrypt(input.AccessCode.Trim())
            : device.EncryptedAccessCode;

        device.ConcurrencyStamp = input.ConcurrencyStamp;
        device.ConfigureConnection(input.ConnectionMode, input.IpAddress, encryptedAccessCode);

        await DeviceRepository.UpdateAsync(device, autoSave: true, cancellationToken: ct);
        await SessionManager.DisconnectDeviceAsync(device.TenantId, device.Id, ct);

        var dto = ObjectMapper.Map<Device, DeviceDto>(device);
        await EnrichDeviceDtosAsync(new[] { (device, dto) }, ct);
        return dto;
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Update)]
    public virtual async Task<DeviceDto> SyncFromCloudAsync(Guid id, ConcurrencyStampInputDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        if (!device.AccountId.HasValue)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.CloudAccountRequired);
        }

        var account = await AccountRepository.GetAsync(device.AccountId.Value, cancellationToken: ct);
        using var cloud = await CreateAuthenticatedCloudClientAsync(account, ct);
        var bound = await cloud.GetBoundDevicesAsync(ct);
        var matched = bound.FirstOrDefault(x => string.Equals(x.DevId, device.Serial, StringComparison.OrdinalIgnoreCase));

        if (matched == null)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.NotFoundFromCloud)
                .WithData("Serial", device.Serial);
        }

        device.ConcurrencyStamp = input.ConcurrencyStamp;
        device.UpdateCloudSyncInfo(matched.Name, matched.DevModelName, matched.DevProductName, CredentialProtector.Encrypt(matched.DevAccessCode));

        await DeviceRepository.UpdateAsync(device, autoSave: true, cancellationToken: ct);
        var dto = ObjectMapper.Map<Device, DeviceDto>(device);
        await EnrichDeviceDtosAsync(new[] { (device, dto) }, ct);
        return dto;
    }

    public virtual async Task<DeviceNotificationSettingsDto> GetNotificationSettingsAsync(Guid id)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, includeDetails: true, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        return await BuildNotificationSettingsDtoAsync(device, ct);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Update)]
    public virtual async Task<DeviceNotificationSettingsDto> UpdateNotificationSettingsAsync(
        Guid id,
        UpdateDeviceNotificationSettingsDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, includeDetails: true, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        var currentCultureName = GetCurrentCultureName();
        var isOwner = CurrentUser.Id.HasValue && CurrentUser.Id.Value == device.OwnerId;
        var existingRules = device.NotificationRules ?? Array.Empty<DeviceNotificationRule>();
        var fallbackOwnerCultureName = !isOwner
            ? existingRules.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.CultureName))?.CultureName
            : null;
        var fallbackOwnerTimeZoneId = !isOwner
            ? existingRules.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.TimeZoneId))?.TimeZoneId
            : null;
        string? serverDefaultTimeZoneId = null;

        var specs = new List<DeviceNotificationRuleSpec>();
        foreach (var item in input.Rules ?? Enumerable.Empty<UpsertDeviceNotificationRuleDto>())
        {
            var provider = NotificationProviderResolver.GetRequired(item.ProviderName);
            var effectiveTemplate = provider.SupportsCustomContent ? item.CustomTemplate : null;
            var parametersJson = PrinterNotificationTemplateRenderer.SerializeParameters(item.Parameters);
            var resolvedCultureName = ResolveRuleCultureNameForUpsert(
                item.CultureName,
                item.TriggerState,
                provider.Name,
                isOwner,
                existingRules,
                fallbackOwnerCultureName,
                currentCultureName);

            string? resolvedTimeZoneId = null;
            if (!string.IsNullOrWhiteSpace(item.ActiveScheduleCron))
            {
                serverDefaultTimeZoneId ??= await ResolveServerDefaultTimeZoneIdAsync();
                resolvedTimeZoneId = ResolveRuleTimeZoneIdForUpsert(
                    item.TimeZoneId,
                    item.TriggerState,
                    provider.Name,
                    isOwner,
                    existingRules,
                    fallbackOwnerTimeZoneId,
                    serverDefaultTimeZoneId);
            }

            string? resolvedProgressThresholds = null;
            if (item.TriggerState == PrinterNotificationTriggerState.PrintProgress)
            {
                if (item.ProgressThresholds is { Count: > 0 })
                {
                    if (!PrintProgressThresholdHelper.TryNormalize(item.ProgressThresholds, out _, out resolvedProgressThresholds))
                    {
                        throw new BusinessException(BambuLabPrinterErrorCodes.Devices.InvalidNotificationProgressThresholds);
                    }
                }
                else if (item.IsEnabled)
                {
                    throw new BusinessException(BambuLabPrinterErrorCodes.Devices.InvalidNotificationProgressThresholds);
                }
            }

            specs.Add(new DeviceNotificationRuleSpec(
                item.TriggerState,
                provider.Name,
                item.IsEnabled,
                effectiveTemplate,
                parametersJson,
                resolvedCultureName,
                item.ActiveScheduleCron,
                resolvedTimeZoneId,
                resolvedProgressThresholds));
        }

        if (!string.Equals(device.ConcurrencyStamp, input.ConcurrencyStamp, StringComparison.Ordinal))
        {
            throw new AbpDbConcurrencyException("The device has been modified by another user or process.");
        }

        device.ConcurrencyStamp = input.ConcurrencyStamp;
        if (input.EnableAutoConnect == true && device.IsEnabled)
        {
            device.SetAutoConnect(true);
        }

        device.SetNotificationRules(specs, () => GuidGenerator.Create());

        await DeviceRepository.UpdateAsync(device, autoSave: true, cancellationToken: ct);
        return await BuildNotificationSettingsDtoAsync(device, ct);
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Update)]
    public virtual async Task SendTestNotificationAsync(Guid id, SendTestDeviceNotificationDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, includeDetails: false, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        var provider = NotificationProviderResolver.GetRequired(input.ProviderName);
        var telemetry = await SessionManager.GetLatestTelemetryAsync(device, connectIfIdle: false, ct);

        var nowUtc = Clock.Now.ToUniversalTime();
        var sampleFile = !string.IsNullOrWhiteSpace(telemetry.SubtaskName)
            ? telemetry.SubtaskName
            : (!string.IsNullOrWhiteSpace(telemetry.FileName) ? telemetry.FileName : "sample_benchy.3mf");
        int sampleProgress;
        if (input.TriggerState == PrinterNotificationTriggerState.PrintProgress &&
            PrintProgressThresholdHelper.TryNormalize(input.ProgressThresholds, out var normalizedThresholds, out _) &&
            normalizedThresholds.Count > 0)
        {
            sampleProgress = normalizedThresholds[0];
        }
        else
        {
            sampleProgress = telemetry.ProgressPercent ?? 68;
        }
        var sampleStage = !string.IsNullOrWhiteSpace(telemetry.CurrentStage) && telemetry.CurrentStage != "UNKNOWN"
            ? telemetry.CurrentStage
            : "PRINTING";
        var samplePrevState = !string.IsNullOrWhiteSpace(telemetry.GcodeState) && telemetry.GcodeState != "UNKNOWN"
            ? telemetry.GcodeState
            : "RUNNING";
        var sampleCurrState = input.TriggerState.ToString();
        var sampleFaults = input.TriggerState == PrinterNotificationTriggerState.HmsFault
            ? (telemetry.HmsAlerts.Count > 0
                ? telemetry.HmsAlerts.Select(a => a.Code).ToList()
                : new List<string> { "HMS_0700_0100_0001_0001" })
            : new List<string>();

        string? renderedContent = null;
        if (provider.SupportsCustomContent)
        {
            renderedContent = NotificationTemplateRenderer.Render(
                input.CustomTemplate,
                input.TriggerState,
                device.Name,
                device.Serial,
                samplePrevState,
                sampleCurrState,
                sampleStage,
                sampleFile,
                sampleProgress,
                sampleFaults,
                nowUtc);
        }

        var context = new PrinterNotificationContext
        {
            TenantId = device.TenantId,
            DeviceId = device.Id,
            OwnerId = device.OwnerId,
            DeviceName = device.Name,
            Serial = device.Serial,
            TriggerState = input.TriggerState,
            TriggerStateDisplayName = NotificationTemplateRenderer.GetStateDisplayName(input.TriggerState),
            PreviousState = samplePrevState,
            CurrentState = sampleCurrState,
            CurrentStage = sampleStage,
            FileName = sampleFile,
            ProgressPercent = sampleProgress,
            FaultCodes = sampleFaults,
            OccurredAtUtc = nowUtc,
            IsTest = true,
            CultureName = GetCurrentCultureName(),
            CustomTemplate = provider.SupportsCustomContent ? input.CustomTemplate : null,
            RenderedContent = renderedContent,
            Parameters = input.Parameters != null
                ? new Dictionary<string, string>(input.Parameters, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        };

        await provider.SendAsync(context, ct);
    }

    private async Task<DeviceNotificationSettingsDto> BuildNotificationSettingsDtoAsync(
        Device device,
        CancellationToken cancellationToken)
    {
        var providers = new List<NotificationProviderDto>();
        foreach (var p in NotificationProviderResolver.GetAll())
        {
            var parameters = await p.GetParametersAsync(device.OwnerId, L, cancellationToken);
            providers.Add(new NotificationProviderDto
            {
                Name = p.Name,
                DisplayName = p.GetDisplayName(L),
                Description = p.GetDescription(L),
                SupportsCustomContent = p.SupportsCustomContent,
                Parameters = parameters.ToList()
            });
        }

        var states = OrderedTriggerStates
            .Select(s => new NotificationTriggerStateMetadataDto
            {
                State = s,
                StateCode = s.ToString(),
                DisplayName = NotificationTemplateRenderer.GetStateDisplayName(s),
                DefaultTemplate = NotificationTemplateRenderer.GetDefaultTemplate(s)
            })
            .ToList();

        var rules = (device.NotificationRules ?? Array.Empty<DeviceNotificationRule>())
            .OrderBy(r => r.TriggerState)
            .ThenBy(r => r.ProviderName, StringComparer.OrdinalIgnoreCase)
            .Select(r => new DeviceNotificationRuleDto
            {
                Id = r.Id,
                TriggerState = r.TriggerState,
                ProviderName = r.ProviderName,
                IsEnabled = r.IsEnabled,
                CustomTemplate = r.CustomTemplate,
                CultureName = r.CultureName,
                ActiveScheduleCron = r.ActiveScheduleCron,
                TimeZoneId = r.TimeZoneId,
                ProgressThresholds = r.GetProgressThresholdPercentages().ToList(),
                Parameters = PrinterNotificationTemplateRenderer.DeserializeParameters(r.ParametersJson)
            })
            .ToList();

        return new DeviceNotificationSettingsDto
        {
            DeviceId = device.Id,
            DeviceName = device.Name,
            Serial = device.Serial,
            IsDeviceEnabled = device.IsEnabled,
            AutoConnect = device.AutoConnect,
            ServerTimeZoneId = await ResolveServerDefaultTimeZoneIdAsync(),
            ConcurrencyStamp = device.ConcurrencyStamp,
            AvailableProviders = providers,
            AvailableStates = states,
            TemplatePlaceholders = PrinterNotificationTemplateRenderer.SupportedPlaceholders.ToList(),
            Rules = rules
        };
    }

    [Authorize(BambuLabPrinterPermissions.Devices.Delete)]
    public virtual async Task DeleteAsync(Guid id)
    {
        var ct = CancellationTokenProvider.Token;
        var device = await DeviceRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureDeviceAccessAsync(device);

        LedAutoOffScheduler.CancelDevicePending(device.TenantId, device.Id);
        await SessionManager.DisconnectDeviceAsync(device.TenantId, device.Id, ct);
        await DeviceRepository.DeleteAsync(device, cancellationToken: ct);
    }

    private async Task<BambuLabCloudRequester> CreateAuthenticatedCloudClientAsync(BambuLabAccount account, CancellationToken cancellationToken)
    {
        var cloud = CloudClientFactory.Create(account.CloudType);
        try
        {
            var access = CredentialProtector.Decrypt(account.EncryptedAccessToken);
            var refresh = CredentialProtector.Decrypt(account.EncryptedRefreshToken);
            if (!string.IsNullOrWhiteSpace(access))
            {
                var ok = await cloud.TryLoginAsync(new AccessTokenData
                {
                    AccessToken = access!,
                    RefreshToken = refresh ?? string.Empty,
                    MqttUserName = account.UserName,
                    ExpiresAtUtc = account.TokenExpiresAtUtc.HasValue
                        ? new DateTimeOffset(DateTime.SpecifyKind(account.TokenExpiresAtUtc.Value, DateTimeKind.Utc))
                        : null
                });
                if (ok)
                {
                    return cloud;
                }
            }

            if (account.LoginMethod == BambuAccountLoginMethod.Password)
            {
                var plainPw = CredentialProtector.Decrypt(account.EncryptedPassword);
                if (!string.IsNullOrWhiteSpace(plainPw))
                {
                    var reLogin = await cloud.LoginWithPasswordAsync(account.Account, plainPw!, autoRequestEmailCodeWhenRequired: false, cancellationToken);
                    if (reLogin.IsSuccess && reLogin.TokenData != null)
                    {
                        account.UpdateCloudSession(
                            account.LoginMethod,
                            CredentialProtector.Encrypt(reLogin.TokenData.AccessToken)!,
                            CredentialProtector.Encrypt(reLogin.TokenData.RefreshToken),
                            reLogin.TokenData.GetExpireOn().UtcDateTime,
                            string.IsNullOrWhiteSpace(reLogin.TokenData.GetUserName()) ? account.UserName : reLogin.TokenData.GetUserName());
                        await AccountRepository.UpdateAsync(account, autoSave: true, cancellationToken: cancellationToken);
                        return cloud;
                    }
                }
            }

            throw new BusinessException(BambuLabPrinterErrorCodes.Accounts.SessionExpired);
        }
        catch
        {
            cloud.Dispose();
            throw;
        }
    }

    private async Task EnrichDeviceDtosAsync(IReadOnlyList<(Device Entity, DeviceDto Dto)> pairs, CancellationToken cancellationToken)
    {
        if (pairs.Count == 0)
        {
            return;
        }

        var accountIds = pairs
            .Where(p => p.Entity.AccountId.HasValue)
            .Select(p => p.Entity.AccountId!.Value)
            .Distinct()
            .ToList();

        var accountMap = new Dictionary<Guid, string>();
        if (accountIds.Count > 0)
        {
            var accounts = await AccountRepository.GetListAsync(p => accountIds.Contains(p.Id), cancellationToken: cancellationToken);
            foreach (var acc in accounts)
            {
                accountMap[acc.Id] = acc.Account;
            }
        }

        foreach (var (entity, dto) in pairs)
        {
            if (entity.AccountId.HasValue && accountMap.TryGetValue(entity.AccountId.Value, out var accName))
            {
                dto.AccountName = accName;
            }

            var telemetry = await SessionManager.GetLatestTelemetryAsync(entity, connectIfIdle: false, cancellationToken);
            dto.SessionState = telemetry.SessionState;
            dto.IsMqttConnected = telemetry.IsMqttConnected;
            dto.IsPrinterOnline = telemetry.IsPrinterOnline;
            dto.LastReportAtUtc = telemetry.LastReportAtUtc;
            dto.CurrentGcodeState = telemetry.GcodeState;
            dto.CurrentProgressPercent = telemetry.ProgressPercent;
            dto.RemainingMinutes = telemetry.RemainingMinutes;
            dto.SupportsDualExtruder = telemetry.SupportsDualExtruder;
            dto.ActiveExtruderIndex = telemetry.ActiveExtruderIndex;
            dto.NozzleTemperature = telemetry.NozzleTemp;
            dto.LeftNozzleTemperature = telemetry.LeftNozzleTemp;
            dto.BedTemperature = telemetry.BedTemp;
        }
    }

    private static string? ResolveRuleCultureNameForUpsert(
        string? explicitCultureName,
        PrinterNotificationTriggerState triggerState,
        string providerName,
        bool isOwner,
        ICollection<DeviceNotificationRule> existingRules,
        string? fallbackOwnerCultureName,
        string? currentCultureName)
    {
        if (!string.IsNullOrWhiteSpace(explicitCultureName))
        {
            return CultureInfo.GetCultureInfo(explicitCultureName.Trim()).Name;
        }

        if (isOwner)
        {
            return currentCultureName;
        }

        var matchingExisting = existingRules.FirstOrDefault(r =>
            r.TriggerState == triggerState &&
            string.Equals(r.ProviderName, providerName, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(matchingExisting?.CultureName))
        {
            return matchingExisting.CultureName;
        }

        return !string.IsNullOrWhiteSpace(fallbackOwnerCultureName)
            ? fallbackOwnerCultureName
            : currentCultureName;
    }

    private async Task<string> ResolveServerDefaultTimeZoneIdAsync()
    {
        var configured = await SettingProvider.GetOrNullAsync(TimingSettingNames.TimeZone);
        if (!string.IsNullOrWhiteSpace(configured) &&
            NotificationScheduleCronHelper.IsValidTimeZoneId(configured, out var validConfigured))
        {
            return validConfigured;
        }

        var localTz = TimeZoneInfo.Local;
        if (localTz.HasIanaId)
        {
            return localTz.Id;
        }

        if (TimeZoneInfo.TryConvertWindowsIdToIanaId(localTz.Id, out var ianaId) &&
            !string.IsNullOrWhiteSpace(ianaId))
        {
            return ianaId;
        }

        return localTz.Id;
    }

    private static string? ResolveRuleTimeZoneIdForUpsert(
        string? explicitTimeZoneId,
        PrinterNotificationTriggerState triggerState,
        string providerName,
        bool isOwner,
        ICollection<DeviceNotificationRule> existingRules,
        string? fallbackOwnerTimeZoneId,
        string serverDefaultTimeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(explicitTimeZoneId))
        {
            return explicitTimeZoneId.Trim();
        }

        var matchingExisting = existingRules.FirstOrDefault(r =>
            r.TriggerState == triggerState &&
            string.Equals(r.ProviderName, providerName, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(matchingExisting?.TimeZoneId))
        {
            return matchingExisting.TimeZoneId;
        }

        if (!isOwner && !string.IsNullOrWhiteSpace(fallbackOwnerTimeZoneId))
        {
            return fallbackOwnerTimeZoneId;
        }

        return serverDefaultTimeZoneId;
    }

    private static string? GetCurrentCultureName()
    {
        var uiCulture = CultureInfo.CurrentUICulture.Name;
        if (!string.IsNullOrWhiteSpace(uiCulture))
        {
            return uiCulture;
        }

        var culture = CultureInfo.CurrentCulture.Name;
        return string.IsNullOrWhiteSpace(culture) ? null : culture;
    }
}

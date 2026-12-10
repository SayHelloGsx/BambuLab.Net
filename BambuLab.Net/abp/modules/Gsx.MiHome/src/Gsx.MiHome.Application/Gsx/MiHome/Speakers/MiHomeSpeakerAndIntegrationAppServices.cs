using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.Integration;
using Gsx.MiHome.Permissions;
using Gsx.MiHome.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using MiHome.Sdk;
using MiHome.Sdk.Http;
using MiHome.Sdk.Spec;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace Gsx.MiHome.Speakers;

[Authorize(MiHomePermissions.Speakers.Default)]
[RemoteService(false)]
public class MiHomeSpeakerAppService : MiHomeAppServiceBase, IMiHomeSpeakerAppService
{
    private readonly IMiHomeAccountRepository _accountRepository;
    private readonly IMiHomeSpeakerRepository _speakerRepository;
    private readonly MiHomeSpeakerManager _speakerManager;
    private readonly MiHomeResourceAccessChecker _accessChecker;
    private readonly MiHomeSessionManager _sessionManager;
    private readonly IMiHomeCloudClient _cloudClient;
    private readonly IMiotSpecClient _miotSpecClient;
    private readonly ILogger<MiHomeSpeakerAppService> _logger;

    public MiHomeSpeakerAppService(
        IMiHomeAccountRepository accountRepository,
        IMiHomeSpeakerRepository speakerRepository,
        MiHomeSpeakerManager speakerManager,
        MiHomeResourceAccessChecker accessChecker,
        MiHomeSessionManager sessionManager,
        IMiHomeCloudClient cloudClient,
        IMiotSpecClient miotSpecClient,
        ILogger<MiHomeSpeakerAppService> logger)
    {
        _accountRepository = accountRepository;
        _speakerRepository = speakerRepository;
        _speakerManager = speakerManager;
        _accessChecker = accessChecker;
        _sessionManager = sessionManager;
        _cloudClient = cloudClient;
        _miotSpecClient = miotSpecClient;
        _logger = logger;
    }

    [Authorize(MiHomePermissions.Speakers.Sync)]
    public virtual async Task<SyncMiHomeSpeakersResultDto> SyncFromCloudAsync(SyncMiHomeSpeakersInputDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await _accountRepository.GetAsync(input.AccountId, cancellationToken: ct);
        await _accessChecker.EnsureAccountAccessAsync(account);

        var cloudDevices = await ExecuteWithAutoRefreshAsync(
            account,
            session => _cloudClient.GetDevicesAsync(session, ct),
            ct);

        var added = 0;
        var updated = 0;
        var touched = new List<MiHomeSpeaker>();

        foreach (var dev in cloudDevices)
        {
            if (string.IsNullOrWhiteSpace(dev.Did))
            {
                continue;
            }

            var isCandidate = _miotSpecClient.IsLikelySpeakerCandidate(dev.Model, dev.Name);
            MiotSpecTtsAction? ttsSpec = null;

            if (isCandidate || input.IncludeAllDevices)
            {
                try
                {
                    ttsSpec = await _miotSpecClient.ResolveXiaoAiTtsActionAsync(dev.Model, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Failed to resolve MIoT-Spec for model '{Model}' (DID={Did}); falling back to default TTS SIID/AIID.",
                        dev.Model,
                        dev.Did);
                }
            }

            // Include device if it has a resolved play-text action, matches XiaoAi speaker heuristic, or user opted in all devices
            if (!isCandidate && ttsSpec == null && !input.IncludeAllDevices)
            {
                continue;
            }

            var existing = await _speakerRepository.FindByOwnerAndDidAsync(account.OwnerId, dev.Did, ct);
            if (existing != null)
            {
                existing.UpdateFromCloudSync(
                    account.Id,
                    dev.Name,
                    dev.Model,
                    dev.IsOnline,
                    ttsSpec?.ServiceIid,
                    ttsSpec?.ActionIid);
                await _speakerRepository.UpdateAsync(existing, autoSave: false, cancellationToken: ct);
                touched.Add(existing);
                updated++;
            }
            else
            {
                var created = await _speakerManager.CreateAsync(
                    account.OwnerId,
                    account.Id,
                    dev.Did,
                    dev.Name,
                    dev.Model,
                    ttsSpec?.ServiceIid ?? MiHomeSpeakerConsts.DefaultTtsSiid,
                    ttsSpec?.ActionIid ?? MiHomeSpeakerConsts.DefaultTtsAiid,
                    dev.IsOnline,
                    isEnabled: true,
                    ct);
                await _speakerRepository.InsertAsync(created, autoSave: false, cancellationToken: ct);
                touched.Add(created);
                added++;
            }
        }

        if (CurrentUnitOfWork != null)
        {
            await CurrentUnitOfWork.SaveChangesAsync(ct);
        }

        var dtos = ObjectMapper.Map<List<MiHomeSpeaker>, List<MiHomeSpeakerDto>>(touched);
        foreach (var dto in dtos)
        {
            dto.AccountDisplayName = account.DisplayName;
        }

        return new SyncMiHomeSpeakersResultDto
        {
            TotalCloudDevices = cloudDevices.Count,
            AddedCount = added,
            UpdatedCount = updated,
            Speakers = dtos
        };
    }

    public virtual async Task<MiHomeSpeakerDto> GetAsync(Guid id)
    {
        var ct = CancellationTokenProvider.Token;
        var speaker = await _speakerRepository.GetAsync(id, cancellationToken: ct);
        await _accessChecker.EnsureSpeakerAccessAsync(speaker);

        var dto = ObjectMapper.Map<MiHomeSpeaker, MiHomeSpeakerDto>(speaker);
        var account = await _accountRepository.FindAsync(speaker.AccountId, cancellationToken: ct);
        dto.AccountDisplayName = account?.DisplayName;
        return dto;
    }

    public virtual async Task<PagedResultDto<MiHomeSpeakerDto>> GetListAsync(MiHomeSpeakerGetListInput input)
    {
        var ct = CancellationTokenProvider.Token;
        var effectiveOwnerId = await _accessChecker.ResolveEffectiveSpeakerOwnerFilterAsync(input.OwnerId);

        var totalCount = await _speakerRepository.GetCountAsync(
            effectiveOwnerId,
            input.AccountId,
            input.IsEnabled,
            input.Filter,
            ct);

        var items = await _speakerRepository.GetListAsync(
            effectiveOwnerId,
            input.AccountId,
            input.IsEnabled,
            input.Filter,
            input.Sorting,
            input.MaxResultCount,
            input.SkipCount,
            ct);

        var dtos = ObjectMapper.Map<List<MiHomeSpeaker>, List<MiHomeSpeakerDto>>(items);
        var accountIds = items.Select(x => x.AccountId).Distinct().ToList();
        if (accountIds.Count > 0)
        {
            var accountNames = new Dictionary<Guid, string>();
            foreach (var accId in accountIds)
            {
                var acc = await _accountRepository.FindAsync(accId, cancellationToken: ct);
                if (acc != null)
                {
                    accountNames[accId] = acc.DisplayName;
                }
            }

            foreach (var dto in dtos)
            {
                if (accountNames.TryGetValue(dto.AccountId, out var name))
                {
                    dto.AccountDisplayName = name;
                }
            }
        }

        return new PagedResultDto<MiHomeSpeakerDto>(totalCount, dtos);
    }

    [Authorize(MiHomePermissions.Speakers.Update)]
    public virtual async Task<MiHomeSpeakerDto> UpdateAsync(Guid id, UpdateMiHomeSpeakerDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var speaker = await _speakerRepository.GetAsync(id, cancellationToken: ct);
        await _accessChecker.EnsureSpeakerAccessAsync(speaker);

        speaker.ConcurrencyStamp = input.ConcurrencyStamp;
        speaker.SetName(input.Name);
        speaker.SetTtsAction(input.TtsSiid, input.TtsAiid);
        speaker.SetEnabled(input.IsEnabled);

        await _speakerRepository.UpdateAsync(speaker, autoSave: true, cancellationToken: ct);

        var dto = ObjectMapper.Map<MiHomeSpeaker, MiHomeSpeakerDto>(speaker);
        var account = await _accountRepository.FindAsync(speaker.AccountId, cancellationToken: ct);
        dto.AccountDisplayName = account?.DisplayName;
        return dto;
    }

    [Authorize(MiHomePermissions.Speakers.Speak)]
    public virtual async Task SpeakAsync(Guid id, SpeakMiHomeTextInputDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var speaker = await _speakerRepository.GetAsync(id, cancellationToken: ct);
        await _accessChecker.EnsureSpeakerAccessAsync(speaker);

        var account = await _accountRepository.GetAsync(speaker.AccountId, cancellationToken: ct);
        var cleanText = NormalizeSpeechText(input.Text);

        try
        {
            await ExecuteWithAutoRefreshAsync(
                account,
                session => _cloudClient.CallActionAsync(
                    session,
                    speaker.Did,
                    speaker.TtsSiid,
                    speaker.TtsAiid,
                    new object[] { cleanText },
                    ct),
                ct);
        }
        catch (BusinessException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new BusinessException(MiHomeErrorCodes.Speakers.SpeakFailed)
                .WithData("Reason", ex.Message);
        }
    }

    [Authorize(MiHomePermissions.Speakers.Delete)]
    public virtual async Task DeleteAsync(Guid id)
    {
        var ct = CancellationTokenProvider.Token;
        var speaker = await _speakerRepository.GetAsync(id, cancellationToken: ct);
        await _accessChecker.EnsureSpeakerAccessAsync(speaker);
        await _speakerRepository.DeleteAsync(speaker, cancellationToken: ct);
    }

    public static string NormalizeSpeechText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        // Strip all symbols/brackets/spaces unsupported by XiaoAi TTS; keep only letters, digits, commas, and periods.
        var sb = new System.Text.StringBuilder(raw.Length);
        char? lastPunct = null;

        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastPunct = null;
            }
            else if (ch is '，' or ',' or '。' or '.')
            {
                if (sb.Length == 0 || lastPunct.HasValue)
                {
                    continue;
                }

                sb.Append(ch);
                lastPunct = ch;
            }
        }

        if (sb.Length > MiHomeSpeakerConsts.MaxSpeechTextLength)
        {
            sb.Length = MiHomeSpeakerConsts.MaxSpeechTextLength;
        }

        return sb.ToString();
    }

    private async Task<T> ExecuteWithAutoRefreshAsync<T>(
        MiHomeAccount account,
        Func<MiHomeSession, Task<T>> operation,
        CancellationToken ct)
    {
        var session = await _sessionManager.GetActiveSessionAsync(account, forceRefresh: false, ct);
        try
        {
            return await operation(session);
        }
        catch (MiHomeCloudException ex) when (ex.IsAuthExpired && !string.IsNullOrWhiteSpace(account.EncryptedPassToken))
        {
            var refreshed = await _sessionManager.GetActiveSessionAsync(account, forceRefresh: true, ct);
            return await operation(refreshed);
        }
    }
}

[RemoteService(false)]
public class MiHomeVoiceIntegrationService : MiHomeAppServiceBase, IMiHomeVoiceIntegrationService
{
    private readonly IMiHomeAccountRepository _accountRepository;
    private readonly IMiHomeSpeakerRepository _speakerRepository;
    private readonly MiHomeSessionManager _sessionManager;
    private readonly IMiHomeCloudClient _cloudClient;
    private readonly ILogger<MiHomeVoiceIntegrationService> _logger;

    public MiHomeVoiceIntegrationService(
        IMiHomeAccountRepository accountRepository,
        IMiHomeSpeakerRepository speakerRepository,
        MiHomeSessionManager sessionManager,
        IMiHomeCloudClient cloudClient,
        ILogger<MiHomeVoiceIntegrationService> logger)
    {
        _accountRepository = accountRepository;
        _speakerRepository = speakerRepository;
        _sessionManager = sessionManager;
        _cloudClient = cloudClient;
        _logger = logger;
    }

    public virtual async Task<List<MiHomeVoiceTargetDto>> GetAvailableTargetsForOwnerAsync(
        Guid? tenantId,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        using (CurrentTenant.Change(tenantId))
        {
            var speakers = await _speakerRepository.GetListAsync(
                ownerId: ownerId,
                isEnabled: true,
                sorting: "name asc",
                cancellationToken: cancellationToken);

            return speakers.Select(s => new MiHomeVoiceTargetDto
            {
                SpeakerId = s.Id,
                Name = s.Name,
                Model = s.Model,
                Did = s.Did,
                IsOnline = s.IsOnline
            }).ToList();
        }
    }

    public virtual async Task<MiHomeVoiceBroadcastResultDto> SpeakToTargetsAsync(
        MiHomeVoiceBroadcastInputDto input,
        CancellationToken cancellationToken = default)
    {
        if (input.SpeakerIds == null || input.SpeakerIds.Count == 0)
        {
            throw new BusinessException(MiHomeErrorCodes.Speakers.NotSelected);
        }

        var cleanText = MiHomeSpeakerAppService.NormalizeSpeechText(input.Text);
        if (string.IsNullOrWhiteSpace(cleanText))
        {
            return new MiHomeVoiceBroadcastResultDto();
        }

        using (CurrentTenant.Change(input.TenantId))
        {
            var speakers = await _speakerRepository.GetByIdsAsync(input.SpeakerIds, cancellationToken);
            var authorized = speakers
                .Where(s => s.OwnerId == input.OwnerId && s.IsEnabled)
                .ToList();

            if (authorized.Count == 0)
            {
                throw new BusinessException(MiHomeErrorCodes.Speakers.NotAvailable);
            }

            var result = new MiHomeVoiceBroadcastResultDto
            {
                TotalTargets = authorized.Count
            };

            var accountCache = new Dictionary<Guid, MiHomeAccount>();

            foreach (var speaker in authorized)
            {
                try
                {
                    if (!accountCache.TryGetValue(speaker.AccountId, out var account))
                    {
                        var loaded = await _accountRepository.FindAsync(speaker.AccountId, cancellationToken: cancellationToken);
                        if (loaded == null)
                        {
                            throw new BusinessException(MiHomeErrorCodes.Accounts.SessionExpired);
                        }

                        account = loaded;
                        accountCache[speaker.AccountId] = account;
                    }

                    var session = await _sessionManager.GetActiveSessionAsync(account, forceRefresh: false, cancellationToken);
                    try
                    {
                        await _cloudClient.CallActionAsync(
                            session,
                            speaker.Did,
                            speaker.TtsSiid,
                            speaker.TtsAiid,
                            new object[] { cleanText },
                            cancellationToken);
                    }
                    catch (MiHomeCloudException ex) when (ex.IsAuthExpired && !string.IsNullOrWhiteSpace(account.EncryptedPassToken))
                    {
                        var refreshed = await _sessionManager.GetActiveSessionAsync(account, forceRefresh: true, cancellationToken);
                        await _cloudClient.CallActionAsync(
                            refreshed,
                            speaker.Did,
                            speaker.TtsSiid,
                            speaker.TtsAiid,
                            new object[] { cleanText },
                            cancellationToken);
                    }

                    result.SucceededCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "XiaoAi voice broadcast failed on speaker {SpeakerName} ({Did}, SpeakerId={SpeakerId}).",
                        speaker.Name,
                        speaker.Did,
                        speaker.Id);

                    result.Failures.Add(new MiHomeVoiceBroadcastFailureDto
                    {
                        SpeakerId = speaker.Id,
                        SpeakerName = speaker.Name,
                        ErrorMessage = ex.Message
                    });
                }
            }

            if (input.ThrowOnAnyFailure && result.Failures.Count > 0)
            {
                var summary = string.Join("; ", result.Failures.Select(f => $"{f.SpeakerName}: {f.ErrorMessage}"));
                throw new BusinessException(MiHomeErrorCodes.Speakers.SpeakFailed)
                    .WithData("Reason", summary);
            }

            return result;
        }
    }
}

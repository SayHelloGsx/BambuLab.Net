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

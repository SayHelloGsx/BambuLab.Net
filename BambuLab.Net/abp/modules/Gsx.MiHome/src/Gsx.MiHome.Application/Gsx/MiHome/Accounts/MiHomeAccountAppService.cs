using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Gsx.MiHome.Permissions;
using Gsx.MiHome.Security;
using Gsx.MiHome.Speakers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using MiHome.Sdk;
using MiHome.Sdk.Crypto;
using MiHome.Sdk.Http;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Caching;

namespace Gsx.MiHome.Accounts;

[CacheName("MiHomeQrLoginTicket")]
public class MiHomeQrLoginCacheItem
{
    public Guid? TenantId { get; set; }
    public Guid OwnerId { get; set; }
    public string QrImageUrl { get; set; } = string.Empty;
    public string LoginUrl { get; set; } = string.Empty;
    public string LongPollUrl { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}

[Authorize(MiHomePermissions.Accounts.Default)]
[RemoteService(false)]
public class MiHomeAccountAppService : MiHomeAppServiceBase, IMiHomeAccountAppService
{
    private readonly IMiHomeAccountRepository _accountRepository;
    private readonly IMiHomeSpeakerRepository _speakerRepository;
    private readonly MiHomeAccountManager _accountManager;
    private readonly IMiHomeCredentialProtector _credentialProtector;
    private readonly MiHomeResourceAccessChecker _accessChecker;
    private readonly IMiHomePassportClient _passportClient;
    private readonly IMiHomeCloudClient _cloudClient;
    private readonly IDistributedCache<MiHomeQrLoginCacheItem> _qrTicketCache;

    public MiHomeAccountAppService(
        IMiHomeAccountRepository accountRepository,
        IMiHomeSpeakerRepository speakerRepository,
        MiHomeAccountManager accountManager,
        IMiHomeCredentialProtector credentialProtector,
        MiHomeResourceAccessChecker accessChecker,
        IMiHomePassportClient passportClient,
        IMiHomeCloudClient cloudClient,
        IDistributedCache<MiHomeQrLoginCacheItem> qrTicketCache)
    {
        _accountRepository = accountRepository;
        _speakerRepository = speakerRepository;
        _accountManager = accountManager;
        _credentialProtector = credentialProtector;
        _accessChecker = accessChecker;
        _passportClient = passportClient;
        _cloudClient = cloudClient;
        _qrTicketCache = qrTicketCache;
    }

    [Authorize(MiHomePermissions.Accounts.Create)]
    public virtual async Task<StartMiHomeQrLoginOutputDto> StartQrLoginAsync()
    {
        var ct = CancellationTokenProvider.Token;
        var ownerId = _accessChecker.GetRequiredCurrentUserId();

        MiHomeQrLoginTicket ticket;
        try
        {
            ticket = await _passportClient.StartQrLoginAsync(ct);
        }
        catch (Exception ex)
        {
            throw new BusinessException(MiHomeErrorCodes.Accounts.LoginFailed)
                .WithData("Reason", ex.Message);
        }

        var ticketId = GuidGenerator.Create().ToString("N");
        var cacheItem = new MiHomeQrLoginCacheItem
        {
            TenantId = CurrentTenant.Id,
            OwnerId = ownerId,
            QrImageUrl = ticket.QrImageUrl,
            LoginUrl = ticket.LoginUrl,
            LongPollUrl = ticket.LongPollUrl,
            DeviceId = ticket.DeviceId,
            TimeoutSeconds = ticket.TimeoutSeconds,
            ExpiresAtUtc = ticket.ExpiresAtUtc
        };

        await _qrTicketCache.SetAsync(
            ticketId,
            cacheItem,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Math.Max(ticket.TimeoutSeconds + 30, 120))
            },
            token: ct);

        return new StartMiHomeQrLoginOutputDto
        {
            TicketId = ticketId,
            QrImageUrl = ticket.QrImageUrl,
            LoginUrl = ticket.LoginUrl,
            TimeoutSeconds = ticket.TimeoutSeconds,
            ExpiresAtUtc = ticket.ExpiresAtUtc
        };
    }

    [Authorize(MiHomePermissions.Accounts.Create)]
    public virtual async Task<PollMiHomeQrLoginResultDto> PollQrLoginAsync(PollMiHomeQrLoginInputDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var currentUserId = _accessChecker.GetRequiredCurrentUserId();

        var cached = await _qrTicketCache.GetAsync(input.TicketId, token: ct);
        if (cached == null || cached.TenantId != CurrentTenant.Id || cached.OwnerId != currentUserId)
        {
            return new PollMiHomeQrLoginResultDto
            {
                Status = MiHomeQrLoginPollStatus.Expired,
                ErrorMessage = L[MiHomeErrorCodes.Accounts.QrTicketExpired]
            };
        }

        var ticket = new MiHomeQrLoginTicket
        {
            QrImageUrl = cached.QrImageUrl,
            LoginUrl = cached.LoginUrl,
            LongPollUrl = cached.LongPollUrl,
            DeviceId = cached.DeviceId,
            TimeoutSeconds = cached.TimeoutSeconds,
            ExpiresAtUtc = cached.ExpiresAtUtc
        };

        var pollResult = await _passportClient.PollQrLoginAsync(ticket, TimeSpan.FromSeconds(8), ct);
        if (pollResult.Status == MiHomeQrPollStatus.Pending)
        {
            return new PollMiHomeQrLoginResultDto
            {
                Status = MiHomeQrLoginPollStatus.Pending
            };
        }

        await _qrTicketCache.RemoveAsync(input.TicketId, token: ct);

        if (pollResult.Status == MiHomeQrPollStatus.Expired)
        {
            return new PollMiHomeQrLoginResultDto
            {
                Status = MiHomeQrLoginPollStatus.Expired,
                ErrorMessage = pollResult.ErrorMessage ?? L[MiHomeErrorCodes.Accounts.QrTicketExpired]
            };
        }

        if (pollResult.Status != MiHomeQrPollStatus.Succeeded || pollResult.Session == null)
        {
            return new PollMiHomeQrLoginResultDto
            {
                Status = MiHomeQrLoginPollStatus.Failed,
                ErrorMessage = pollResult.ErrorMessage ?? "QR login failed."
            };
        }

        var session = pollResult.Session;
        MiHomeAccount account;

        if (input.TargetAccountId.HasValue)
        {
            await AuthorizationService.CheckAsync(MiHomePermissions.Accounts.Update);
            account = await _accountRepository.GetAsync(input.TargetAccountId.Value, cancellationToken: ct);
            await _accessChecker.EnsureAccountAccessAsync(account);

            if (!string.IsNullOrWhiteSpace(input.ConcurrencyStamp))
            {
                account.ConcurrencyStamp = input.ConcurrencyStamp!;
            }

            if (!string.IsNullOrWhiteSpace(input.DisplayName))
            {
                account.SetDisplayName(input.DisplayName!);
            }

            account.UpdateCloudSession(
                MiHomeAccountLoginMethod.QrCode,
                session.CUserId,
                session.DeviceId,
                _credentialProtector.Encrypt(session.ServiceToken)!,
                _credentialProtector.Encrypt(session.Ssecurity)!,
                _credentialProtector.Encrypt(session.PassToken),
                session.ExpiresAtUtc);

            await _accountRepository.UpdateAsync(account, autoSave: true, cancellationToken: ct);
        }
        else
        {
            var existing = await _accountRepository.FindByOwnerAndXiaomiUserIdAsync(
                currentUserId,
                session.XiaomiUserId,
                ct);

            if (existing != null)
            {
                if (!string.IsNullOrWhiteSpace(input.DisplayName))
                {
                    existing.SetDisplayName(input.DisplayName!);
                }

                existing.UpdateCloudSession(
                    MiHomeAccountLoginMethod.QrCode,
                    session.CUserId,
                    session.DeviceId,
                    _credentialProtector.Encrypt(session.ServiceToken)!,
                    _credentialProtector.Encrypt(session.Ssecurity)!,
                    _credentialProtector.Encrypt(session.PassToken),
                    session.ExpiresAtUtc);

                account = await _accountRepository.UpdateAsync(existing, autoSave: true, cancellationToken: ct);
            }
            else
            {
                account = await _accountManager.CreateAsync(
                    currentUserId,
                    session.XiaomiUserId,
                    input.DisplayName,
                    session.CUserId,
                    MiHomeAccountLoginMethod.QrCode,
                    session.DeviceId,
                    _credentialProtector.Encrypt(session.ServiceToken)!,
                    _credentialProtector.Encrypt(session.Ssecurity)!,
                    _credentialProtector.Encrypt(session.PassToken),
                    session.ExpiresAtUtc,
                    ct);

                await _accountRepository.InsertAsync(account, autoSave: true, cancellationToken: ct);
            }
        }

        return new PollMiHomeQrLoginResultDto
        {
            Status = MiHomeQrLoginPollStatus.Succeeded,
            Account = ObjectMapper.Map<MiHomeAccount, MiHomeAccountDto>(account)
        };
    }

    [Authorize(MiHomePermissions.Accounts.Create)]
    public virtual async Task<MiHomeAccountDto> BindByTokenAsync(BindMiHomeAccountByTokenDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var ownerId = _accessChecker.GetRequiredCurrentUserId();
        var deviceId = MiHomeCrypto.GenerateDeviceId();

        var session = new MiHomeSession
        {
            XiaomiUserId = input.XiaomiUserId.Trim(),
            ServiceToken = input.ServiceToken.Trim(),
            Ssecurity = input.Ssecurity.Trim(),
            PassToken = string.IsNullOrWhiteSpace(input.PassToken) ? null : input.PassToken.Trim(),
            DeviceId = deviceId
        };

        await VerifyCloudCredentialsAsync(session, ct);

        var account = await _accountManager.CreateAsync(
            ownerId,
            session.XiaomiUserId,
            input.DisplayName,
            cUserId: null,
            MiHomeAccountLoginMethod.ManualToken,
            deviceId,
            _credentialProtector.Encrypt(session.ServiceToken)!,
            _credentialProtector.Encrypt(session.Ssecurity)!,
            _credentialProtector.Encrypt(session.PassToken),
            tokenExpiresAtUtc: null,
            ct);

        await _accountRepository.InsertAsync(account, autoSave: true, cancellationToken: ct);
        return ObjectMapper.Map<MiHomeAccount, MiHomeAccountDto>(account);
    }

    [Authorize(MiHomePermissions.Accounts.Update)]
    public virtual async Task<MiHomeAccountDto> UpdateTokenAsync(Guid id, UpdateMiHomeAccountTokenDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await _accountRepository.GetAsync(id, cancellationToken: ct);
        await _accessChecker.EnsureAccountAccessAsync(account);

        var session = new MiHomeSession
        {
            XiaomiUserId = account.XiaomiUserId,
            ServiceToken = input.ServiceToken.Trim(),
            Ssecurity = input.Ssecurity.Trim(),
            PassToken = string.IsNullOrWhiteSpace(input.PassToken) ? null : input.PassToken.Trim(),
            DeviceId = account.DeviceId
        };

        await VerifyCloudCredentialsAsync(session, ct);

        account.ConcurrencyStamp = input.ConcurrencyStamp;
        if (!string.IsNullOrWhiteSpace(input.DisplayName))
        {
            account.SetDisplayName(input.DisplayName!);
        }

        account.UpdateCloudSession(
            MiHomeAccountLoginMethod.ManualToken,
            account.CUserId,
            account.DeviceId,
            _credentialProtector.Encrypt(session.ServiceToken)!,
            _credentialProtector.Encrypt(session.Ssecurity)!,
            string.IsNullOrWhiteSpace(session.PassToken)
                ? account.EncryptedPassToken
                : _credentialProtector.Encrypt(session.PassToken),
            tokenExpiresAtUtc: null);

        await _accountRepository.UpdateAsync(account, autoSave: true, cancellationToken: ct);
        return ObjectMapper.Map<MiHomeAccount, MiHomeAccountDto>(account);
    }

    public virtual async Task<MiHomeAccountDto> GetAsync(Guid id)
    {
        var account = await _accountRepository.GetAsync(id, cancellationToken: CancellationTokenProvider.Token);
        await _accessChecker.EnsureAccountAccessAsync(account);
        return ObjectMapper.Map<MiHomeAccount, MiHomeAccountDto>(account);
    }

    public virtual async Task<PagedResultDto<MiHomeAccountDto>> GetListAsync(MiHomeAccountGetListInput input)
    {
        var ct = CancellationTokenProvider.Token;
        var effectiveOwnerId = await _accessChecker.ResolveEffectiveAccountOwnerFilterAsync(input.OwnerId);

        var totalCount = await _accountRepository.GetCountAsync(effectiveOwnerId, input.Filter, ct);
        var items = await _accountRepository.GetListAsync(
            effectiveOwnerId,
            input.Filter,
            input.Sorting,
            input.MaxResultCount,
            input.SkipCount,
            ct);

        return new PagedResultDto<MiHomeAccountDto>(
            totalCount,
            ObjectMapper.Map<List<MiHomeAccount>, List<MiHomeAccountDto>>(items));
    }

    [Authorize(MiHomePermissions.Accounts.Delete)]
    public virtual async Task DeleteAsync(Guid id)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await _accountRepository.GetAsync(id, cancellationToken: ct);
        await _accessChecker.EnsureAccountAccessAsync(account);

        var linkedSpeakers = await _speakerRepository.GetListAsync(accountId: account.Id, cancellationToken: ct);
        foreach (var speaker in linkedSpeakers)
        {
            await _speakerRepository.DeleteAsync(speaker, cancellationToken: ct);
        }

        await _accountRepository.DeleteAsync(account, cancellationToken: ct);
    }

    private async Task VerifyCloudCredentialsAsync(MiHomeSession session, System.Threading.CancellationToken ct)
    {
        try
        {
            var valid = await _cloudClient.ValidateSessionAsync(session, ct);
            if (!valid)
            {
                throw new BusinessException(MiHomeErrorCodes.Accounts.LoginFailed)
                    .WithData("Reason", "Token rejected by Xiaomi MIoT Cloud.");
            }
        }
        catch (BusinessException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new BusinessException(MiHomeErrorCodes.Accounts.LoginFailed)
                .WithData("Reason", ex.Message);
        }
    }
}

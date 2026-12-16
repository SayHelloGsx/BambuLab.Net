using System;
using System.Threading;
using System.Threading.Tasks;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.Permissions;
using Gsx.MiHome.Speakers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using MiHome.Sdk;
using MiHome.Sdk.Http;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace Gsx.MiHome.Security;

public class MiHomeSessionManager : ITransientDependency
{
    private readonly IMiHomeAccountRepository _accountRepository;
    private readonly IMiHomeCredentialProtector _credentialProtector;
    private readonly IMiHomePassportClient _passportClient;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;
    private readonly ILogger<MiHomeSessionManager> _logger;

    public MiHomeSessionManager(
        IMiHomeAccountRepository accountRepository,
        IMiHomeCredentialProtector credentialProtector,
        IMiHomePassportClient passportClient,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock,
        ILogger<MiHomeSessionManager> logger)
    {
        _accountRepository = accountRepository;
        _credentialProtector = credentialProtector;
        _passportClient = passportClient;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
        _logger = logger;
    }

    public virtual async Task<MiHomeSession> GetActiveSessionAsync(
        MiHomeAccount account,
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        var serviceToken = _credentialProtector.Decrypt(account.EncryptedServiceToken);
        var ssecurity = _credentialProtector.Decrypt(account.EncryptedSsecurity);
        var passToken = _credentialProtector.Decrypt(account.EncryptedPassToken);

        var nowUtc = _clock.Now.ToUniversalTime();
        var isValid = !forceRefresh &&
                      !string.IsNullOrWhiteSpace(serviceToken) &&
                      !string.IsNullOrWhiteSpace(ssecurity) &&
                      account.HasValidSession(nowUtc);

        if (isValid)
        {
            return new MiHomeSession
            {
                XiaomiUserId = account.XiaomiUserId,
                CUserId = account.CUserId,
                ServiceToken = serviceToken!,
                Ssecurity = ssecurity!,
                PassToken = passToken,
                DeviceId = account.DeviceId,
                ExpiresAtUtc = account.TokenExpiresAtUtc
            };
        }

        if (string.IsNullOrWhiteSpace(passToken))
        {
            throw new BusinessException(MiHomeErrorCodes.Accounts.SessionExpired);
        }

        try
        {
            var refreshed = await _passportClient.RefreshSessionAsync(
                account.XiaomiUserId,
                passToken!,
                account.DeviceId,
                cancellationToken);

            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
            {
                var tracked = await _accountRepository.GetAsync(account.Id, cancellationToken: cancellationToken);
                tracked.UpdateCloudSession(
                    tracked.LoginMethod,
                    refreshed.CUserId ?? tracked.CUserId,
                    refreshed.DeviceId,
                    _credentialProtector.Encrypt(refreshed.ServiceToken)!,
                    _credentialProtector.Encrypt(refreshed.Ssecurity)!,
                    string.IsNullOrWhiteSpace(refreshed.PassToken)
                        ? tracked.EncryptedPassToken
                        : _credentialProtector.Encrypt(refreshed.PassToken),
                    refreshed.ExpiresAtUtc);
                await _accountRepository.UpdateAsync(tracked, autoSave: true, cancellationToken: cancellationToken);
                await uow.CompleteAsync(cancellationToken);
            }

            return refreshed;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to auto-refresh MiHome session via passToken for XiaomiUserId {XiaomiUserId} (AccountId={AccountId}).",
                account.XiaomiUserId,
                account.Id);
            throw new BusinessException(MiHomeErrorCodes.Accounts.SessionExpired);
        }
    }
}

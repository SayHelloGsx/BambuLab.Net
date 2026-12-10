using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Gsx.MiHome.Accounts;

public interface IMiHomeAccountRepository : IBasicRepository<MiHomeAccount, Guid>
{
    Task<MiHomeAccount?> FindByOwnerAndXiaomiUserIdAsync(
        Guid ownerId,
        string xiaomiUserId,
        CancellationToken cancellationToken = default);

    Task<long> GetCountAsync(
        Guid? ownerId = null,
        string? filter = null,
        CancellationToken cancellationToken = default);

    Task<List<MiHomeAccount>> GetListAsync(
        Guid? ownerId = null,
        string? filter = null,
        string? sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default);
}

public class MiHomeAccountManager : DomainService
{
    private readonly IMiHomeAccountRepository _accountRepository;

    public MiHomeAccountManager(IMiHomeAccountRepository accountRepository)
    {
        _accountRepository = accountRepository;
    }

    public virtual async Task<MiHomeAccount> CreateAsync(
        Guid ownerId,
        string xiaomiUserId,
        string? displayName,
        string? cUserId,
        MiHomeAccountLoginMethod loginMethod,
        string deviceId,
        string encryptedServiceToken,
        string encryptedSsecurity,
        string? encryptedPassToken,
        DateTime? tokenExpiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        var normalizedUserId = Check.NotNullOrWhiteSpace(
            xiaomiUserId?.Trim(),
            nameof(xiaomiUserId),
            MiHomeAccountConsts.MaxXiaomiUserIdLength);

        var existing = await _accountRepository.FindByOwnerAndXiaomiUserIdAsync(
            ownerId,
            normalizedUserId,
            cancellationToken);

        if (existing != null)
        {
            throw new BusinessException(MiHomeErrorCodes.Accounts.AlreadyExists)
                .WithData("XiaomiUserId", normalizedUserId);
        }

        return new MiHomeAccount(
            GuidGenerator.Create(),
            CurrentTenant.Id,
            ownerId,
            normalizedUserId,
            displayName,
            cUserId,
            loginMethod,
            deviceId,
            encryptedServiceToken,
            encryptedSsecurity,
            encryptedPassToken,
            tokenExpiresAtUtc);
    }
}

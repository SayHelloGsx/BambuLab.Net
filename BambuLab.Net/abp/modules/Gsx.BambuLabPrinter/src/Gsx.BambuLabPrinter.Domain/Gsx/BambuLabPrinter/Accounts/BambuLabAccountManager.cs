using System;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace Gsx.BambuLabPrinter.Accounts;

public class BambuLabAccountManager : DomainService
{
    protected IBambuLabAccountRepository AccountRepository { get; }

    public BambuLabAccountManager(IBambuLabAccountRepository accountRepository)
    {
        AccountRepository = accountRepository;
    }

    public virtual async Task<BambuLabAccount> CreateAsync(
        Guid ownerId,
        string account,
        BambuLabCloudTypeEnum cloudType,
        BambuAccountLoginMethod loginMethod,
        string userName,
        string? encryptedPassword,
        string encryptedAccessToken,
        string? encryptedRefreshToken,
        DateTime? tokenExpiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrWhiteSpace(account, nameof(account));
        Check.NotNullOrWhiteSpace(userName, nameof(userName));
        Check.NotNullOrWhiteSpace(encryptedAccessToken, nameof(encryptedAccessToken));

        if (await AccountRepository.ExistsAsync(account, cloudType, null, cancellationToken))
        {
            throw new BambuLabAccountAlreadyExistsException(account);
        }

        return new BambuLabAccount(
            GuidGenerator.Create(),
            CurrentTenant.Id,
            ownerId,
            account.Trim(),
            cloudType,
            loginMethod,
            userName.Trim(),
            encryptedPassword,
            encryptedAccessToken,
            encryptedRefreshToken,
            tokenExpiresAtUtc);
    }
}

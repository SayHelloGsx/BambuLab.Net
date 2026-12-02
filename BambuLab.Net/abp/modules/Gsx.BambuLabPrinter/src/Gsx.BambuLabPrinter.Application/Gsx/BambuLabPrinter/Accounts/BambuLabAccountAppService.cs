using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Http;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Permissions;
using Gsx.BambuLabPrinter.Runtime;
using Gsx.BambuLabPrinter.Security;
using Gsx.BambuLabPrinter.Users;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace Gsx.BambuLabPrinter.Accounts;

[Authorize(BambuLabPrinterPermissions.Accounts.Default)]
[RemoteService(false)]
public class BambuLabAccountAppService : BambuLabPrinterAppServiceBase, IBambuLabAccountAppService
{
    protected IBambuLabAccountRepository AccountRepository { get; }
    protected IDeviceRepository DeviceRepository { get; }
    protected BambuLabAccountManager AccountManager { get; }
    protected IBambuLabPrinterUserLookupService UserLookupService { get; }
    protected IBambuCredentialProtector CredentialProtector { get; }
    protected BambuResourceAccessChecker AccessChecker { get; }
    protected IBambuCloudClientFactory CloudClientFactory { get; }
    protected IPrinterSessionManager SessionManager { get; }

    public BambuLabAccountAppService(
        IBambuLabAccountRepository accountRepository,
        IDeviceRepository deviceRepository,
        BambuLabAccountManager accountManager,
        IBambuLabPrinterUserLookupService userLookupService,
        IBambuCredentialProtector credentialProtector,
        BambuResourceAccessChecker accessChecker,
        IBambuCloudClientFactory cloudClientFactory,
        IPrinterSessionManager sessionManager)
    {
        AccountRepository = accountRepository;
        DeviceRepository = deviceRepository;
        AccountManager = accountManager;
        UserLookupService = userLookupService;
        CredentialProtector = credentialProtector;
        AccessChecker = accessChecker;
        CloudClientFactory = cloudClientFactory;
        SessionManager = sessionManager;
    }

    [Authorize(BambuLabPrinterPermissions.Accounts.Create)]
    public virtual async Task SendEmailCodeAsync(SendBambuEmailCodeDto input)
    {
        var ct = CancellationTokenProvider.Token;
        using var cloud = CloudClientFactory.Create(input.CloudType);
        var sent = await cloud.SendVerificationCodeAsync(input.Email.Trim(), ct);
        if (!sent)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Accounts.LoginFailed)
                .WithData("Reason", "Failed to request SMS/email verification code from Bambu Cloud.");
        }
    }

    [Authorize(BambuLabPrinterPermissions.Accounts.Create)]
    public virtual async Task<BindBambuLabAccountResultDto> BindAsync(CreateBambuLabAccountDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var ownerId = AccessChecker.GetRequiredCurrentUserId();

        // Sync user snapshot when external user lookup is configured
        await UserLookupService.FindByIdAsync(ownerId, ct);

        using var cloud = CloudClientFactory.Create(input.CloudType);
        var authResult = await AuthenticateCloudAsync(
            cloud,
            input.Account,
            input.LoginMethod,
            input.Password,
            input.VerificationCode,
            input.TfaKey,
            input.TfaCode,
            input.AccessToken,
            input.RefreshToken,
            ct);

        if (authResult.Status == BambuCloudLoginStatus.VerificationCodeRequired)
        {
            return new BindBambuLabAccountResultDto
            {
                Status = AccountBindResultStatus.VerificationCodeRequired
            };
        }

        if (authResult.Status == BambuCloudLoginStatus.TwoFactorRequired)
        {
            return new BindBambuLabAccountResultDto
            {
                Status = AccountBindResultStatus.TwoFactorRequired,
                TfaKey = authResult.TfaKey
            };
        }

        if (!authResult.IsSuccess || authResult.TokenData == null)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Accounts.LoginFailed)
                .WithData("Reason", authResult.ErrorMessage ?? "Authentication rejected.");
        }

        var tokenData = authResult.TokenData;
        var mqttUserName = string.IsNullOrWhiteSpace(tokenData.GetUserName())
            ? input.Account.Trim()
            : tokenData.GetUserName();

        var encryptedPassword = input.LoginMethod == BambuAccountLoginMethod.Password && !string.IsNullOrWhiteSpace(input.Password)
            ? CredentialProtector.Encrypt(input.Password)
            : null;

        var effectiveMethod = input.LoginMethod == BambuAccountLoginMethod.Password && string.IsNullOrWhiteSpace(input.Password)
            ? BambuAccountLoginMethod.EmailCode
            : input.LoginMethod;

        var account = await AccountManager.CreateAsync(
            ownerId,
            input.Account,
            input.CloudType,
            effectiveMethod,
            mqttUserName,
            encryptedPassword,
            CredentialProtector.Encrypt(tokenData.AccessToken)!,
            CredentialProtector.Encrypt(tokenData.RefreshToken),
            tokenData.GetExpireOn().UtcDateTime,
            ct);

        await AccountRepository.InsertAsync(account, autoSave: true, cancellationToken: ct);

        return new BindBambuLabAccountResultDto
        {
            Status = AccountBindResultStatus.Succeeded,
            Account = ObjectMapper.Map<BambuLabAccount, BambuLabAccountDto>(account)
        };
    }

    [Authorize(BambuLabPrinterPermissions.Accounts.Update)]
    public virtual async Task<BindBambuLabAccountResultDto> UpdateCredentialsAsync(Guid id, UpdateBambuLabAccountDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await AccountRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureAccountAccessAsync(account);

        using var cloud = CloudClientFactory.Create(account.CloudType);
        var authResult = await AuthenticateCloudAsync(
            cloud,
            account.Account,
            input.LoginMethod,
            input.Password,
            input.VerificationCode,
            input.TfaKey,
            input.TfaCode,
            input.AccessToken,
            input.RefreshToken,
            ct);

        if (authResult.Status == BambuCloudLoginStatus.VerificationCodeRequired)
        {
            return new BindBambuLabAccountResultDto
            {
                Status = AccountBindResultStatus.VerificationCodeRequired
            };
        }

        if (authResult.Status == BambuCloudLoginStatus.TwoFactorRequired)
        {
            return new BindBambuLabAccountResultDto
            {
                Status = AccountBindResultStatus.TwoFactorRequired,
                TfaKey = authResult.TfaKey
            };
        }

        if (!authResult.IsSuccess || authResult.TokenData == null)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Accounts.LoginFailed)
                .WithData("Reason", authResult.ErrorMessage ?? "Authentication rejected.");
        }

        var tokenData = authResult.TokenData;
        var mqttUserName = string.IsNullOrWhiteSpace(tokenData.GetUserName())
            ? account.UserName
            : tokenData.GetUserName();

        var effectiveMethod = input.LoginMethod == BambuAccountLoginMethod.Password && string.IsNullOrWhiteSpace(input.Password)
            ? (string.IsNullOrWhiteSpace(account.EncryptedPassword) ? BambuAccountLoginMethod.EmailCode : BambuAccountLoginMethod.Password)
            : input.LoginMethod;

        var encryptedPassword = effectiveMethod == BambuAccountLoginMethod.Password
            ? (!string.IsNullOrWhiteSpace(input.Password) ? CredentialProtector.Encrypt(input.Password) : account.EncryptedPassword)
            : null;

        account.ConcurrencyStamp = input.ConcurrencyStamp;
        account.SetPasswordCredentials(encryptedPassword, effectiveMethod);
        account.UpdateCloudSession(
            effectiveMethod,
            CredentialProtector.Encrypt(tokenData.AccessToken)!,
            CredentialProtector.Encrypt(tokenData.RefreshToken),
            tokenData.GetExpireOn().UtcDateTime,
            mqttUserName);

        await AccountRepository.UpdateAsync(account, autoSave: true, cancellationToken: ct);
        await SessionManager.DisconnectAccountDevicesAsync(account.TenantId, account.Id, ct);

        return new BindBambuLabAccountResultDto
        {
            Status = AccountBindResultStatus.Succeeded,
            Account = ObjectMapper.Map<BambuLabAccount, BambuLabAccountDto>(account)
        };
    }

    [Authorize(BambuLabPrinterPermissions.Accounts.Update)]
    public virtual async Task<BambuLabAccountDto> SyncSessionAsync(Guid id, ConcurrencyStampInputDto input)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await AccountRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureAccountAccessAsync(account);

        using var cloud = CloudClientFactory.Create(account.CloudType);
        var plainAccess = CredentialProtector.Decrypt(account.EncryptedAccessToken);
        var plainRefresh = CredentialProtector.Decrypt(account.EncryptedRefreshToken);

        BambuCloudLoginResult result;
        if (!string.IsNullOrWhiteSpace(plainAccess))
        {
            result = await cloud.LoginWithTokenAsync(plainAccess!, plainRefresh, ct);
            if (!result.IsSuccess && !string.IsNullOrWhiteSpace(plainRefresh))
            {
                var refreshed = await cloud.RefreshTokenAsync(plainRefresh, ct);
                if (refreshed != null)
                {
                    result = new BambuCloudLoginResult(BambuCloudLoginStatus.Succeeded, refreshed);
                }
            }
        }
        else
        {
            result = new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: "No stored token");
        }

        if (!result.IsSuccess && account.LoginMethod == BambuAccountLoginMethod.Password)
        {
            var plainPw = CredentialProtector.Decrypt(account.EncryptedPassword);
            if (!string.IsNullOrWhiteSpace(plainPw))
            {
                result = await cloud.LoginWithPasswordAsync(account.Account, plainPw!, autoRequestEmailCodeWhenRequired: false, ct);
            }
        }

        if (!result.IsSuccess || result.TokenData == null)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Accounts.SessionExpired);
        }

        var token = result.TokenData;
        account.ConcurrencyStamp = input.ConcurrencyStamp;
        account.UpdateCloudSession(
            account.LoginMethod,
            CredentialProtector.Encrypt(token.AccessToken)!,
            string.IsNullOrWhiteSpace(token.RefreshToken) ? account.EncryptedRefreshToken : CredentialProtector.Encrypt(token.RefreshToken),
            token.GetExpireOn().UtcDateTime,
            string.IsNullOrWhiteSpace(token.GetUserName()) ? account.UserName : token.GetUserName());

        await AccountRepository.UpdateAsync(account, autoSave: true, cancellationToken: ct);
        return ObjectMapper.Map<BambuLabAccount, BambuLabAccountDto>(account);
    }

    public virtual async Task<BambuLabAccountDto> GetAsync(Guid id)
    {
        var account = await AccountRepository.GetAsync(id, cancellationToken: CancellationTokenProvider.Token);
        await AccessChecker.EnsureAccountAccessAsync(account);
        return ObjectMapper.Map<BambuLabAccount, BambuLabAccountDto>(account);
    }

    public virtual async Task<PagedResultDto<BambuLabAccountDto>> GetListAsync(BambuLabAccountGetListInput input)
    {
        var ct = CancellationTokenProvider.Token;
        var effectiveOwnerId = await AccessChecker.ResolveEffectiveAccountOwnerFilterAsync(input.OwnerId);

        var totalCount = await AccountRepository.GetCountAsync(effectiveOwnerId, input.Filter, ct);
        var items = await AccountRepository.GetListAsync(
            effectiveOwnerId,
            input.Filter,
            input.Sorting,
            input.MaxResultCount,
            input.SkipCount,
            ct);

        return new PagedResultDto<BambuLabAccountDto>(
            totalCount,
            ObjectMapper.Map<List<BambuLabAccount>, List<BambuLabAccountDto>>(items));
    }

    [Authorize(BambuLabPrinterPermissions.Accounts.Delete)]
    public virtual async Task DeleteAsync(Guid id)
    {
        var ct = CancellationTokenProvider.Token;
        var account = await AccountRepository.GetAsync(id, cancellationToken: ct);
        await AccessChecker.EnsureAccountAccessAsync(account);

        await SessionManager.DisconnectAccountDevicesAsync(account.TenantId, account.Id, ct);

        var linkedDevices = await DeviceRepository.GetListAsync(accountId: account.Id, cancellationToken: ct);
        foreach (var device in linkedDevices)
        {
            await DeviceRepository.DeleteAsync(device, cancellationToken: ct);
        }

        await AccountRepository.DeleteAsync(account, cancellationToken: ct);
    }

    private static async Task<BambuCloudLoginResult> AuthenticateCloudAsync(
        BambuLabCloudRequester cloud,
        string account,
        BambuAccountLoginMethod method,
        string? password,
        string? verificationCode,
        string? tfaKey,
        string? tfaCode,
        string? accessToken,
        string? refreshToken,
        CancellationToken cancellationToken)
    {
        switch (method)
        {
            case BambuAccountLoginMethod.AccessToken:
                return await cloud.LoginWithTokenAsync(accessToken!, refreshToken, cancellationToken);

            case BambuAccountLoginMethod.EmailCode:
                return await cloud.LoginWithEmailCodeAsync(account.Trim(), verificationCode!.Trim(), cancellationToken);

            default:
                if (!string.IsNullOrWhiteSpace(verificationCode))
                {
                    return await cloud.LoginWithEmailCodeAsync(account.Trim(), verificationCode.Trim(), cancellationToken);
                }

                if (!string.IsNullOrWhiteSpace(tfaKey) && !string.IsNullOrWhiteSpace(tfaCode))
                {
                    return await cloud.LoginWithTfaCodeAsync(tfaKey.Trim(), tfaCode.Trim(), cancellationToken);
                }

                return await cloud.LoginWithPasswordAsync(account.Trim(), password!, autoRequestEmailCodeWhenRequired: true, cancellationToken);
        }
    }
}

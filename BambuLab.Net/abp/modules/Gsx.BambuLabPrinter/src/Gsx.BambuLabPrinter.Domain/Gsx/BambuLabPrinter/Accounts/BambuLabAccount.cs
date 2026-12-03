using System;
using Gsx.BambuLabPrinter.Localization.Accounts;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Gsx.BambuLabPrinter.Accounts;

public class BambuLabAccount : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; protected set; }
    public virtual Guid OwnerId { get; protected set; }
    public virtual string Account { get; protected set; } = string.Empty;
    public virtual BambuAccountLoginMethod LoginMethod { get; protected set; }

    [DisableAuditing]
    public virtual string? EncryptedPassword { get; protected set; }

    [DisableAuditing]
    public virtual string? EncryptedAccessToken { get; protected set; }

    [DisableAuditing]
    public virtual string? EncryptedRefreshToken { get; protected set; }

    public virtual DateTime? TokenExpiresAtUtc { get; protected set; }
    public virtual string UserName { get; protected set; } = string.Empty;
    public virtual BambuLabCloudTypeEnum CloudType { get; protected set; }

    protected BambuLabAccount()
    {
    }

    internal BambuLabAccount(
        Guid id,
        Guid? tenantId,
        Guid ownerId,
        string account,
        BambuLabCloudTypeEnum cloudType,
        BambuAccountLoginMethod loginMethod,
        string userName,
        string? encryptedPassword,
        string encryptedAccessToken,
        string? encryptedRefreshToken,
        DateTime? tokenExpiresAtUtc)
        : base(id)
    {
        TenantId = tenantId;
        OwnerId = ownerId;
        Account = Check.NotNullOrWhiteSpace(account, nameof(account), BambuLabAccountConsts.MaxAccountLength);
        CloudType = cloudType;
        SetPasswordCredentials(encryptedPassword, loginMethod);
        UpdateCloudSession(loginMethod, encryptedAccessToken, encryptedRefreshToken, tokenExpiresAtUtc, userName);
    }

    public virtual void SetPasswordCredentials(string? encryptedPassword, BambuAccountLoginMethod loginMethod)
    {
        if (loginMethod == BambuAccountLoginMethod.Password)
        {
            Check.NotNullOrWhiteSpace(encryptedPassword, nameof(encryptedPassword), BambuLabAccountConsts.MaxEncryptedSecretLength);
        }

        EncryptedPassword = string.IsNullOrWhiteSpace(encryptedPassword)
            ? null
            : Check.Length(encryptedPassword, nameof(encryptedPassword), BambuLabAccountConsts.MaxEncryptedSecretLength);
        LoginMethod = loginMethod;
    }

    public virtual void UpdateCloudSession(
        BambuAccountLoginMethod loginMethod,
        string encryptedAccessToken,
        string? encryptedRefreshToken,
        DateTime? tokenExpiresAtUtc,
        string userName)
    {
        LoginMethod = loginMethod;
        EncryptedAccessToken = Check.NotNullOrWhiteSpace(
            encryptedAccessToken,
            nameof(encryptedAccessToken),
            BambuLabAccountConsts.MaxEncryptedSecretLength);
        EncryptedRefreshToken = string.IsNullOrWhiteSpace(encryptedRefreshToken)
            ? null
            : Check.Length(encryptedRefreshToken, nameof(encryptedRefreshToken), BambuLabAccountConsts.MaxEncryptedSecretLength);
        TokenExpiresAtUtc = tokenExpiresAtUtc.HasValue
            ? (tokenExpiresAtUtc.Value.Kind == DateTimeKind.Local
                ? tokenExpiresAtUtc.Value.ToUniversalTime()
                : DateTime.SpecifyKind(tokenExpiresAtUtc.Value, DateTimeKind.Utc))
            : null;
        SetUserName(userName);
    }

    public virtual void SetUserName(string userName)
    {
        UserName = Check.NotNullOrWhiteSpace(userName, nameof(userName), BambuLabAccountConsts.MaxUserNameLength);
    }

    public virtual bool HasValidSession(DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(EncryptedAccessToken))
        {
            return false;
        }

        if (!TokenExpiresAtUtc.HasValue)
        {
            return true;
        }

        var expiresUtc = TokenExpiresAtUtc.Value.Kind == DateTimeKind.Local
            ? TokenExpiresAtUtc.Value.ToUniversalTime()
            : DateTime.SpecifyKind(TokenExpiresAtUtc.Value, DateTimeKind.Utc);
        return expiresUtc > nowUtc.ToUniversalTime().AddMinutes(1);
    }
}

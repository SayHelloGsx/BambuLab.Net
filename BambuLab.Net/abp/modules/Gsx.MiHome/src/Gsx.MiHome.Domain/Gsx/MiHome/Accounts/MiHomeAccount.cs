using System;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Gsx.MiHome.Accounts;

public class MiHomeAccount : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; protected set; }
    public virtual Guid OwnerId { get; protected set; }
    public virtual string XiaomiUserId { get; protected set; } = string.Empty;
    public virtual string? CUserId { get; protected set; }
    public virtual string DisplayName { get; protected set; } = string.Empty;
    public virtual MiHomeAccountLoginMethod LoginMethod { get; protected set; }
    public virtual string DeviceId { get; protected set; } = string.Empty;

    [DisableAuditing]
    public virtual string EncryptedServiceToken { get; protected set; } = string.Empty;

    [DisableAuditing]
    public virtual string EncryptedSsecurity { get; protected set; } = string.Empty;

    [DisableAuditing]
    public virtual string? EncryptedPassToken { get; protected set; }

    public virtual DateTime? TokenExpiresAtUtc { get; protected set; }

    protected MiHomeAccount()
    {
    }

    internal MiHomeAccount(
        Guid id,
        Guid? tenantId,
        Guid ownerId,
        string xiaomiUserId,
        string? displayName,
        string? cUserId,
        MiHomeAccountLoginMethod loginMethod,
        string deviceId,
        string encryptedServiceToken,
        string encryptedSsecurity,
        string? encryptedPassToken,
        DateTime? tokenExpiresAtUtc)
        : base(id)
    {
        TenantId = tenantId;
        OwnerId = ownerId;
        XiaomiUserId = Check.NotNullOrWhiteSpace(
            xiaomiUserId.Trim(),
            nameof(xiaomiUserId),
            MiHomeAccountConsts.MaxXiaomiUserIdLength);
        SetDisplayName(string.IsNullOrWhiteSpace(displayName) ? $"MiHome ({XiaomiUserId})" : displayName!);
        UpdateCloudSession(
            loginMethod,
            cUserId,
            deviceId,
            encryptedServiceToken,
            encryptedSsecurity,
            encryptedPassToken,
            tokenExpiresAtUtc);
    }

    public virtual void SetDisplayName(string displayName)
    {
        DisplayName = Check.NotNullOrWhiteSpace(
            displayName.Trim(),
            nameof(displayName),
            MiHomeAccountConsts.MaxDisplayNameLength);
    }

    public virtual void UpdateCloudSession(
        MiHomeAccountLoginMethod loginMethod,
        string? cUserId,
        string deviceId,
        string encryptedServiceToken,
        string encryptedSsecurity,
        string? encryptedPassToken,
        DateTime? tokenExpiresAtUtc)
    {
        LoginMethod = loginMethod;
        CUserId = string.IsNullOrWhiteSpace(cUserId)
            ? null
            : Check.Length(cUserId.Trim(), nameof(cUserId), MiHomeAccountConsts.MaxCUserIdLength);
        DeviceId = Check.NotNullOrWhiteSpace(
            string.IsNullOrWhiteSpace(deviceId) ? "ABCDEFABCDEFG" : deviceId.Trim(),
            nameof(deviceId),
            MiHomeAccountConsts.MaxDeviceIdLength);
        EncryptedServiceToken = Check.NotNullOrWhiteSpace(
            encryptedServiceToken,
            nameof(encryptedServiceToken),
            MiHomeAccountConsts.MaxEncryptedSecretLength);
        EncryptedSsecurity = Check.NotNullOrWhiteSpace(
            encryptedSsecurity,
            nameof(encryptedSsecurity),
            MiHomeAccountConsts.MaxEncryptedSecretLength);
        EncryptedPassToken = string.IsNullOrWhiteSpace(encryptedPassToken)
            ? null
            : Check.Length(encryptedPassToken, nameof(encryptedPassToken), MiHomeAccountConsts.MaxEncryptedSecretLength);
        TokenExpiresAtUtc = tokenExpiresAtUtc.HasValue
            ? (tokenExpiresAtUtc.Value.Kind == DateTimeKind.Local
                ? tokenExpiresAtUtc.Value.ToUniversalTime()
                : DateTime.SpecifyKind(tokenExpiresAtUtc.Value, DateTimeKind.Utc))
            : null;
    }

    public virtual bool HasValidSession(DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(EncryptedServiceToken) || string.IsNullOrWhiteSpace(EncryptedSsecurity))
        {
            return false;
        }

        if (!TokenExpiresAtUtc.HasValue)
        {
            return true;
        }

        var expUtc = TokenExpiresAtUtc.Value.Kind == DateTimeKind.Local
            ? TokenExpiresAtUtc.Value.ToUniversalTime()
            : DateTime.SpecifyKind(TokenExpiresAtUtc.Value, DateTimeKind.Utc);
        var currentUtc = nowUtc.Kind == DateTimeKind.Local
            ? nowUtc.ToUniversalTime()
            : DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        return expUtc > currentUtc.AddMinutes(2);
    }
}

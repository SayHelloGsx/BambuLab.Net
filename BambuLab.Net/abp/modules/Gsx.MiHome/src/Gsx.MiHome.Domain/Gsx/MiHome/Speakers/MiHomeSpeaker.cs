using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Gsx.MiHome.Speakers;

public class MiHomeSpeaker : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; protected set; }
    public virtual Guid OwnerId { get; protected set; }
    public virtual Guid AccountId { get; protected set; }
    public virtual string Did { get; protected set; } = string.Empty;
    public virtual string Name { get; protected set; } = string.Empty;
    public virtual string Model { get; protected set; } = string.Empty;
    public virtual int TtsSiid { get; protected set; }
    public virtual int TtsAiid { get; protected set; }
    public virtual bool IsOnline { get; protected set; }
    public virtual bool IsEnabled { get; protected set; }

    protected MiHomeSpeaker()
    {
    }

    internal MiHomeSpeaker(
        Guid id,
        Guid? tenantId,
        Guid ownerId,
        Guid accountId,
        string did,
        string name,
        string model,
        int ttsSiid,
        int ttsAiid,
        bool isOnline,
        bool isEnabled = true)
        : base(id)
    {
        TenantId = tenantId;
        OwnerId = ownerId;
        AccountId = accountId;
        Did = Check.NotNullOrWhiteSpace(did.Trim(), nameof(did), MiHomeSpeakerConsts.MaxDidLength);
        SetName(name);
        Model = Check.NotNullOrWhiteSpace(model.Trim(), nameof(model), MiHomeSpeakerConsts.MaxModelLength);
        SetTtsAction(ttsSiid, ttsAiid);
        IsOnline = isOnline;
        IsEnabled = isEnabled;
    }

    public virtual void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name.Trim(), nameof(name), MiHomeSpeakerConsts.MaxNameLength);
    }

    public virtual void SetTtsAction(int siid, int aiid)
    {
        if (siid <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(siid), "MIoT service IID (SIID) must be positive.");
        }

        if (aiid <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(aiid), "MIoT action IID (AIID) must be positive.");
        }

        TtsSiid = siid;
        TtsAiid = aiid;
    }

    public virtual void SetEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
    }

    public virtual void UpdateFromCloudSync(
        Guid accountId,
        string cloudName,
        string model,
        bool isOnline,
        int? resolvedSiid = null,
        int? resolvedAiid = null)
    {
        AccountId = accountId;
        if (!string.IsNullOrWhiteSpace(cloudName))
        {
            SetName(cloudName);
        }

        if (!string.IsNullOrWhiteSpace(model))
        {
            Model = Check.NotNullOrWhiteSpace(model.Trim(), nameof(model), MiHomeSpeakerConsts.MaxModelLength);
        }

        IsOnline = isOnline;
        if (resolvedSiid is > 0 && resolvedAiid is > 0)
        {
            SetTtsAction(resolvedSiid.Value, resolvedAiid.Value);
        }
    }
}

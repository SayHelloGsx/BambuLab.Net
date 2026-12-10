using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Gsx.MiHome.Speakers;

public interface IMiHomeSpeakerRepository : IBasicRepository<MiHomeSpeaker, Guid>
{
    Task<MiHomeSpeaker?> FindByOwnerAndDidAsync(
        Guid ownerId,
        string did,
        CancellationToken cancellationToken = default);

    Task<List<MiHomeSpeaker>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<long> GetCountAsync(
        Guid? ownerId = null,
        Guid? accountId = null,
        bool? isEnabled = null,
        string? filter = null,
        CancellationToken cancellationToken = default);

    Task<List<MiHomeSpeaker>> GetListAsync(
        Guid? ownerId = null,
        Guid? accountId = null,
        bool? isEnabled = null,
        string? filter = null,
        string? sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default);
}

public class MiHomeSpeakerManager : DomainService
{
    private readonly IMiHomeSpeakerRepository _speakerRepository;

    public MiHomeSpeakerManager(IMiHomeSpeakerRepository speakerRepository)
    {
        _speakerRepository = speakerRepository;
    }

    public virtual async Task<MiHomeSpeaker> CreateAsync(
        Guid ownerId,
        Guid accountId,
        string did,
        string name,
        string model,
        int ttsSiid,
        int ttsAiid,
        bool isOnline,
        bool isEnabled = true,
        CancellationToken cancellationToken = default)
    {
        var normalizedDid = Check.NotNullOrWhiteSpace(did?.Trim(), nameof(did), MiHomeSpeakerConsts.MaxDidLength);
        var existing = await _speakerRepository.FindByOwnerAndDidAsync(ownerId, normalizedDid, cancellationToken);
        if (existing != null)
        {
            throw new BusinessException(MiHomeErrorCodes.Speakers.AlreadyExists)
                .WithData("Did", normalizedDid);
        }

        return new MiHomeSpeaker(
            GuidGenerator.Create(),
            CurrentTenant.Id,
            ownerId,
            accountId,
            normalizedDid,
            string.IsNullOrWhiteSpace(name) ? normalizedDid : name,
            string.IsNullOrWhiteSpace(model) ? "xiaomi.wifispeaker.unknown" : model,
            ttsSiid > 0 ? ttsSiid : MiHomeSpeakerConsts.DefaultTtsSiid,
            ttsAiid > 0 ? ttsAiid : MiHomeSpeakerConsts.DefaultTtsAiid,
            isOnline,
            isEnabled);
    }
}

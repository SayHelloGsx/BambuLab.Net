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

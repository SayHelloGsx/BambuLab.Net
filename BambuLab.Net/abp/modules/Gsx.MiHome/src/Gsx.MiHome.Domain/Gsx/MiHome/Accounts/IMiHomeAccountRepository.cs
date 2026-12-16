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

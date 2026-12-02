using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;

namespace Gsx.BambuLabPrinter.Accounts;

public interface IBambuLabAccountRepository : IRepository<BambuLabAccount, Guid>
{
    Task<bool> ExistsAsync(
        string account,
        BambuLabCloudTypeEnum cloudType,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default);

    Task<List<BambuLabAccount>> GetListAsync(
        Guid? ownerId = null,
        string? filter = null,
        string? sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default);

    Task<long> GetCountAsync(
        Guid? ownerId = null,
        string? filter = null,
        CancellationToken cancellationToken = default);
}

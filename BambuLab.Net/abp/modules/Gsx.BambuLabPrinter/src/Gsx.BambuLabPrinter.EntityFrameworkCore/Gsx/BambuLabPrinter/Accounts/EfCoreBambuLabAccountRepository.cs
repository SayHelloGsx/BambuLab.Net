using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;

namespace Gsx.BambuLabPrinter.Accounts;

public class EfCoreBambuLabAccountRepository
    : EfCoreRepository<IBambuLabPrinterDbContext, BambuLabAccount, Guid>, IBambuLabAccountRepository
{
    public EfCoreBambuLabAccountRepository(IDbContextProvider<IBambuLabPrinterDbContext> dbContextProvider)
        : base(dbContextProvider)
    {
    }

    public virtual async Task<bool> ExistsAsync(
        string account,
        BambuLabCloudTypeEnum cloudType,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrWhiteSpace(account, nameof(account));
        var normalized = account.Trim();

        return await (await GetDbSetAsync())
            .Where(p => p.Account == normalized && p.CloudType == cloudType)
            .WhereIf(excludeId.HasValue, p => p.Id != excludeId!.Value)
            .AnyAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<List<BambuLabAccount>> GetListAsync(
        Guid? ownerId = null,
        string? filter = null,
        string? sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default)
    {
        var query = await GetFilteredQueryAsync(ownerId, filter);
        var ordered = ApplySorting(query, sorting);

        return await ordered
            .PageBy(skipCount, maxResultCount)
            .ToListAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<long> GetCountAsync(
        Guid? ownerId = null,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        var query = await GetFilteredQueryAsync(ownerId, filter);
        return await query.LongCountAsync(GetCancellationToken(cancellationToken));
    }

    protected virtual async Task<IQueryable<BambuLabAccount>> GetFilteredQueryAsync(Guid? ownerId, string? filter)
    {
        return (await GetDbSetAsync())
            .WhereIf(ownerId.HasValue, p => p.OwnerId == ownerId!.Value)
            .WhereIf(!string.IsNullOrWhiteSpace(filter), p =>
                p.Account.Contains(filter!) || p.UserName.Contains(filter!));
    }

    private static IOrderedQueryable<BambuLabAccount> ApplySorting(IQueryable<BambuLabAccount> query, string? sorting)
    {
        var normalized = sorting?.Trim().ToLowerInvariant();
        return normalized switch
        {
            "account" or "account asc" => query.OrderBy(x => x.Account).ThenBy(x => x.Id),
            "account desc" => query.OrderByDescending(x => x.Account).ThenBy(x => x.Id),
            "cloudtype" or "cloudtype asc" => query.OrderBy(x => x.CloudType).ThenBy(x => x.Id),
            "cloudtype desc" => query.OrderByDescending(x => x.CloudType).ThenBy(x => x.Id),
            "creationtime asc" => query.OrderBy(x => x.CreationTime).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.CreationTime).ThenBy(x => x.Id)
        };
    }
}

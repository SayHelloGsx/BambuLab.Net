using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.Speakers;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;

namespace Gsx.MiHome.EntityFrameworkCore;

public class EfCoreMiHomeAccountRepository
    : EfCoreRepository<IMiHomeDbContext, MiHomeAccount, Guid>, IMiHomeAccountRepository
{
    public EfCoreMiHomeAccountRepository(IDbContextProvider<IMiHomeDbContext> dbContextProvider)
        : base(dbContextProvider)
    {
    }

    public virtual async Task<MiHomeAccount?> FindByOwnerAndXiaomiUserIdAsync(
        Guid ownerId,
        string xiaomiUserId,
        CancellationToken cancellationToken = default)
    {
        var normalized = xiaomiUserId.Trim();
        var dbSet = await GetDbSetAsync();
        return await dbSet.FirstOrDefaultAsync(
            x => x.OwnerId == ownerId && x.XiaomiUserId == normalized,
            GetCancellationToken(cancellationToken));
    }

    public virtual async Task<long> GetCountAsync(
        Guid? ownerId = null,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        var query = ApplyFilter(await GetQueryableAsync(), ownerId, filter);
        return await query.LongCountAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<List<MiHomeAccount>> GetListAsync(
        Guid? ownerId = null,
        string? filter = null,
        string? sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default)
    {
        var query = ApplyFilter(await GetQueryableAsync(), ownerId, filter);
        query = ApplySorting(query, sorting);
        return await query
            .Skip(skipCount)
            .Take(maxResultCount)
            .ToListAsync(GetCancellationToken(cancellationToken));
    }

    private static IQueryable<MiHomeAccount> ApplyFilter(
        IQueryable<MiHomeAccount> query,
        Guid? ownerId,
        string? filter)
    {
        if (ownerId.HasValue)
        {
            query = query.Where(x => x.OwnerId == ownerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter))
        {
            var term = filter.Trim();
            query = query.Where(x =>
                x.DisplayName.Contains(term) ||
                x.XiaomiUserId.Contains(term));
        }

        return query;
    }

    private static IQueryable<MiHomeAccount> ApplySorting(IQueryable<MiHomeAccount> query, string? sorting)
    {
        var key = sorting?.Trim().ToLowerInvariant();
        return key switch
        {
            "displayname" or "displayname asc" => query.OrderBy(x => x.DisplayName).ThenBy(x => x.Id),
            "displayname desc" => query.OrderByDescending(x => x.DisplayName).ThenBy(x => x.Id),
            "xiaomiuserid" or "xiaomiuserid asc" => query.OrderBy(x => x.XiaomiUserId).ThenBy(x => x.Id),
            "xiaomiuserid desc" => query.OrderByDescending(x => x.XiaomiUserId).ThenBy(x => x.Id),
            "creationtime asc" => query.OrderBy(x => x.CreationTime).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.CreationTime).ThenBy(x => x.Id)
        };
    }
}

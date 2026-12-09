using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Gsx.BambuLabPrinter.Notifications;
using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;

namespace Gsx.BambuLabPrinter.Devices;

public class EfCoreDeviceRepository
    : EfCoreRepository<IBambuLabPrinterDbContext, Device, Guid>, IDeviceRepository
{
    public EfCoreDeviceRepository(IDbContextProvider<IBambuLabPrinterDbContext> dbContextProvider)
        : base(dbContextProvider)
    {
    }

    public override async Task<IQueryable<Device>> WithDetailsAsync()
    {
        return (await GetQueryableAsync()).Include(x => x.NotificationRules);
    }

    public override async Task<Device> UpdateAsync(
        Device entity,
        bool autoSave = false,
        CancellationToken cancellationToken = default)
    {
        var dbContext = await GetDbContextAsync();
        if (dbContext.Entry(entity).State != EntityState.Detached)
        {
            dbContext.ChangeTracker.DetectChanges();
        }

        return await base.UpdateAsync(entity, autoSave, cancellationToken);
    }

    public virtual async Task<List<DeviceNotificationRule>> GetEnabledNotificationRulesAsync(
        Guid deviceId,
        PrinterNotificationTriggerState triggerState,
        CancellationToken cancellationToken = default)
    {
        var dbSet = await GetDbSetAsync();
        return await dbSet
            .AsNoTracking()
            .Where(d => d.Id == deviceId && d.IsEnabled)
            .SelectMany(d => d.NotificationRules)
            .Where(r => r.IsEnabled && r.TriggerState == triggerState)
            .ToListAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<bool> ExistsAsync(
        string serial,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrWhiteSpace(serial, nameof(serial));
        var normalized = serial.Trim();

        return await (await GetDbSetAsync())
            .Where(p => p.Serial == normalized)
            .WhereIf(excludeId.HasValue, p => p.Id != excludeId!.Value)
            .AnyAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<List<Device>> GetAutoConnectDevicesAsync(CancellationToken cancellationToken = default)
    {
        return await (await GetDbSetAsync())
            .Where(p => p.IsEnabled && p.AutoConnect)
            .ToListAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<List<Device>> GetListAsync(
        Guid? ownerId = null,
        Guid? accountId = null,
        PrinterConnectionMode? connectionMode = null,
        string? filter = null,
        string? sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default)
    {
        var query = await GetFilteredQueryAsync(ownerId, accountId, connectionMode, filter);
        var ordered = ApplySorting(query, sorting);

        return await ordered
            .Include(x => x.NotificationRules)
            .PageBy(skipCount, maxResultCount)
            .ToListAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<long> GetCountAsync(
        Guid? ownerId = null,
        Guid? accountId = null,
        PrinterConnectionMode? connectionMode = null,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        var query = await GetFilteredQueryAsync(ownerId, accountId, connectionMode, filter);
        return await query.LongCountAsync(GetCancellationToken(cancellationToken));
    }

    protected virtual async Task<IQueryable<Device>> GetFilteredQueryAsync(
        Guid? ownerId,
        Guid? accountId,
        PrinterConnectionMode? connectionMode,
        string? filter)
    {
        return (await GetDbSetAsync())
            .WhereIf(ownerId.HasValue, p => p.OwnerId == ownerId!.Value)
            .WhereIf(accountId.HasValue, p => p.AccountId == accountId!.Value)
            .WhereIf(connectionMode.HasValue, p => p.ConnectionMode == connectionMode!.Value)
            .WhereIf(!string.IsNullOrWhiteSpace(filter), p =>
                p.Serial.Contains(filter!) ||
                p.Name.Contains(filter!) ||
                p.ProductName.Contains(filter!) ||
                (p.IpAddress != null && p.IpAddress.Contains(filter!)));
    }

    private static IOrderedQueryable<Device> ApplySorting(IQueryable<Device> query, string? sorting)
    {
        var normalized = sorting?.Trim().ToLowerInvariant();
        return normalized switch
        {
            "name" or "name asc" => query.OrderBy(x => x.Name).ThenBy(x => x.Id),
            "name desc" => query.OrderByDescending(x => x.Name).ThenBy(x => x.Id),
            "serial" or "serial asc" => query.OrderBy(x => x.Serial).ThenBy(x => x.Id),
            "serial desc" => query.OrderByDescending(x => x.Serial).ThenBy(x => x.Id),
            "productname" or "productname asc" => query.OrderBy(x => x.ProductName).ThenBy(x => x.Id),
            "productname desc" => query.OrderByDescending(x => x.ProductName).ThenBy(x => x.Id),
            "connectionmode" or "connectionmode asc" => query.OrderBy(x => x.ConnectionMode).ThenBy(x => x.Id),
            "connectionmode desc" => query.OrderByDescending(x => x.ConnectionMode).ThenBy(x => x.Id),
            "creationtime asc" => query.OrderBy(x => x.CreationTime).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.CreationTime).ThenBy(x => x.Id)
        };
    }
}

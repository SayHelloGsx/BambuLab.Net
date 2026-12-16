using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;

namespace Gsx.BambuLabPrinter.Security;

[Dependency(ReplaceServices = true)]
public class FakeExternalUserLookupServiceProvider : IExternalUserLookupServiceProvider, ITransientDependency
{
    public Task<IUserData?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IUserData?>(new UserData(
            id,
            $"user-{id:N}".Substring(0, 12),
            $"{id:N}@bambulab.test"));
    }

    public Task<IUserData?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IUserData?>(new UserData(
            BambuLabPrinterTestConsts.UserAId,
            userName,
            $"{userName}@bambulab.test"));
    }

    public Task<List<IUserData>> SearchAsync(
        string? sorting = null,
        string? filter = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<IUserData>());
    }

    public Task<long> GetCountAsync(string? filter = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(0L);
    }
}

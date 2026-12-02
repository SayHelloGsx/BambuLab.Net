using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;

namespace Gsx.BambuLabPrinter.Security;

public static class BambuLabPrinterTestConsts
{
    public static readonly Guid UserAId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");
    public static readonly Guid UserBId = Guid.Parse("7b915810-4c6e-4187-85ea-93c70f230992");
    public static readonly Guid AdminUserId = Guid.Parse("f9a3d102-88a4-4f9e-a741-552cd31042c2");
    public static readonly Guid Tenant1Id = Guid.Parse("11111111-2222-3333-4444-555555555555");
    public static readonly Guid Tenant2Id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    public static ClaimsPrincipal CreatePrincipal(Guid userId, string userName, bool manageAll = false, bool denyControl = false)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, userId.ToString()),
            new(AbpClaimTypes.UserName, userName),
            new(AbpClaimTypes.Email, $"{userName}@bambulab.test")
        };

        if (manageAll)
        {
            claims.Add(new Claim("TestGrantManageAll", "true"));
        }

        if (denyControl)
        {
            claims.Add(new Claim("TestDenyControl", "true"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }
}

[Dependency(ReplaceServices = true)]
public class FakeCurrentPrincipalAccessor : ThreadCurrentPrincipalAccessor
{
    protected override ClaimsPrincipal GetClaimsPrincipal()
    {
        return BambuLabPrinterTestConsts.CreatePrincipal(BambuLabPrinterTestConsts.UserAId, "userA", manageAll: false);
    }
}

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

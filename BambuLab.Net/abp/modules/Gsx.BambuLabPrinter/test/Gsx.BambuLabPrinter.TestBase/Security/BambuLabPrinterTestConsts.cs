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

    public static ClaimsPrincipal CreatePrincipal(
        Guid userId,
        string userName,
        bool manageAll = false,
        bool denyControl = false,
        bool denySettings = false)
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

        if (denySettings)
        {
            claims.Add(new Claim("TestDenySettings", "true"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }
}

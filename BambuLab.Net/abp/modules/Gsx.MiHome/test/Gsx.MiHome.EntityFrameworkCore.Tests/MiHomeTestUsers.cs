using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Notifications.MiHome;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.EntityFrameworkCore;
using Gsx.MiHome.Integration;
using Gsx.MiHome.Speakers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using MiHome.Sdk;
using MiHome.Sdk.Http;
using MiHome.Sdk.Spec;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Guids;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Xunit;

namespace Gsx.MiHome;

public static class MiHomeTestUsers
{
    public static readonly Guid UserAId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");
    public static readonly Guid UserBId = Guid.Parse("7b915810-4c6e-4187-85ea-93c70f230992");
    public static readonly Guid AdminId = Guid.Parse("f9a3d102-88a4-4f9e-a741-552cd31042c2");

    public static ClaimsPrincipal CreatePrincipal(Guid userId, string userName, bool manageAll = false)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, userId.ToString()),
            new(AbpClaimTypes.UserName, userName)
        };

        if (manageAll)
        {
            claims.Add(new Claim("TestGrantManageAll", "true"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }
}

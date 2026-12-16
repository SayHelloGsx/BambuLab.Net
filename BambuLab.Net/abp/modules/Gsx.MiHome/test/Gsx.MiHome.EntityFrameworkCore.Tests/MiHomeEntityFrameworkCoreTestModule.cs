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

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(AbpTestBaseModule),
    typeof(AbpAuthorizationModule),
    typeof(AbpGuidsModule),
    typeof(AbpEntityFrameworkCoreSqliteModule),
    typeof(MiHomeApplicationModule),
    typeof(MiHomeEntityFrameworkCoreModule),
    typeof(BambuLabPrinterEntityFrameworkCoreModule),
    typeof(BambuLabPrinterNotificationsMiHomeModule)
)]
public class MiHomeEntityFrameworkCoreTestModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<BambuLabPrinter.BambuLabPrinterOptions>(opt =>
        {
            opt.EnableBackgroundWorker = false;
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.Configure<BambuLabPrinter.BambuLabPrinterOptions>(opt =>
        {
            opt.EnableBackgroundWorker = false;
        });

        context.Services.Replace(ServiceDescriptor.Singleton<ICurrentPrincipalAccessor, MiHomeTestPrincipalAccessor>());
        context.Services.Replace(ServiceDescriptor.Transient<IPermissionChecker, MiHomeTestPermissionChecker>());
        context.Services.Replace(ServiceDescriptor.Singleton<IMiHomePassportClient, FakeMiHomePassportClient>());
        context.Services.Replace(ServiceDescriptor.Singleton<IMiHomeCloudClient, FakeMiHomeCloudClient>());
        context.Services.Replace(ServiceDescriptor.Singleton<IMiotSpecClient, FakeMiotSpecClient>());

        context.Services.AddAlwaysDisableUnitOfWorkTransaction();

        var sqliteConnection = CreateDatabaseAndGetConnection();
        Configure<AbpDbContextOptions>(options =>
        {
            options.Configure(cfg => cfg.DbContextOptions.UseSqlite(sqliteConnection));
        });
    }

    private static SqliteConnection CreateDatabaseAndGetConnection()
    {
        var connection = new AbpUnitTestSqliteConnection("Data Source=:memory:");
        connection.Open();

        new MiHomeDbContext(
            new DbContextOptionsBuilder<MiHomeDbContext>().UseSqlite(connection).Options
        ).GetService<IRelationalDatabaseCreator>().CreateTables();

        new BambuLabPrinterDbContext(
            new DbContextOptionsBuilder<BambuLabPrinterDbContext>().UseSqlite(connection).Options
        ).GetService<IRelationalDatabaseCreator>().CreateTables();

        return connection;
    }
}

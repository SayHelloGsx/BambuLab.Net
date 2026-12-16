using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Setup.Contributors;
using Gsx.BambuLabPrinter.Setup.Database;
using Gsx.Setup;
using Gsx.Setup.Cli;
using Gsx.Setup.Hosting;
using Gsx.Setup.Protocol;
using Gsx.Setup.Web;
using Gsx.Setup.Web.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Xunit;

namespace Gsx.BambuLabPrinter.Setup;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(AbpTestBaseModule),
    typeof(AbpEntityFrameworkCoreSqliteModule),
    typeof(AbpIdentityEntityFrameworkCoreModule),
    typeof(AbpPermissionManagementEntityFrameworkCoreModule),
    typeof(AbpSettingManagementEntityFrameworkCoreModule),
    typeof(SetupApplicationModule),
    typeof(SetupWebModule),
    typeof(SetupHostingModule),
    typeof(BambuLabPrinterSetupModule)
)]
public class FileBackedSqliteHostSimulationTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        context.Services.AddAbpDbContext<BridgeIntegrationTestDbContext>(options =>
        {
            options.AddDefaultRepositories(includeAllEntities: true);
        });
        SetupDatabaseProviderHelper.ConfigureHostDatabase(context, configuration);
    }
}

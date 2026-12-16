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

[ConnectionStringName("Default")]
public class BridgeIntegrationTestDbContext : AbpDbContext<BridgeIntegrationTestDbContext>
{
    public BridgeIntegrationTestDbContext(DbContextOptions<BridgeIntegrationTestDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureIdentity();
    }
}

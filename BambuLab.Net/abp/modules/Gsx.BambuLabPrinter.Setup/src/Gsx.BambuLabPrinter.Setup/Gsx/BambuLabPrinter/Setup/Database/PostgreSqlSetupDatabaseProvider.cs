using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Npgsql;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Modularity;
using Volo.Abp.Uow;

namespace Gsx.BambuLabPrinter.Setup.Database;

public class PostgreSqlSetupDatabaseProvider : ISetupDatabaseProvider, ISingletonDependency
{
    public const string ProviderName = "PostgreSql";

    public string Name => ProviderName;

    public int Order => 20;

    public bool IsDriverAvailable => true;

    public string DefaultConnectionStringExample =>
        "Host=127.0.0.1;Port=5432;Database=bambulab;Username=postgres;Password=postgres";

    public string GetDisplayName(IStringLocalizer localizer) => localizer["DbProvider:PostgreSql"].Value;

    public void ConfigureHostServices(ServiceConfigurationContext context)
    {
    }

    public void ConfigureAbpDbContext(AbpDbContextOptions options)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        options.UseNpgsql();
    }

    public void ConfigureDbContextBuilder(DbContextOptionsBuilder builder, string connectionString)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        builder.UseNpgsql(connectionString);
    }

    public async Task TestConnectionAsync(
        string connectionString,
        string contentRootPath,
        CancellationToken cancellationToken = default)
    {
        var csb = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(csb.Host) || string.IsNullOrWhiteSpace(csb.Database))
        {
            throw new ArgumentException("PostgreSQL Host and Database must be specified in the connection string.");
        }

        await using var conn = new NpgsqlConnection(csb.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1;";
        await cmd.ExecuteScalarAsync(cancellationToken);
    }

    public async Task InitializeSchemaAsync(
        DbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        var migrations = dbContext.Database.GetMigrations().ToList();
        var hasProviderSpecificMigrations = migrations.Count > 0 &&
            !migrations.All(m => m.Contains("Sqlite", StringComparison.OrdinalIgnoreCase));

        if (hasProviderSpecificMigrations)
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
            return;
        }

        var creator = dbContext.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync(cancellationToken))
        {
            await creator.CreateAsync(cancellationToken);
        }

        if (!await creator.HasTablesAsync(cancellationToken))
        {
            await creator.CreateTablesAsync(cancellationToken);
        }
    }
}

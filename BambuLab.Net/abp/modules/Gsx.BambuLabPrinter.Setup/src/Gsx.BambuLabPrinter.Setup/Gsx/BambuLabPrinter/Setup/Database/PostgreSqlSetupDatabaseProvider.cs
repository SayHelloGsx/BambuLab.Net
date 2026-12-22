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
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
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

    public void ConfigureAbpDbContext(AbpDbContextOptions options, string? migrationsAssembly = null)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        options.Configure(ctx =>
        {
            var effectiveAssembly = !string.IsNullOrWhiteSpace(migrationsAssembly)
                ? migrationsAssembly
                : ctx.ServiceProvider
                    .GetService<IOptions<BambuLabPrinterSetupOptions>>()?
                    .Value
                    .GetMigrationsAssemblyOrNull(ProviderName);

            ctx.UseNpgsql(!string.IsNullOrWhiteSpace(effectiveAssembly)
                ? npgsqlOpts => npgsqlOpts.MigrationsAssembly(effectiveAssembly)
                : null);
        });
    }

    public void ConfigureDbContextBuilder(
        DbContextOptionsBuilder builder,
        string connectionString,
        string? migrationsAssembly = null)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        builder.UseNpgsql(
            connectionString,
            !string.IsNullOrWhiteSpace(migrationsAssembly)
                ? npgsqlOpts => npgsqlOpts.MigrationsAssembly(migrationsAssembly)
                : null);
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
        if (HasPostgreSqlMigrations(dbContext))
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

    public static bool HasPostgreSqlMigrations(DbContext dbContext)
    {
        var migrationsAssembly = dbContext.GetService<IMigrationsAssembly>();
        if (migrationsAssembly.Migrations.Count == 0)
        {
            return false;
        }

        var snapshotProvider = migrationsAssembly.ModelSnapshot?.Model
            .FindAnnotation("_Abp_DatabaseProvider")?.Value;
        if (snapshotProvider is EfCoreDatabaseProvider provider)
        {
            return provider == EfCoreDatabaseProvider.PostgreSql;
        }

        var migrationIds = migrationsAssembly.Migrations.Keys;
        return !migrationIds.Any(m => m.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)) &&
               migrationIds.Any(m =>
                   m.Contains("PostgreSql", StringComparison.OrdinalIgnoreCase) ||
                   m.Contains("Postgres", StringComparison.OrdinalIgnoreCase) ||
                   m.Contains("Npgsql", StringComparison.OrdinalIgnoreCase));
    }
}

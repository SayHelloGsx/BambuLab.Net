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
using Microsoft.Extensions.Options;
using Npgsql;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Modularity;
using Volo.Abp.Uow;

namespace Gsx.BambuLabPrinter.Setup.Database;

public class SqliteSetupDatabaseProvider : ISetupDatabaseProvider, ISingletonDependency
{
    public const string ProviderName = "Sqlite";

    public string Name => ProviderName;

    public int Order => 10;

    public bool IsDriverAvailable => true;

    public string DefaultConnectionStringExample => "Data Source=App_Data/BambuLabPrinter_Unified.db";

    public string GetDisplayName(IStringLocalizer localizer) => localizer["DbProvider:Sqlite"].Value;

    public void ConfigureHostServices(ServiceConfigurationContext context)
    {
        // SQLite allows only one active write transaction across connections even in WAL mode.
        // Disabling ambient multi-connection UOW transactions prevents nested requiresNew UOWs
        // (such as IdentitySecurityLogStore.SaveAsync during Login) from self-deadlocking SQLite.
        context.Services.AddAlwaysDisableUnitOfWorkTransaction();
    }

    public void ConfigureAbpDbContext(AbpDbContextOptions options, string? migrationsAssembly = null)
    {
        options.PreConfigure(ctx =>
        {
            ctx.DbContextOptions.AddInterceptors(SqliteSetupWalInterceptor.Instance);
        });
        options.Configure(ctx =>
        {
            var effectiveAssembly = !string.IsNullOrWhiteSpace(migrationsAssembly)
                ? migrationsAssembly
                : ctx.ServiceProvider
                    .GetService<IOptions<BambuLabPrinterSetupOptions>>()?
                    .Value
                    .GetMigrationsAssemblyOrNull(ProviderName);

            ctx.UseSqlite(!string.IsNullOrWhiteSpace(effectiveAssembly)
                ? sqliteOpts => sqliteOpts.MigrationsAssembly(effectiveAssembly)
                : null);
        });
    }

    public void ConfigureDbContextBuilder(
        DbContextOptionsBuilder builder,
        string connectionString,
        string? migrationsAssembly = null)
    {
        builder.UseSqlite(
                connectionString,
                !string.IsNullOrWhiteSpace(migrationsAssembly)
                    ? sqliteOpts => sqliteOpts.MigrationsAssembly(migrationsAssembly)
                    : null)
            .AddInterceptors(SqliteSetupWalInterceptor.Instance);
    }

    public async Task TestConnectionAsync(
        string connectionString,
        string contentRootPath,
        CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeSqliteConnectionString(connectionString, contentRootPath, ensureDirectory: true);
        await using var conn = new SqliteConnection(normalized);
        try
        {
            await conn.OpenAsync(cancellationToken);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1;";
            await cmd.ExecuteScalarAsync(cancellationToken);
        }
        finally
        {
            SqliteConnection.ClearPool(conn);
        }
    }

    public async Task InitializeSchemaAsync(
        DbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var migrations = dbContext.Database.GetMigrations().ToList();
            if (migrations.Count > 0)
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
        finally
        {
            var dbConn = dbContext.Database.GetDbConnection();
            await dbContext.Database.CloseConnectionAsync();
            if (dbConn is SqliteConnection sqliteConn &&
                !string.Equals(sqliteConn.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
            {
                SqliteConnection.ClearPool(sqliteConn);
            }
        }
    }

    public static string NormalizeSqliteConnectionString(
        string connectionString,
        string contentRootPath,
        bool ensureDirectory)
    {
        var csb = new SqliteConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(csb.DataSource) &&
            !string.Equals(csb.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase) &&
            csb.Mode != SqliteOpenMode.Memory)
        {
            var dataSource = csb.DataSource;
            if (!Path.IsPathRooted(dataSource))
            {
                dataSource = Path.GetFullPath(Path.Combine(contentRootPath, dataSource));
            }

            if (ensureDirectory)
            {
                var dir = Path.GetDirectoryName(dataSource);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }

            csb.DataSource = dataSource;
        }

        return csb.ToString();
    }
}

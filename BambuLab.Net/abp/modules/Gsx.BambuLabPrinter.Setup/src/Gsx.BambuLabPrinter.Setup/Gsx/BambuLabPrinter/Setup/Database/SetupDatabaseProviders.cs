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

public interface ISetupDatabaseProvider
{
    string Name { get; }

    int Order { get; }

    bool IsDriverAvailable { get; }

    string DefaultConnectionStringExample { get; }

    string GetDisplayName(IStringLocalizer localizer);

    void ConfigureHostServices(ServiceConfigurationContext context);

    void ConfigureAbpDbContext(AbpDbContextOptions options);

    void ConfigureDbContextBuilder(DbContextOptionsBuilder builder, string connectionString);

    Task TestConnectionAsync(
        string connectionString,
        string contentRootPath,
        CancellationToken cancellationToken = default);

    Task InitializeSchemaAsync(
        DbContext dbContext,
        CancellationToken cancellationToken = default);
}

public sealed class SqliteSetupWalInterceptor : DbConnectionInterceptor
{
    public static SqliteSetupWalInterceptor Instance { get; } = new();

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (ShouldApplyWalPragma(connection, out var sqliteConnection))
        {
            using var command = sqliteConnection!.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=15000;";
            command.ExecuteNonQuery();
        }
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (ShouldApplyWalPragma(connection, out var sqliteConnection))
        {
            await using var command = sqliteConnection!.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=15000;";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static bool ShouldApplyWalPragma(DbConnection connection, out SqliteConnection? sqliteConnection)
    {
        if (connection is not SqliteConnection sc ||
            string.Equals(sc.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
        {
            sqliteConnection = null;
            return false;
        }

        var csb = new SqliteConnectionStringBuilder(sc.ConnectionString);
        if (csb.Mode is SqliteOpenMode.ReadOnly or SqliteOpenMode.Memory)
        {
            sqliteConnection = null;
            return false;
        }

        sqliteConnection = sc;
        return true;
    }
}

public class SqliteSetupDatabaseProvider : ISetupDatabaseProvider, ISingletonDependency
{
    public const string ProviderName = "Sqlite";

    public string Name => ProviderName;

    public int Order => 10;

    public bool IsDriverAvailable => true;

    public string DefaultConnectionStringExample => "Data Source=BambuLabPrinter_Unified.db";

    public string GetDisplayName(IStringLocalizer localizer) => localizer["DbProvider:Sqlite"].Value;

    public void ConfigureHostServices(ServiceConfigurationContext context)
    {
        // SQLite allows only one active write transaction across connections even in WAL mode.
        // Disabling ambient multi-connection UOW transactions prevents nested requiresNew UOWs
        // (such as IdentitySecurityLogStore.SaveAsync during Login) from self-deadlocking SQLite.
        context.Services.AddAlwaysDisableUnitOfWorkTransaction();
    }

    public void ConfigureAbpDbContext(AbpDbContextOptions options)
    {
        options.PreConfigure(ctx =>
        {
            ctx.DbContextOptions.AddInterceptors(SqliteSetupWalInterceptor.Instance);
        });
        options.UseSqlite();
    }

    public void ConfigureDbContextBuilder(DbContextOptionsBuilder builder, string connectionString)
    {
        builder.UseSqlite(connectionString)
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

public class SqlServerDynamicSetupDatabaseProvider : ISetupDatabaseProvider, ISingletonDependency
{
    public const string ProviderName = "SqlServer";

    private static readonly Lazy<Type?> ExtensionsType = new(() =>
        Type.GetType("Microsoft.EntityFrameworkCore.SqlServerDbContextOptionsExtensions, Microsoft.EntityFrameworkCore.SqlServer", throwOnError: false));

    private static readonly Lazy<Type?> AbpExtensionsType = new(() =>
        Type.GetType("Volo.Abp.EntityFrameworkCore.AbpDbContextOptionsSqlServerExtensions, Volo.Abp.EntityFrameworkCore.SqlServer", throwOnError: false));

    public string Name => ProviderName;

    public int Order => 30;

    public bool IsDriverAvailable => ExtensionsType.Value != null && AbpExtensionsType.Value != null;

    public string DefaultConnectionStringExample =>
        "Server=127.0.0.1,1433;Database=BambuLab;User Id=sa;Password=Your_password123;TrustServerCertificate=True";

    public string GetDisplayName(IStringLocalizer localizer) => localizer["DbProvider:SqlServer"].Value;

    public void ConfigureHostServices(ServiceConfigurationContext context)
    {
    }

    public void ConfigureAbpDbContext(AbpDbContextOptions options)
    {
        var method = AbpExtensionsType.Value?
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "UseSqlServer" && m.GetParameters().Length == 2);

        if (method == null)
        {
            throw new InvalidOperationException("Volo.Abp.EntityFrameworkCore.SqlServer is not loaded.");
        }

        method.Invoke(null, new object?[] { options, null });
    }

    public void ConfigureDbContextBuilder(DbContextOptionsBuilder builder, string connectionString)
    {
        var method = ExtensionsType.Value?
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m =>
                m.Name == "UseSqlServer" &&
                !m.IsGenericMethodDefinition &&
                m.GetParameters().Length == 3 &&
                m.GetParameters()[1].ParameterType == typeof(string));

        if (method == null)
        {
            throw new InvalidOperationException("Microsoft.EntityFrameworkCore.SqlServer is not loaded.");
        }

        method.Invoke(null, new object?[] { builder, connectionString, null });
    }

    public async Task TestConnectionAsync(
        string connectionString,
        string contentRootPath,
        CancellationToken cancellationToken = default)
    {
        var builder = new DbContextOptionsBuilder();
        ConfigureDbContextBuilder(builder, connectionString);
        await using var tempCtx = new DbContext(builder.Options);
        var ok = await tempCtx.Database.CanConnectAsync(cancellationToken);
        if (!ok)
        {
            throw new InvalidOperationException("Unable to connect to SQL Server with the supplied connection string.");
        }
    }

    public async Task InitializeSchemaAsync(DbContext dbContext, CancellationToken cancellationToken = default)
    {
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

public class MySqlDynamicSetupDatabaseProvider : ISetupDatabaseProvider, ISingletonDependency
{
    public const string ProviderName = "MySql";

    private static readonly Lazy<Type?> AbpExtensionsType = new(() =>
        Type.GetType("Volo.Abp.EntityFrameworkCore.AbpDbContextOptionsMySQLExtensions, Volo.Abp.EntityFrameworkCore.MySQL", throwOnError: false));

    private static readonly Lazy<Type?> EfExtensionsType = new(() =>
        Type.GetType("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions, Pomelo.EntityFrameworkCore.MySql", throwOnError: false)
        ?? Type.GetType("MySql.EntityFrameworkCore.Extensions.MySQLDbContextOptionsExtensions, MySql.EntityFrameworkCore", throwOnError: false));

    public string Name => ProviderName;

    public int Order => 40;

    public bool IsDriverAvailable => AbpExtensionsType.Value != null && EfExtensionsType.Value != null;

    public string DefaultConnectionStringExample =>
        "Server=127.0.0.1;Port=3306;Database=bambulab;Uid=root;Pwd=your_password;";

    public string GetDisplayName(IStringLocalizer localizer) => localizer["DbProvider:MySql"].Value;

    public void ConfigureHostServices(ServiceConfigurationContext context)
    {
    }

    public void ConfigureAbpDbContext(AbpDbContextOptions options)
    {
        var method = AbpExtensionsType.Value?
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name.StartsWith("UseMySQL", StringComparison.OrdinalIgnoreCase) && m.GetParameters().Length == 2);

        if (method == null)
        {
            throw new InvalidOperationException("Volo.Abp.EntityFrameworkCore.MySQL is not loaded.");
        }

        method.Invoke(null, new object?[] { options, null });
    }

    public void ConfigureDbContextBuilder(DbContextOptionsBuilder builder, string connectionString)
    {
        var method = EfExtensionsType.Value?
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m =>
                m.Name.StartsWith("UseMySql", StringComparison.OrdinalIgnoreCase) &&
                !m.IsGenericMethodDefinition &&
                m.GetParameters().Length >= 2 &&
                m.GetParameters()[1].ParameterType == typeof(string));

        if (method == null)
        {
            throw new InvalidOperationException("EF Core MySQL provider is not loaded.");
        }

        var args = new object?[method.GetParameters().Length];
        args[0] = builder;
        args[1] = connectionString;
        method.Invoke(null, args);
    }

    public async Task TestConnectionAsync(
        string connectionString,
        string contentRootPath,
        CancellationToken cancellationToken = default)
    {
        var builder = new DbContextOptionsBuilder();
        ConfigureDbContextBuilder(builder, connectionString);
        await using var tempCtx = new DbContext(builder.Options);
        if (!await tempCtx.Database.CanConnectAsync(cancellationToken))
        {
            throw new InvalidOperationException("Unable to connect to MySQL with the supplied connection string.");
        }
    }

    public async Task InitializeSchemaAsync(DbContext dbContext, CancellationToken cancellationToken = default)
    {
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

public static class SetupDatabaseProviderHelper
{
    public const string ProviderConfigKey = "Database:Provider";
    public const string DefaultProviderName = SqliteSetupDatabaseProvider.ProviderName;

    public static void ConfigureHostDatabase(
        ServiceConfigurationContext context,
        IConfiguration configuration,
        IEnumerable<ISetupDatabaseProvider>? customProviders = null)
    {
        var matched = ResolveActiveProvider(configuration, customProviders);
        matched.ConfigureHostServices(context);
        context.Services.Configure<AbpDbContextOptions>(options =>
        {
            matched.ConfigureAbpDbContext(options);
        });
    }

    public static void ConfigureHostDbContextFromConfiguration(
        AbpDbContextOptions options,
        IConfiguration configuration,
        IEnumerable<ISetupDatabaseProvider>? customProviders = null)
    {
        var matched = ResolveActiveProvider(configuration, customProviders);
        matched.ConfigureAbpDbContext(options);
    }

    private static ISetupDatabaseProvider ResolveActiveProvider(
        IConfiguration configuration,
        IEnumerable<ISetupDatabaseProvider>? customProviders = null)
    {
        var configuredName = configuration[ProviderConfigKey];
        if (string.IsNullOrWhiteSpace(configuredName))
        {
            configuredName = DefaultProviderName;
        }

        var providers = (customProviders ?? GetBuiltInProviders()).ToList();
        return providers.FirstOrDefault(
            p => p.IsDriverAvailable && string.Equals(p.Name, configuredName, StringComparison.OrdinalIgnoreCase))
            ?? providers.First(p => p.Name == DefaultProviderName);
    }

    public static IReadOnlyList<ISetupDatabaseProvider> GetBuiltInProviders()
    {
        return new ISetupDatabaseProvider[]
        {
            new SqliteSetupDatabaseProvider(),
            new PostgreSqlSetupDatabaseProvider(),
            new SqlServerDynamicSetupDatabaseProvider(),
            new MySqlDynamicSetupDatabaseProvider()
        };
    }
}

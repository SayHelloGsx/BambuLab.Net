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

    public void ConfigureAbpDbContext(AbpDbContextOptions options, string? migrationsAssembly = null)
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

    public void ConfigureDbContextBuilder(
        DbContextOptionsBuilder builder,
        string connectionString,
        string? migrationsAssembly = null)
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

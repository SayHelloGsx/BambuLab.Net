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

    public void ConfigureAbpDbContext(AbpDbContextOptions options, string? migrationsAssembly = null)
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

    public void ConfigureDbContextBuilder(
        DbContextOptionsBuilder builder,
        string connectionString,
        string? migrationsAssembly = null)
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

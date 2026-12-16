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

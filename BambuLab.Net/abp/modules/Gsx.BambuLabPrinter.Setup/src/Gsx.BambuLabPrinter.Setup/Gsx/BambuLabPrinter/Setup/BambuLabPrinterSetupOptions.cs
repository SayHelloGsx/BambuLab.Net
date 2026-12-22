using System;
using System.Collections.Generic;
using Gsx.BambuLabPrinter.Setup.Database;
using Gsx.BambuLabPrinter.Setup.Localization;
using Gsx.Setup;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Identity;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.Validation.Localization;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.BambuLabPrinter.Setup
{
    public class BambuLabPrinterSetupOptions
    {
        public string ConnectionStringName { get; set; } = "Default";

        public Func<DbContextOptionsBuilder> DbContextOptionsBuilderFactory { get; set; } =
            () => new DbContextOptionsBuilder();

        public Func<DbContextOptions, DbContext>? DbContextFactory { get; set; }

        public bool EnableHotReloadOnDatabaseChange { get; set; } = true;

        public IDictionary<string, string> MigrationsAssemblies { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public void UseDbContext<TDbContext>(Func<DbContextOptions<TDbContext>, TDbContext> factory)
            where TDbContext : DbContext
        {
            DbContextOptionsBuilderFactory = () => new DbContextOptionsBuilder<TDbContext>();
            DbContextFactory = opts => factory((DbContextOptions<TDbContext>)opts);
        }

        public void MapMigrationsAssembly(string providerName, string assemblyName)
        {
            Check.NotNullOrWhiteSpace(providerName, nameof(providerName));
            Check.NotNullOrWhiteSpace(assemblyName, nameof(assemblyName));
            MigrationsAssemblies[providerName.Trim()] = assemblyName.Trim();
        }

        public string? GetMigrationsAssemblyOrNull(string providerName)
        {
            if (string.IsNullOrWhiteSpace(providerName))
            {
                return null;
            }

            return MigrationsAssemblies.TryGetValue(providerName.Trim(), out var assemblyName) &&
                   !string.IsNullOrWhiteSpace(assemblyName)
                ? assemblyName
                : null;
        }
    }
}

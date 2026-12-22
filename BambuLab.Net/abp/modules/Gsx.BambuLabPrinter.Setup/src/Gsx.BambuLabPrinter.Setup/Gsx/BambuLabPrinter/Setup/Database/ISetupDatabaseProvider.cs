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

    void ConfigureAbpDbContext(AbpDbContextOptions options, string? migrationsAssembly = null);

    void ConfigureDbContextBuilder(
        DbContextOptionsBuilder builder,
        string connectionString,
        string? migrationsAssembly = null);

    Task TestConnectionAsync(
        string connectionString,
        string contentRootPath,
        CancellationToken cancellationToken = default);

    Task InitializeSchemaAsync(
        DbContext dbContext,
        CancellationToken cancellationToken = default);
}

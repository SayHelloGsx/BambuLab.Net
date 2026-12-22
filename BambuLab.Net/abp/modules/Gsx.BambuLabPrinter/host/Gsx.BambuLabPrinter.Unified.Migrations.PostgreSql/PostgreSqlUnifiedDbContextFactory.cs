using System;
using System.IO;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Gsx.BambuLabPrinter.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Gsx.BambuLabPrinter.Migrations.PostgreSql;

public class PostgreSqlUnifiedDbContextFactory : IDesignTimeDbContextFactory<UnifiedDbContext>
{
    public UnifiedDbContext CreateDbContext(string[] args)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        var connectionString = ResolveConnectionString();
        var builder = new DbContextOptionsBuilder<UnifiedDbContext>()
            .UseNpgsql(
                connectionString,
                b => b.MigrationsAssembly(BambuLabPrinterPostgreSqlMigrationsConsts.AssemblyName));

        return new UnifiedDbContext(builder.Options);
    }

    private static string ResolveConnectionString()
    {
        var basePath = Directory.GetCurrentDirectory();
        var configBuilder = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables();

        var configuration = configBuilder.Build();
        var configured = configuration.GetConnectionString("Default");
        return !string.IsNullOrWhiteSpace(configured) &&
               configured.Contains("Host=", StringComparison.OrdinalIgnoreCase)
            ? configured
            : "Host=127.0.0.1;Port=5432;Database=bambulab;Username=postgres;Password=postgres";
    }
}

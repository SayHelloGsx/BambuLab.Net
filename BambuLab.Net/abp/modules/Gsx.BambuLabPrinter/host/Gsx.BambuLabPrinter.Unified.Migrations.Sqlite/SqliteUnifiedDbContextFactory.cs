using System.IO;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Gsx.BambuLabPrinter.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Gsx.BambuLabPrinter.Migrations.Sqlite;

public class SqliteUnifiedDbContextFactory : IDesignTimeDbContextFactory<UnifiedDbContext>
{
    public UnifiedDbContext CreateDbContext(string[] args)
    {
        var connectionString = ResolveConnectionString();
        var builder = new DbContextOptionsBuilder<UnifiedDbContext>()
            .UseSqlite(
                connectionString,
                b => b.MigrationsAssembly(BambuLabPrinterSqliteMigrationsConsts.AssemblyName));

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
        return configuration.GetConnectionString("Default")
            ?? "Data Source=BambuLabPrinter_Unified.db";
    }
}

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

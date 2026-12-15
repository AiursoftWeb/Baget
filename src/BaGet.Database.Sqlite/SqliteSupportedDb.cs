using System.Data.Common;
using Aiursoft.BaGet.Core.Entities;
using Aiursoft.DbTools;
using Aiursoft.DbTools.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Aiursoft.BaGet.Database.Sqlite;

public class SqliteSupportedDb(bool allowCache, bool splitQuery) : SupportedDatabaseType<AbstractContext>
{
    public override string DbType => "Sqlite";

    public override IServiceCollection RegisterFunction(IServiceCollection services, string connectionString)
    {
        return services.AddAiurSqliteWithCache<SqliteContext>(
            connectionString,
            allowCache: allowCache,
            splitQuery: splitQuery,
            onConnectionOpen: ApplyPragmas);
    }

    public override AbstractContext ContextResolver(IServiceProvider serviceProvider)
    {
        return serviceProvider.GetRequiredService<SqliteContext>();
    }

    // Runs on every EF connection open. busy_timeout first so the one-time WAL
    // conversion (brief exclusive lock) and later lock waits are bounded instead of
    // failing immediately. journal_mode is persistent (idempotent no-op after first
    // run); synchronous and busy_timeout are per-connection, re-applied each open.
    private static void ApplyPragmas(DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            "PRAGMA busy_timeout=5000;" +
            "PRAGMA journal_mode=WAL;" +
            "PRAGMA synchronous=NORMAL;";
        command.ExecuteNonQuery();
    }
}

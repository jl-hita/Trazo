using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.EngineConfig;

// F9.3 (security): the operations that publish, activate or roll back an engine configuration are, today, refused everywhere except in a database that can be shown,
// from properties of the database itself, to be a disposable rehearsal one.
//
// Why not an actor or a role. The command line has no authentication: whoever can run it already holds the database connection of the host, so any "role", "actor" or
// "authorization reference" it accepted would be something the person at the keyboard types about themselves. TRAZO's real roles (superadmin and the rest) exist only for
// the web application, where they come from a signed-in, verified account; nothing of that reaches a console. So the command line does not pretend to authorize: it refuses
// the writes unless the target is provably a rehearsal database, and an owner's real authorization will need an authenticated path that does not exist yet
// (docs/f9-implementation.md, "Enabling real operations").
//
// What "provably a rehearsal database" means, checked here and nowhere else, on the connection the write would use (so there is no way to check one database and write to
// another), and fail-closed: any condition that cannot be read, or is not met, refuses.
//   PostgreSQL: the host is this machine (loopback), the database is named trazo_test_<32 hex> or trazo_rehearsal_<32 hex> (a random name nobody gives a real one), its
//               comment is exactly the marker below (set by whoever created the database, never by this code), and it holds no user accounts.
//   SQLite:     an in-memory database, or a file in the operating system's temporary folder named trazo-test-<32 hex>.db, with no user accounts (production is PostgreSQL).
//   Anything else (another provider, a remote host, another name, a database with accounts, a connection that cannot be read): refused.

public sealed record TargetFacts(string Provider, string? Host, string? Database, string? DataSource, string? DatabaseComment, long? UserAccounts);

public sealed record TargetVerdict(bool Allowed, string Description, string? Reason);

public static partial class EngineOperationTarget
{
    /// <summary>The comment a disposable PostgreSQL database must carry (COMMENT ON DATABASE ... IS '...'), written by whoever creates it.</summary>
    public const string RehearsalMarker = "trazo-disposable-rehearsal";

    [GeneratedRegex("^trazo_(test|rehearsal)_[0-9a-f]{32}$", RegexOptions.CultureInvariant)] private static partial Regex PostgresName();
    [GeneratedRegex("^trazo-test-[0-9a-f]{32}\\.db$", RegexOptions.CultureInvariant)] private static partial Regex SqliteFile();

    private static readonly string[] Loopback = ["localhost", "127.0.0.1", "::1"];

    /// <summary>The decision, from facts only. Pure: the tests drive it with every combination.</summary>
    public static TargetVerdict Judge(TargetFacts facts, string? temporaryFolder = null)
    {
        var description = $"{facts.Provider} host={facts.Host ?? "-"} database={facts.Database ?? facts.DataSource ?? "-"}";
        TargetVerdict Refused(string reason) => new(false, description, reason);

        if (facts.UserAccounts is null) return Refused("the number of user accounts could not be read");
        if (facts.UserAccounts != 0) return Refused($"the database holds {facts.UserAccounts} user account(s): a database with accounts is never a rehearsal database");

        if (facts.Provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            if (facts.Host is null || !Loopback.Contains(facts.Host, StringComparer.OrdinalIgnoreCase)) return Refused("the PostgreSQL server is not this machine");
            if (facts.Database is null || !PostgresName().IsMatch(facts.Database)) return Refused("the database name is not a disposable one (trazo_test_<32 hex> or trazo_rehearsal_<32 hex>)");
            if (!string.Equals(facts.DatabaseComment, RehearsalMarker, StringComparison.Ordinal)) return Refused("the database does not carry the rehearsal marker in its comment");
            return new(true, description, null);
        }
        if (facts.Provider.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var source = facts.DataSource ?? "";
            if (source.Equals(":memory:", StringComparison.OrdinalIgnoreCase) || source.Equals("file::memory:", StringComparison.OrdinalIgnoreCase) || source.Contains("mode=memory", StringComparison.OrdinalIgnoreCase))
                return new(true, description, null);
            if (source.Length == 0 || temporaryFolder is null) return Refused("the SQLite database is not an in-memory one nor a file in the temporary folder");
            string full;
            try { full = Path.GetFullPath(source); } catch (Exception) { return Refused("the SQLite data source is not a valid path"); }
            var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(temporaryFolder));
            var directory = Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(full) ?? "");
            if (!string.Equals(folder, directory, StringComparison.OrdinalIgnoreCase) || !SqliteFile().IsMatch(Path.GetFileName(full)))
                return Refused("the SQLite database is not a disposable file (trazo-test-<32 hex>.db in the temporary folder)");
            return new(true, description, null);
        }
        return Refused($"the provider {facts.Provider} is not one a rehearsal database can be proven on");
    }

    /// <summary>Reads the facts from the connection of <paramref name="db"/> and decides. Never throws: what cannot be read refuses.</summary>
    public static async Task<TargetVerdict> InspectAsync(TrazoDbContext db, CancellationToken ct = default)
    {
        string provider = db.Database.ProviderName ?? "unknown";
        try
        {
            var connection = db.Database.GetDbConnection();
            var builder = new DbConnectionStringBuilder { ConnectionString = connection.ConnectionString };
            string? Value(params string[] keys) => keys.Select(k => builder.TryGetValue(k, out var v) ? v?.ToString() : null).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
            var host = Value("Host", "Server");
            var database = Value("Database", "Initial Catalog");
            var dataSource = Value("Data Source", "DataSource", "Filename");
            string? comment = null;
            long? accounts = null;

            await db.Database.OpenConnectionAsync(ct);
            try
            {
                if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
                {
                    // The name the server itself reports, not the one in the connection string.
                    database = await ScalarAsync(connection, "SELECT current_database()", ct) as string ?? database;
                    comment = await ScalarAsync(connection, "SELECT shobj_description(d.oid, 'pg_database') FROM pg_database d WHERE d.datname = current_database()", ct) as string;
                }
                accounts = await ScalarAsync(connection, "SELECT COUNT(*) FROM users", ct) is { } n and not DBNull ? Convert.ToInt64(n) : null;
            }
            catch (DbException) { /* a table or catalog that cannot be read leaves the fact unknown, and unknown refuses */ }
            finally { await db.Database.CloseConnectionAsync(); }

            return Judge(new TargetFacts(provider, host, database, dataSource, comment, accounts), Path.GetTempPath());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new(false, provider, $"the target could not be verified ({ex.GetType().Name})");
        }
    }

    private static async Task<object?> ScalarAsync(DbConnection connection, string sql, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync(ct);
    }
}

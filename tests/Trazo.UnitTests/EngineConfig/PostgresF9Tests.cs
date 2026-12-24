using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F9 on a real PostgreSQL database built by the real migrations: the candidate is published, the database itself refuses to change what was published, two operators who
/// activate at the same time cannot both succeed, and the whole route (publish, activate, roll back) works against the real tables. Skipped, with the reason, when
/// TRAZO_TEST_POSTGRES is not set; the database is created for the test and dropped after it.
/// </summary>
public sealed class PostgresF9Tests : IDisposable
{
    private readonly string? _admin = PostgresSettings.Configured ? PostgresSettings.ConnectionString : null;
    private readonly string _database = $"trazo_test_{Guid.NewGuid():N}";

    private string ConnectionString => new NpgsqlConnectionStringBuilder(_admin) { Database = _database }.ConnectionString;

    private TrazoDbContext NewContext() => new(new DbContextOptionsBuilder<TrazoDbContext>().UseNpgsql(ConnectionString).Options);

    private async Task CreateDatabaseAsync()
    {
        await using (var admin = new NpgsqlConnection(_admin))
        {
            await admin.OpenAsync();
            await using var create = admin.CreateCommand();
            create.CommandText = $"CREATE DATABASE \"{_database}\"";
            await create.ExecuteNonQueryAsync();
            create.CommandText = $"COMMENT ON DATABASE \"{_database}\" IS '{EngineOperationTarget.RehearsalMarker}'";
            await create.ExecuteNonQueryAsync();
        }
        await using var db = NewContext();
        await db.Database.MigrateAsync();
        await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        await new EngineConfigPublisher(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
    }

    public void Dispose()
    {
        if (_admin is null) return;
        NpgsqlConnection.ClearAllPools();
        using var admin = new NpgsqlConnection(_admin);
        admin.Open();
        using var drop = admin.CreateCommand();
        drop.CommandText = $"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)";
        drop.ExecuteNonQuery();
    }

    private static EngineConfigOperations Operations(TrazoDbContext db)
    {
        var store = new EngineConfigStore(db, new EngineConfigCache());
        var service = new EngineConfigService(store, TimeProvider.System, NullLogger<EngineConfigService>.Instance);
        return new EngineConfigOperations(db, store, service, TimeProvider.System, NullLogger<EngineConfigOperations>.Instance);
    }

    private static EngineActivationRequest Request(int config, string hash, int active, string id) =>
        new(config, hash, "postgres-rehearsal", id, active, "rehearsal", true);

    [ScenarioFact]
    public async Task ARealPostgresDatabaseIsWritableOnlyWithTheMarkerTheHostTheNameAndNoAccounts()
    {
        await CreateDatabaseAsync();
        await using (var db = NewContext())
        {
            var verdict = await EngineOperationTarget.InspectAsync(db);
            Assert.True(verdict.Allowed, verdict.Reason);
        }
        // Without the marker in the database comment the same database, same name, same host is refused for every write, and reading still works.
        await using (var admin = new NpgsqlConnection(_admin))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText = $"COMMENT ON DATABASE \"{_database}\" IS NULL";
            await command.ExecuteNonQueryAsync();
        }
        await using (var db = NewContext())
        {
            var operations = Operations(db);
            var published = await operations.PublishAsync(true, null);
            Assert.False(published.Accepted);
            Assert.Contains(published.Findings, f => f.StartsWith("V-X06", StringComparison.Ordinal) && f.Contains("marker", StringComparison.Ordinal));
            Assert.False((await operations.ActivateAsync(Request(2, "0", 1, "no-marker"))).Accepted);
            Assert.Equal(1, await db.EngineConfigs.CountAsync());
            Assert.True((await operations.StatusAsync()).Accepted);
        }
        // With the marker but an account in the database: refused again.
        await using (var admin = new NpgsqlConnection(_admin))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText = $"COMMENT ON DATABASE \"{_database}\" IS '{EngineOperationTarget.RehearsalMarker}'";
            await command.ExecuteNonQueryAsync();
        }
        await using (var db = NewContext())
        {
            var now = DateTimeOffset.UtcNow;
            db.Users.Add(new Trazo.Domain.Identity.TrazoUser { Id = Guid.NewGuid(), Email = "a@trazo.test", NormalizedEmail = "A@TRAZO.TEST", DisplayName = "a", Role = "user", EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync();
            var report = await Operations(db).PublishAsync(true, null);
            Assert.False(report.Accepted);
            Assert.Contains(report.Findings, f => f.Contains("user account", StringComparison.Ordinal));
        }
    }

    [ScenarioFact]
    public async Task TheCandidateIsPublishedActivatedAndRolledBackOnTheRealTablesAndTheDatabaseRefusesToChangeWhatWasPublished()
    {
        await CreateDatabaseAsync();
        string hash;
        await using (var db = NewContext())
        {
            var published = await Operations(db).PublishAsync(true, null);
            Assert.True(published.Accepted, string.Join("; ", published.Findings));
            hash = published.ManifestHash!;
        }
        await using (var db = NewContext())
        {
            var again = await Operations(db).PublishAsync(true, null);
            Assert.False(again.Executed);
            Assert.Equal(2, await db.EngineConfigs.CountAsync());
        }
        foreach (var statement in new[]
        {
            "UPDATE engine_priority_models SET \"Note\" = 'x' WHERE \"Version\" = 1", "DELETE FROM engine_priority_models WHERE \"Version\" = 1",
            "UPDATE engine_selection_rules SET \"Note\" = 'x' WHERE \"Version\" = 1", "DELETE FROM engine_selection_rules WHERE \"Version\" = 1",
            "UPDATE engine_configs SET \"Note\" = 'x' WHERE \"ConfigId\" = 2", "DELETE FROM engine_configs WHERE \"ConfigId\" = 2",
            "UPDATE engine_contribution_sets SET \"Note\" = 'x' WHERE \"Version\" = 1"
        })
        {
            await using var db = NewContext();
            await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(statement));
        }
        await using (var db = NewContext())
        {
            var activated = await Operations(db).ActivateAsync(Request(2, hash, 1, "pg-activate"));
            Assert.True(activated.Executed, string.Join("; ", activated.Findings));
        }
        await using (var db = NewContext())
        {
            var legacy = (await db.EngineConfigs.SingleAsync(c => c.ConfigId == 1)).ConfigHash;
            var back = await Operations(db).RollbackAsync(Request(-1, legacy, 2, "pg-rollback"), targetIsPrevious: true);
            Assert.True(back.Executed, string.Join("; ", back.Findings));
            Assert.Equal(3, await db.EngineActivations.CountAsync());
            Assert.Equal(1, await db.EngineContributionSets.CountAsync());
        }
    }

    [ScenarioFact]
    public async Task TwoOperatorsWhoActivateAtTheSameTimeCannotBothSucceed()
    {
        await CreateDatabaseAsync();
        string hash;
        await using (var db = NewContext())
            hash = (await Operations(db).PublishAsync(true, null)).ManifestHash!;

        async Task<EngineOperationReport> TryAsync(string id)
        {
            await using var db = NewContext();
            return await Operations(db).ActivateAsync(Request(2, hash, 1, id));
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(() => TryAsync("pg-race-" + i))));
        Assert.Equal(1, results.Count(r => r.Executed));
        await using var check = NewContext();
        Assert.Equal(2, await check.EngineActivations.CountAsync());
    }
}

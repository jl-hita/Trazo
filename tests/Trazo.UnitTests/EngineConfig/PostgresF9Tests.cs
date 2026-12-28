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

    /// <summary>
    /// Scenario E on the real tables: configuration 1 was captured without the two D-35 exercises, the seeder holds the active one inactive, V-A41 accepts only that difference,
    /// the catalog addition is published and activated by the operations (the only activation there is), and the next seeder run switches the exercise on.
    /// </summary>
    [ScenarioFact]
    public async Task AHeldExerciseIsSwitchedOnBySeedingOnlyAfterTheAdditionThatCoversItIsActivated()
    {
        const string seated = "seated-dumbbell-overhead-tricep-extension";
        const string pullover = "dumbbell-pullover";
        await CreateDatabaseAsync();                                                // migrated, seeded, captured (rehearsal marker set)
        await using (var db = NewContext())
        {
            // Production as of 20 December: the configuration was captured from a catalog that did not have the two exercises.
            await db.Database.ExecuteSqlRawAsync($"DELETE FROM exercise_catalog_translations WHERE exercise_id IN ('{seated}','{pullover}')");
            await db.Database.ExecuteSqlRawAsync($"DELETE FROM exercise_catalog WHERE exercise_id IN ('{seated}','{pullover}')");
        }
        async Task SeedAsync()
        {
            await using var db = NewContext();
            var guard = new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
            await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance, guard).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        }
        async Task<bool> ActiveAsync(string id) { await using var db = NewContext(); return (await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == id)).IsActive; }
        async Task<string> SmokeAsync()
        {
            await using var db = NewContext();
            var service = new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
            var report = await new EngineFunctionalSmokeService(db, service).RunAsync();
            return string.Join("; ", report.Results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}"));
        }

        await SeedAsync();
        Assert.False(await ActiveAsync(seated));
        Assert.False(await ActiveAsync(pullover));
        Assert.Equal("", await SmokeAsync());
        await SeedAsync();
        Assert.False(await ActiveAsync(seated));                                    // still covered by nothing: still held

        string setHash, modelHash, manifestHash;
        await using (var db = NewContext())
        {
            var store = new EngineConfigStore(db, new EngineConfigCache());
            setHash = (await store.GetContributionSetAsync(1))!.Hash();
            modelHash = (await store.GetPriorityModelAsync(0))!.Hash();
            var preview = await Operations(db).PublishCatalogAdditionAsync(new CatalogAdditionRequest("d35-two-exercises", setHash, modelHash, null), execute: false);
            Assert.True(preview.Accepted, string.Join("; ", preview.Findings));
            manifestHash = preview.ManifestHash!;
        }

        // V-A41: the held difference (row inactive, declaration active) is accepted; the other one (row active, declaration inactive) is not.
        await using (var db = NewContext()) await db.Database.ExecuteSqlRawAsync($"UPDATE exercise_catalog SET \"IsActive\" = TRUE WHERE exercise_id = '{pullover}'");
        await using (var db = NewContext())
        {
            var refused = await Operations(db).PublishCatalogAdditionAsync(new CatalogAdditionRequest("d35-two-exercises", setHash, modelHash, manifestHash), execute: true);
            Assert.False(refused.Executed);
            Assert.Contains(refused.Findings, f => f.StartsWith("V-A41 " + pullover));
        }
        await using (var db = NewContext()) await db.Database.ExecuteSqlRawAsync($"UPDATE exercise_catalog SET \"IsActive\" = FALSE WHERE exercise_id = '{pullover}'");

        int configId;
        await using (var db = NewContext())
        {
            var published = await Operations(db).PublishCatalogAdditionAsync(new CatalogAdditionRequest("d35-two-exercises", setHash, modelHash, manifestHash), execute: true);
            Assert.True(published.Executed, string.Join("; ", published.Findings));
            configId = published.Manifest!.ConfigId;
        }
        await SeedAsync();
        Assert.False(await ActiveAsync(seated));                                    // published is not in force
        Assert.Equal("", await SmokeAsync());                      // the held exercise is still inactive, so the check still holds

        await using (var db = NewContext())
        {
            var activated = await Operations(db).ActivateAsync(Request(configId, manifestHash, 1, "pg-held"));
            Assert.True(activated.Executed, string.Join("; ", activated.Findings));
        }
        Assert.False(await ActiveAsync(seated));                                    // activating the configuration does not touch the catalog
        await SeedAsync();
        Assert.True(await ActiveAsync(seated));                                     // now covered: the seed switches it on
        Assert.False(await ActiveAsync(pullover));                                  // the seed says inactive and nothing changes that
        Assert.Equal("", await SmokeAsync());
        await using var check = NewContext();
        Assert.Equal(2, await check.EngineActivations.CountAsync());                // the legacy one and the one the operator made; the seeder activated nothing
        Assert.Equal(2, await check.EngineConfigs.CountAsync());
    }
}

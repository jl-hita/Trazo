using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// On a real PostgreSQL database built by the real migrations: the engine configuration tables exist, the legacy configuration
/// publishes into them, and the database itself (not only the application) refuses to change or remove what was published.
/// Skipped, with the reason, when TRAZO_TEST_POSTGRES is not set.
/// </summary>
public sealed class PostgresEngineConfigTests : IDisposable
{
    private readonly string? _admin = PostgresSettings.Configured ? PostgresSettings.ConnectionString : null;
    private readonly string _database = $"trazo_test_{Guid.NewGuid():N}";

    private string ConnectionString => new NpgsqlConnectionStringBuilder(_admin) { Database = _database }.ConnectionString;

    private async Task<TrazoDbContext> NewDatabaseAsync()
    {
        await using (var admin = new NpgsqlConnection(_admin))
        {
            await admin.OpenAsync();
            await using var create = admin.CreateCommand();
            create.CommandText = $"CREATE DATABASE \"{_database}\"";
            await create.ExecuteNonQueryAsync();
        }
        var db = new TrazoDbContext(new DbContextOptionsBuilder<TrazoDbContext>().UseNpgsql(ConnectionString).Options);
        await db.Database.MigrateAsync();
        return db;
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

    /// <summary>The catalog as an installation that has been running has it (the configuration is captured from it), then the publication.</summary>
    private static async Task<EnginePublishReport> PublishAsync(TrazoDbContext db, EngineConfigPublisher? publisher = null)
    {
        if (!await db.ExerciseCatalog.AnyAsync())
            await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        return await (publisher ?? new EngineConfigPublisher(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance)).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
    }

    [ScenarioFact]
    public async Task TheMigrationCreatesTheTablesAndPublishingTwiceWritesOnce()
    {
        await using var db = await NewDatabaseAsync();
        await db.Database.MigrateAsync();                                         // a second run changes nothing
        var publisher = new EngineConfigPublisher(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance);
        var first = await PublishAsync(db, publisher);
        var second = await PublishAsync(db, publisher);
        Assert.Equal(5, first.Inserted.Count);
        Assert.Empty(second.Inserted);
        Assert.False(second.HasDrift);
        Assert.Equal(1, await db.EngineActivations.CountAsync());
    }

    [ScenarioFact]
    public async Task TheGovernanceAuditIsCreatedByTheMigrationAndTheDatabaseRefusesToChangeOrRemoveAnEvent()
    {
        await using var db = await NewDatabaseAsync();
        db.EngineAuditEvents.Add(new Trazo.Domain.Engine.EngineAuditEvent
        {
            EventId = "ea-postgres-1", OccurredAt = DateTimeOffset.UtcNow, Operation = "activate", Component = "configuration", ActorUserId = Guid.NewGuid(), ActorRole = "superadmin",
            ProofKind = "password+totp", ConfigId = 2, PreviousConfigId = 1, HashesJson = "{}", Outcome = "executed", CorrelationId = "trace-1"
        });
        await db.SaveChangesAsync();
        Assert.Equal(1, await db.EngineAuditEvents.CountAsync());
        // Not even a statement outside the application can rewrite, delete or empty it.
        foreach (var sql in new[] { "UPDATE engine_audit_events SET \"Outcome\" = 'refused'", "DELETE FROM engine_audit_events", "TRUNCATE engine_audit_events" })
        {
            var failure = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Contains("append-only", failure.ToString());
        }
        Assert.Equal("executed", (await db.EngineAuditEvents.AsNoTracking().SingleAsync()).Outcome);
        // The unique public id and the indexes the filters use exist.
        var duplicate = new Trazo.Domain.Engine.EngineAuditEvent
        {
            EventId = "ea-postgres-1", OccurredAt = DateTimeOffset.UtcNow, Operation = "activate", Component = "configuration", ActorRole = "superadmin", ProofKind = "none",
            Outcome = "refused", CorrelationId = "trace-2"
        };
        db.EngineAuditEvents.Add(duplicate);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var indexes = connection.CreateCommand();
        indexes.CommandText = "SELECT count(*) FROM pg_indexes WHERE tablename = 'engine_audit_events'";
        Assert.Equal(6L, await indexes.ExecuteScalarAsync());   // the primary key and the five of the migration
    }

    [ScenarioTheory]
    [InlineData("UPDATE engine_contribution_sets SET \"Note\" = 'x'")]
    [InlineData("UPDATE engine_priority_models SET \"Note\" = 'x'")]
    [InlineData("UPDATE engine_selection_rules SET \"Note\" = 'x'")]
    [InlineData("UPDATE engine_configs SET \"Note\" = 'x'")]
    [InlineData("UPDATE engine_activations SET \"Reason\" = 'x'")]
    [InlineData("DELETE FROM engine_activations")]
    [InlineData("DELETE FROM engine_configs")]
    [InlineData("TRUNCATE engine_activations")]
    [InlineData("TRUNCATE engine_contribution_sets CASCADE")]
    public async Task TheDatabaseRefusesToChangeOrRemovePublishedRows(string statement)
    {
        await using var db = await NewDatabaseAsync();
        await PublishAsync(db);

        var failure = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(statement));
        Assert.Contains("append-only", failure.ToString());
        Assert.Equal(1, await db.EngineActivations.CountAsync());
        Assert.Equal(1, await db.EngineContributionSets.CountAsync());
    }

    [ScenarioFact]
    public async Task AnActivationCanStillBeAppendedAndTheLogKeepsItsOrder()
    {
        await using var db = await NewDatabaseAsync();
        await PublishAsync(db);
        db.EngineActivations.Add(new Trazo.Domain.Engine.EngineActivation
        {
            ActivationId = "a2", ConfigId = 1, Scope = "global", ActivatedAt = DateTimeOffset.UtcNow.AddMinutes(1), ActorRole = "superadmin", Reason = "test", Shadow = true
        });
        await db.SaveChangesAsync();
        var log = await new EngineConfigStore(db).LoadLogAsync();
        Assert.Equal(["legacy-1-initial", "a2"], log.Select(l => l.ActivationId));
        Assert.True(log[1].Id > log[0].Id);
    }
}

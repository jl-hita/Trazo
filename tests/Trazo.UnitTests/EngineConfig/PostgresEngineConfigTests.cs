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
    public async Task TheSeederHoldsBackWhatTheConfigurationInForceDoesNotCover_AndTheSmokePasses()
    {
        await using var probe = await NewDatabaseAsync();
        await SeederCoverageGuardTests.Scenario.RunAsync(() => new TrazoDbContext(new DbContextOptionsBuilder<TrazoDbContext>().UseNpgsql(ConnectionString).Options));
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
        Assert.Equal(7L, await indexes.ExecuteScalarAsync());   // the primary key, the five of the first migration and the pseudonym one
    }

    private static Trazo.Domain.Identity.TrazoUser NewUser(string email, string role = "superadmin") => new()
    {
        Id = Guid.NewGuid(), Email = email, NormalizedEmail = email.ToUpperInvariant(), DisplayName = "x", Role = role, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    [ScenarioFact]
    public async Task TheAuditPseudonymLinkIsRemovedByTheDatabaseWithTheAccountAndCannotBeCreatedForAnAccountThatIsGone()
    {
        await using var db = await NewDatabaseAsync();
        var user = NewUser("pg-actor@example.com");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var pseudonym = await EngineAuditActors.ResolveAsync(db, user.Id, CancellationToken.None);
        Assert.StartsWith("aa-", pseudonym);
        Assert.Equal(pseudonym, await EngineAuditActors.ResolveAsync(db, user.Id, CancellationToken.None));   // stable
        db.EngineAuditEvents.Add(new Trazo.Domain.Engine.EngineAuditEvent
        {
            EventId = "ea-pg-pseudonym", OccurredAt = DateTimeOffset.UtcNow, Operation = "activate", Component = "configuration", AuditActorId = pseudonym, ActorRole = "superadmin",
            ProofKind = "password+totp", HashesJson = "{}", Outcome = "executed", CorrelationId = "t"
        });
        await db.SaveChangesAsync();

        // A delete from outside the application (not through AccountService) removes the link as well: the foreign key cascades.
        await db.Database.ExecuteSqlRawAsync("DELETE FROM users WHERE \"Id\" = {0}", user.Id);
        Assert.Equal(0, await db.EngineAuditActors.CountAsync());
        var event0 = await db.EngineAuditEvents.AsNoTracking().SingleAsync();
        Assert.Equal(pseudonym, event0.AuditActorId);   // the event survives, untouched
        Assert.Null(event0.ActorUserId);
        // A request that was in flight when the account disappeared cannot recreate the link.
        db.ChangeTracker.Clear();
        Assert.Null(await EngineAuditActors.ResolveAsync(db, user.Id, CancellationToken.None));
        Assert.Equal(0, await db.EngineAuditActors.CountAsync());
        // Two pseudonyms can never be the same.
        var a = NewUser("pg-a@example.com"); var b = NewUser("pg-b@example.com");
        db.Users.AddRange(a, b);
        await db.SaveChangesAsync();
        Assert.NotEqual(await EngineAuditActors.ResolveAsync(db, a.Id, CancellationToken.None), await EngineAuditActors.ResolveAsync(db, b.Id, CancellationToken.None));
    }

    [ScenarioFact]
    public async Task TheMigrationConvertsLegacyEventsNotesAndActivationLines_KeepsTheTablesAppendOnly_AndIsRepeatable()
    {
        await using var db = await NewDatabaseAsync();
        await PublishAsync(db);
        var living = NewUser("legacy-living@example.com");
        db.Users.Add(living);
        await db.SaveChangesAsync();
        var gone = Guid.NewGuid();   // an account deleted before the pseudonym existed
        // The legacy state: events and lines written with the account id (the migration that introduced them did not know the pseudonym).
        db.EngineAuditEvents.AddRange(
            Legacy("ea-legacy-1", living.Id), Legacy("ea-legacy-2", living.Id), Legacy("ea-legacy-3", gone), Legacy("ea-legacy-4", null));
        db.EngineActivations.Add(new Trazo.Domain.Engine.EngineActivation
        {
            ActivationId = "legacy-act", ConfigId = 1, Scope = "global", ActivatedAt = DateTimeOffset.UtcNow, ActorRole = "superadmin", Shadow = false,
            Reason = $"test [activate; manifest abc; actor {living.Id}; proof password+totp; reference r; replaces 1]"
        });
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync($"""
            ALTER TABLE engine_configs DISABLE TRIGGER USER;
            UPDATE engine_configs SET "Note" = 'Published, not activated. Author {gone}; proof password+totp.' WHERE "ConfigId" = 1;
            ALTER TABLE engine_configs ENABLE TRIGGER USER;
            """);

        await db.Database.ExecuteSqlRawAsync(EngineAuditActorBackfill.Sql);

        var events = await db.EngineAuditEvents.AsNoTracking().OrderBy(e => e.EventId).ToListAsync();
        Assert.All(events, e => Assert.Null(e.ActorUserId));
        var livingPseudonym = await db.EngineAuditActors.Where(a => a.UserId == living.Id).Select(a => a.AuditActorId).SingleAsync();
        Assert.Equal(livingPseudonym, events[0].AuditActorId);
        Assert.Equal(livingPseudonym, events[1].AuditActorId);                       // one account, one pseudonym
        Assert.StartsWith("aa-", events[2].AuditActorId);
        Assert.NotEqual(livingPseudonym, events[2].AuditActorId);                    // a deleted account gets its own
        Assert.Null(events[3].AuditActorId);                                         // an event that never had an actor stays that way
        Assert.Equal(1, await db.EngineAuditActors.CountAsync());                    // nothing links the deleted account's pseudonym to anything
        Assert.All(events, e => Assert.Equal("superadmin", e.ActorRole));
        Assert.DoesNotContain(living.Id.ToString(), (await db.EngineActivations.AsNoTracking().SingleAsync(a => a.ActivationId == "legacy-act")).Reason);
        Assert.Contains(livingPseudonym, (await db.EngineActivations.AsNoTracking().SingleAsync(a => a.ActivationId == "legacy-act")).Reason);
        var note = (await db.EngineConfigs.AsNoTracking().SingleAsync(c => c.ConfigId == 1)).Note;
        Assert.DoesNotContain(gone.ToString(), note);
        Assert.Contains(events[2].AuditActorId!, note);

        // The tables are append-only again once the statement is over, and running it again changes nothing.
        foreach (var sql in new[] { "UPDATE engine_audit_events SET \"Outcome\" = 'x'", "DELETE FROM engine_audit_events", "UPDATE engine_activations SET \"Reason\" = 'x'", "UPDATE engine_configs SET \"Note\" = 'x'" })
            Assert.Contains("append-only", (await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(sql))).ToString());
        await db.Database.ExecuteSqlRawAsync(EngineAuditActorBackfill.Sql);
        Assert.Equal(events.Select(e => e.AuditActorId), (await db.EngineAuditEvents.AsNoTracking().OrderBy(e => e.EventId).ToListAsync()).Select(e => e.AuditActorId));

        static Trazo.Domain.Engine.EngineAuditEvent Legacy(string id, Guid? actor) => new()
        {
            EventId = id, OccurredAt = DateTimeOffset.UtcNow, Operation = "activate", Component = "configuration", ActorUserId = actor, ActorRole = "superadmin",
            ProofKind = "password+totp", HashesJson = "{}", Outcome = "executed", CorrelationId = "legacy"
        };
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

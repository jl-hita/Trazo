using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Trazo.Application.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The learning migrations on a real PostgreSQL: they apply on an empty database, create the indexes the code relies on (the unique ones
/// that make every update idempotent, the partial one that allows a single pending proposal per plan), cascade with the user and the plan,
/// and go down and up again. Runs only in the CI job "postgres" (TRAZO_TEST_POSTGRES).
/// </summary>
[Trait("Category", "Postgres")]
public sealed class PostgresMigrationTests : IDisposable
{
    private const string BeforeLearning = "20261124100000_PlanMusclePriorities";
    private readonly string _admin = PostgresSettings.ConnectionString;
    private readonly string _name = $"trazo_mig_{Guid.NewGuid():N}";
    private readonly string _connection;

    public PostgresMigrationTests()
    {
        Execute(_admin, $"CREATE DATABASE \"{_name}\"");
        _connection = new NpgsqlConnectionStringBuilder(_admin) { Database = _name }.ConnectionString;
    }

    public void Dispose()
    {
        NpgsqlConnection.ClearAllPools();
        Execute(_admin, $"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)");
    }

    private static void Execute(string connection, string sql)
    {
        using var c = new NpgsqlConnection(connection);
        c.Open();
        using var command = c.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static List<string> Query(string connection, string sql)
    {
        using var c = new NpgsqlConnection(connection);
        c.Open();
        using var command = c.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read()) rows.Add(reader.GetString(0));
        return rows;
    }

    private TrazoDbContext Context() => new(new DbContextOptionsBuilder<TrazoDbContext>().UseNpgsql(_connection).Options);

    private static readonly string[] LearningTables = ["muscle_week_observations", "longitudinal_decisions", "frequency_proposals"];

    [ScenarioFact]
    public void The_migrations_apply_on_an_empty_database_with_the_expected_indexes_and_cascades()
    {
        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());

        var tables = Query(_connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'");
        foreach (var table in LearningTables) Assert.Contains(table, tables);

        var indexes = Query(_connection, "SELECT indexname || ' ' || indexdef FROM pg_indexes WHERE schemaname = 'public'");
        Assert.Contains(indexes, i => i.Contains("IX_muscle_week_observations_UserId_PlanId_Period_Muscle") && i.Contains("UNIQUE"));
        Assert.Contains(indexes, i => i.Contains("IX_longitudinal_decisions_PlanId_MesocycleSequence_Muscle") && i.Contains("UNIQUE"));
        Assert.Contains(indexes, i => i.Contains("IX_frequency_proposals_PlanId ") && i.Contains("UNIQUE") && i.Contains("'pending'"));

        // Every learning table goes with its user and its plan.
        var cascades = Query(_connection,
            "SELECT conrelid::regclass::text || ' -> ' || confrelid::regclass::text FROM pg_constraint WHERE contype = 'f' AND confdeltype = 'c'");
        foreach (var table in LearningTables)
        {
            Assert.Contains($"{table} -> users", cascades);
            Assert.Contains($"{table} -> training_plans", cascades);
        }
    }

    [ScenarioFact]
    public void The_learning_migrations_go_down_and_up_again_without_touching_the_rest()
    {
        using (var db = Context()) db.Database.Migrate();
        using (var db = Context())
        {
            var migrator = db.GetService<IMigrator>();
            migrator.Migrate(BeforeLearning);
        }
        var down = Query(_connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'");
        foreach (var table in LearningTables) Assert.DoesNotContain(table, down);
        Assert.Contains("training_plans", down);
        Assert.Contains("plan_adaptations", down);

        using (var db = Context()) db.Database.Migrate();
        var up = Query(_connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'");
        foreach (var table in LearningTables) Assert.Contains(table, up);
    }

    private const string BeforeSegments = "20261206100000_ExercisePlanningMetadata";

    [ScenarioFact]
    public void The_segment_migration_keeps_every_logged_set_as_a_main_set_and_goes_down_and_up_again()
    {
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeSegments);
        var (user, plan, block, session, log) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'" });
        InsertMinimalRow("training_plans", new()
        {
            ["Id"] = $"'{plan}'", ["UserId"] = $"'{user}'", ["Status"] = "'Archived'", ["Origin"] = "'Generated'", ["SchedulingMode"] = "'Calendar'"
        });
        InsertMinimalRow("training_mesocycles", new() { ["Id"] = $"'{block}'", ["PlanId"] = $"'{plan}'", ["Sequence"] = "1" });
        InsertMinimalRow("planned_sessions", new()
        {
            ["Id"] = $"'{session}'", ["PlanId"] = $"'{plan}'", ["MesocycleId"] = $"'{block}'", ["PrescriptionJson"] = "'{\"exercises\":[]}'", ["Status"] = "'Planned'"
        });
        InsertMinimalRow("workout_logs", new()
        {
            ["Id"] = $"'{log}'", ["UserId"] = $"'{user}'", ["PlanId"] = $"'{plan}'", ["PlannedSessionId"] = $"'{session}'", ["Outcome"] = "'Completed'"
        });
        InsertMinimalRow("workout_set_logs", new() { ["WorkoutLogId"] = $"'{log}'", ["ExerciseId"] = "'curl'", ["SetNumber"] = "1" });

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());
        const string Rows = "SELECT concat_ws('|', \"ExerciseId\", \"SetNumber\", \"SegmentIndex\") FROM workout_set_logs ORDER BY \"SegmentIndex\"";
        Assert.Equal(["curl|1|0"], Query(_connection, Rows));

        // Written explicitly: the helper leaves out columns that have a default, and the segment is one.
        var segment = "INSERT INTO workout_set_logs (\"Id\", \"WorkoutLogId\", \"ExerciseId\", \"SetNumber\", \"SegmentIndex\", \"Completed\", \"PainReported\") " +
            $"VALUES (gen_random_uuid(), '{log}', 'curl', 1, 1, true, false)";
        Execute(_connection, segment);
        Assert.Equal(["curl|1|0", "curl|1|1"], Query(_connection, Rows));
        Assert.ThrowsAny<Exception>(() => Execute(_connection, segment));

        // Going down keeps the sets and drops the segments, which the previous version cannot hold.
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeSegments);
        Assert.Equal("curl", Query(_connection, "SELECT \"ExerciseId\" FROM workout_set_logs").Single());
        using (var db = Context()) db.Database.Migrate();
        Assert.Equal(["curl|1|0"], Query(_connection, Rows));
    }

    [ScenarioFact]
    public void The_priority_lifts_migration_gives_every_existing_plan_no_lifts_and_goes_down_and_up_again()
    {
        const string BeforeLifts = "20261222100000_ManualPlanObjective";
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeLifts);
        var user = Guid.NewGuid();
        InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'", ["Email"] = $"'{user}'", ["NormalizedEmail"] = $"'{user}'" });
        InsertMinimalRow("training_plans", new()
        {
            ["UserId"] = $"'{user}'", ["Status"] = "'Active'", ["Origin"] = "'Generated'", ["SchedulingMode"] = "'Calendar'", ["MacrocycleName"] = "'Antes'"
        });

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());
        const string CatalogColumn = "SELECT column_name FROM information_schema.columns WHERE table_name = 'exercise_catalog' AND column_name = 'LiftSpecificity'";
        Assert.Single(Query(_connection, CatalogColumn));
        // What a plan had before is what it has now: no lifts, and nothing else of the row touched.
        Assert.Equal(["Antes|[]"], Query(_connection, "SELECT \"MacrocycleName\" || '|' || \"PriorityLifts\" FROM training_plans"));

        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeLifts);
        Assert.DoesNotContain("PriorityLifts", Query(_connection, "SELECT column_name FROM information_schema.columns WHERE table_name = 'training_plans'"));
        Assert.Empty(Query(_connection, CatalogColumn));
        Assert.Equal(["Antes"], Query(_connection, "SELECT \"MacrocycleName\" FROM training_plans"));
        using (var db = Context()) db.Database.Migrate();
    }

    private const string BeforeTrace = "20261126100000_FrequencyProposals";
    private const string BeforePrescriptionHistory = "20261127100000_MesocycleGenerationTrace";
    private const string BeforeSessionVersion = "20261128100000_PrescriptionAdaptationHistory";

    [ScenarioFact]
    public void The_strategy_migration_gives_existing_express_plans_their_rule_leaves_the_others_alone_and_goes_down_and_up_again()
    {
        const string BeforeStrategy = "20261213100000_ExerciseStimulusAndRepRanges";
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeStrategy);
        void Plan(string name, string origin, int minutes)
        {
            var user = Guid.NewGuid();
            InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'", ["Email"] = $"'{user}'", ["NormalizedEmail"] = $"'{user}'" });
            InsertMinimalRow("training_plans", new()
            {
                ["UserId"] = $"'{user}'", ["Status"] = "'Active'", ["Origin"] = $"'{origin}'", ["SchedulingMode"] = "'Calendar'",
                ["MacrocycleName"] = $"'{name}'", ["MaxSessionMinutes"] = $"{minutes}"
            });
        }
        // The express program as it was when the migration was written; it has since left the library.
        var express = (Name: "Hipertrofia exprés · 3 días", Strategy: new ProgramStrategy("express-hypertrophy-3", 1, 25));
        Plan(express.Name, "Generated", 25);
        Plan(express.Name, "Manual", 180);
        Plan(ProgramLibrary.Find("full-body-3")!.Name, "Generated", 60);
        Plan("Mi plan", "Generated", 75);

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());

        const string Rows = "SELECT concat_ws('|', \"MacrocycleName\", \"Origin\", \"MaxSessionMinutes\", coalesce(\"GenerationStrategyJson\", '-')) " +
            "FROM training_plans ORDER BY \"MaxSessionMinutes\"";
        var rows = Query(_connection, Rows);
        Assert.Equal(4, rows.Count);
        // What the migration writes is exactly what the application writes for a new plan of that program.
        Assert.Equal($"{express.Name}|Generated|25|{express.Strategy.ToJson()}", rows[0]);
        Assert.All(rows.Skip(1), row => Assert.EndsWith("|-", row));

        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeStrategy);
        Assert.DoesNotContain("GenerationStrategyJson", Query(_connection,
            "SELECT column_name FROM information_schema.columns WHERE table_name = 'training_plans'"));
        Assert.Equal("4", Query(_connection, "SELECT count(*)::text FROM training_plans").Single());
        using (var db = Context()) db.Database.Migrate();
    }

    [ScenarioFact]
    public void The_proposal_text_migration_keeps_the_proposals_accepts_long_texts_and_goes_down_and_up_again()
    {
        const string BeforeText = "20261214100000_PlanGenerationStrategy";
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeText);
        var (user, plan) = (Guid.NewGuid(), Guid.NewGuid());
        InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'" });
        InsertMinimalRow("training_plans", new()
        {
            ["Id"] = $"'{plan}'", ["UserId"] = $"'{user}'", ["Status"] = "'Active'", ["Origin"] = "'Generated'", ["SchedulingMode"] = "'Calendar'"
        });
        InsertMinimalRow("frequency_proposals", new()
        {
            ["PlanId"] = $"'{plan}'", ["UserId"] = $"'{user}'", ["Status"] = "'accepted'", ["Reason"] = "'short'", ["PreviewJson"] = "'{}'"
        });
        const string Rows = "SELECT concat_ws('|', length(\"Reason\"), length(\"PreviewJson\")) FROM frequency_proposals";
        const string Lengthen = "UPDATE frequency_proposals SET \"Reason\" = repeat('r', 1000), \"PreviewJson\" = repeat('p', 9000)";
        Assert.ThrowsAny<Exception>(() => Execute(_connection, Lengthen));

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());
        Assert.Equal("5|2", Query(_connection, Rows).Single());
        Execute(_connection, Lengthen);
        Assert.Equal("1000|9000", Query(_connection, Rows).Single());

        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeText);
        Assert.Equal("900|4", Query(_connection, Rows).Single());
        using (var db = Context()) db.Database.Migrate();
    }

    /// <summary>Inserts one row giving a neutral value to every NOT NULL column without a default, so the test does not depend on the table's full shape.</summary>
    private void InsertMinimalRow(string table, Dictionary<string, string> values)
    {
        var columns = Query(_connection,
            $"SELECT column_name || '|' || data_type FROM information_schema.columns WHERE table_schema = 'public' AND table_name = '{table}' " +
            "AND is_nullable = 'NO' AND column_default IS NULL");
        var names = new List<string>();
        var literals = new List<string>();
        foreach (var column in columns)
        {
            var (name, type) = (column.Split('|')[0], column.Split('|')[1]);
            names.Add($"\"{name}\"");
            literals.Add(values.TryGetValue(name, out var given) ? given : type switch
            {
                "uuid" => "gen_random_uuid()",
                "integer" or "bigint" or "smallint" or "numeric" => "1",
                "boolean" => "false",
                "date" => "current_date",
                var t when t.StartsWith("timestamp") => "now()",
                _ => "'x'"
            });
        }
        Execute(_connection, $"INSERT INTO {table} ({string.Join(", ", names)}) VALUES ({string.Join(", ", literals)})");
    }

    [ScenarioFact]
    public void The_trace_migration_keeps_existing_blocks_untraced_and_goes_down_and_up_again()
    {
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeTrace);
        var user = Guid.NewGuid();
        var plan = Guid.NewGuid();
        InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'" });
        InsertMinimalRow("training_plans", new()
        {
            ["Id"] = $"'{plan}'", ["UserId"] = $"'{user}'", ["Status"] = "'Archived'", ["Origin"] = "'Generated'", ["SchedulingMode"] = "'Calendar'"
        });
        InsertMinimalRow("training_mesocycles", new() { ["PlanId"] = $"'{plan}'", ["Sequence"] = "1" });

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());

        // The block that existed has no trace and no invented values; the data is still there.
        var row = Query(_connection,
            "SELECT concat_ws('|', \"Sequence\", \"GenerationSnapshotJson\" IS NULL, \"SnapshotSchemaVersion\" IS NULL, \"EngineVersion\" IS NULL, " +
            "\"CatalogFingerprint\" IS NULL, \"GeneratedAt\" IS NULL) FROM training_mesocycles").Single();
        Assert.Equal("1|t|t|t|t|t", row); // PostgreSQL renders a boolean as t/f
        Assert.Contains(Query(_connection, "SELECT conname FROM pg_constraint WHERE conrelid = 'training_mesocycles'::regclass"),
            c => c == "CK_training_mesocycles_trace_complete");

        // A half-written trace is refused by the database.
        Assert.ThrowsAny<Exception>(() => Execute(_connection, "UPDATE training_mesocycles SET \"EngineVersion\" = '0.11.1'"));

        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeTrace);
        Assert.DoesNotContain("EngineVersion", Query(_connection,
            "SELECT column_name FROM information_schema.columns WHERE table_name = 'training_mesocycles'"));
        Assert.Equal("1", Query(_connection, "SELECT \"Sequence\"::text FROM training_mesocycles").Single());
        using (var db = Context()) db.Database.Migrate();
    }

    [ScenarioFact]
    public void The_prescription_history_migration_leaves_existing_sessions_and_adaptations_untouched_and_goes_down_and_up_again()
    {
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforePrescriptionHistory);
        var (user, plan, block) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'" });
        InsertMinimalRow("training_plans", new()
        {
            ["Id"] = $"'{plan}'", ["UserId"] = $"'{user}'", ["Status"] = "'Archived'", ["Origin"] = "'Generated'", ["SchedulingMode"] = "'Calendar'"
        });
        InsertMinimalRow("training_mesocycles", new() { ["Id"] = $"'{block}'", ["PlanId"] = $"'{plan}'", ["Sequence"] = "1" });
        InsertMinimalRow("planned_sessions", new()
        {
            ["PlanId"] = $"'{plan}'", ["MesocycleId"] = $"'{block}'", ["PrescriptionJson"] = "'{\"exercises\":[]}'", ["Status"] = "'Planned'"
        });
        InsertMinimalRow("plan_adaptations", new() { ["PlanId"] = $"'{plan}'", ["Kind"] = "'deload'", ["ExerciseIds"] = "'[]'" });

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());

        // What existed has no original and no invented trace; the prescription and the audit row are exactly as they were.
        Assert.Equal("{\"exercises\":[]}|t|t|t", Query(_connection,
            "SELECT concat_ws('|', \"PrescriptionJson\", \"OriginalPrescriptionJson\" IS NULL, \"OriginalPrescriptionSchemaVersion\" IS NULL, " +
            "\"PrescriptionSource\" IS NULL) FROM planned_sessions").Single());
        Assert.Equal("deload|t|t|t|t", Query(_connection,
            "SELECT concat_ws('|', \"Kind\", \"Source\" IS NULL, \"EngineVersion\" IS NULL, \"SchemaVersion\" IS NULL, \"ChangesJson\" IS NULL) FROM plan_adaptations").Single());

        // The database refuses half a snapshot, a snapshot that is not the engine's, and changes without their layout version.
        Assert.ThrowsAny<Exception>(() => Execute(_connection, "UPDATE planned_sessions SET \"OriginalPrescriptionJson\" = '{}'"));
        Assert.ThrowsAny<Exception>(() => Execute(_connection,
            "UPDATE planned_sessions SET \"OriginalPrescriptionJson\" = '{}', \"OriginalPrescriptionSchemaVersion\" = 1, \"PrescriptionSource\" = 'user'"));
        Assert.ThrowsAny<Exception>(() => Execute(_connection, "UPDATE plan_adaptations SET \"ChangesJson\" = '{}'"));
        Execute(_connection,
            "UPDATE planned_sessions SET \"OriginalPrescriptionJson\" = '{}', \"OriginalPrescriptionSchemaVersion\" = 1, \"PrescriptionSource\" = 'engine'");

        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforePrescriptionHistory);
        Assert.DoesNotContain("OriginalPrescriptionJson", Query(_connection,
            "SELECT column_name FROM information_schema.columns WHERE table_name = 'planned_sessions'"));
        Assert.DoesNotContain("ChangesJson", Query(_connection,
            "SELECT column_name FROM information_schema.columns WHERE table_name = 'plan_adaptations'"));
        Assert.Equal("{\"exercises\":[]}", Query(_connection, "SELECT \"PrescriptionJson\" FROM planned_sessions").Single());
        Assert.Equal("deload", Query(_connection, "SELECT \"Kind\" FROM plan_adaptations").Single());
        using (var db = Context()) db.Database.Migrate();
    }

    [ScenarioFact]
    public void The_session_version_migration_starts_existing_sessions_at_zero_keeps_a_default_for_older_instances_and_goes_down_and_up_again()
    {
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeSessionVersion);
        var (user, plan, block) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'" });
        InsertMinimalRow("training_plans", new()
        {
            ["Id"] = $"'{plan}'", ["UserId"] = $"'{user}'", ["Status"] = "'Archived'", ["Origin"] = "'Generated'", ["SchedulingMode"] = "'Calendar'"
        });
        InsertMinimalRow("training_mesocycles", new() { ["Id"] = $"'{block}'", ["PlanId"] = $"'{plan}'", ["Sequence"] = "1" });
        InsertMinimalRow("planned_sessions", new()
        {
            ["PlanId"] = $"'{plan}'", ["MesocycleId"] = $"'{block}'", ["PrescriptionJson"] = "'{\"exercises\":[]}'", ["Status"] = "'Planned'"
        });
        Assert.DoesNotContain("Version", Query(_connection, "SELECT column_name FROM information_schema.columns WHERE table_name = 'planned_sessions'"));

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());

        // The session that existed keeps everything it had and starts at 0, like one created now; the column cannot be null.
        Assert.Equal("{\"exercises\":[]}|0", Query(_connection, "SELECT concat_ws('|', \"PrescriptionJson\", \"Version\") FROM planned_sessions").Single());
        Assert.Equal("NO|0", Query(_connection,
            "SELECT is_nullable || '|' || column_default FROM information_schema.columns WHERE table_name = 'planned_sessions' AND column_name = 'Version'").Single());

        // The real context uses the column as the guard: a stale write is refused and a current one advances it.
        using (var first = Context())
        using (var second = Context())
        {
            var a = first.PlannedSessions.Single();
            var b = second.PlannedSessions.Single();
            Assert.Equal(0, a.Version);
            a.Title = "first";
            first.SaveChanges();
            Assert.Equal(1, a.Version);
            b.Title = "second";
            Assert.Throws<DbUpdateConcurrencyException>(() => second.SaveChanges());
        }
        Assert.Equal("first|1", Query(_connection, "SELECT concat_ws('|', \"Title\", \"Version\") FROM planned_sessions").Single());

        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeSessionVersion);
        Assert.DoesNotContain("Version", Query(_connection, "SELECT column_name FROM information_schema.columns WHERE table_name = 'planned_sessions'"));
        Assert.Equal("first", Query(_connection, "SELECT \"Title\" FROM planned_sessions").Single());
        using (var db = Context()) db.Database.Migrate();
        Assert.Equal("0", Query(_connection, "SELECT \"Version\"::text FROM planned_sessions").Single()); // coming back up starts every session at 0 again
    }

    private const string BeforeEngineFacts = "20261226120000_EngineConfigProvenance";

    [ScenarioFact]
    public void The_engine_facts_migration_adds_one_table_keeps_what_existed_refuses_updates_and_goes_down_and_up_again()
    {
        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeEngineFacts);
        var (user, plan, block, session) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        InsertMinimalRow("users", new() { ["Id"] = $"'{user}'", ["Role"] = "'user'" });
        InsertMinimalRow("training_plans", new()
        {
            ["Id"] = $"'{plan}'", ["UserId"] = $"'{user}'", ["Status"] = "'Archived'", ["Origin"] = "'Generated'", ["SchedulingMode"] = "'Calendar'"
        });
        InsertMinimalRow("training_mesocycles", new() { ["Id"] = $"'{block}'", ["PlanId"] = $"'{plan}'", ["Sequence"] = "1" });
        InsertMinimalRow("planned_sessions", new()
        {
            ["Id"] = $"'{session}'", ["PlanId"] = $"'{plan}'", ["MesocycleId"] = $"'{block}'", ["PrescriptionJson"] = "'{\"exercises\":[]}'", ["Status"] = "'Planned'"
        });

        using (var db = Context()) db.Database.Migrate();
        using (var db = Context()) Assert.Empty(db.Database.GetPendingMigrations());
        Assert.Contains("plan_engine_facts", Query(_connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'"));
        Assert.Equal("{\"exercises\":[]}", Query(_connection, "SELECT \"PrescriptionJson\" FROM planned_sessions").Single());    // what existed is untouched

        InsertMinimalRow("plan_engine_facts", new() { ["PlanId"] = $"'{plan}'", ["SessionId"] = $"'{session}'", ["ExerciseId"] = "'squat'", ["FactsJson"] = "'{}'" });
        Assert.Equal("1", Query(_connection, "SELECT count(*)::text FROM plan_engine_facts").Single());
        // Append-only for statements outside the application too; one row per session and exercise; a row needs its session.
        Assert.ThrowsAny<Exception>(() => Execute(_connection, "UPDATE plan_engine_facts SET \"Truncated\" = true"));
        Assert.ThrowsAny<Exception>(() => Execute(_connection, "TRUNCATE plan_engine_facts"));
        Assert.ThrowsAny<Exception>(() => InsertMinimalRow("plan_engine_facts", new() { ["PlanId"] = $"'{plan}'", ["SessionId"] = $"'{session}'", ["ExerciseId"] = "'squat'", ["FactsJson"] = "'{}'" }));
        Assert.ThrowsAny<Exception>(() => InsertMinimalRow("plan_engine_facts", new() { ["PlanId"] = $"'{plan}'", ["SessionId"] = $"'{Guid.NewGuid()}'", ["ExerciseId"] = "'curl'", ["FactsJson"] = "'{}'" }));
        // Deleting the session deletes its rows (this is what removing a user's data relies on) and nothing else.
        Execute(_connection, $"DELETE FROM planned_sessions WHERE \"Id\" = '{session}'");
        Assert.Equal("0", Query(_connection, "SELECT count(*)::text FROM plan_engine_facts").Single());

        using (var db = Context()) db.GetService<IMigrator>().Migrate(BeforeEngineFacts);
        Assert.DoesNotContain("plan_engine_facts", Query(_connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'"));
        Assert.Contains("training_plans", Query(_connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'"));
        using (var db = Context()) db.Database.Migrate();
        Assert.Contains("plan_engine_facts", Query(_connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'"));
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;

namespace Trazo.UnitTests.EngineConfig.F9;

internal static class F9Json
{
    /// <summary>
    /// Every exercise of a plan carries "catalogVersion": "<seed version>-<yyyyMMddHHmm of its last update>". The seed version is content (it stays, so two catalogs that differ
    /// in it still give different digests); the minute is provenance (when the database was seeded), the one thing of a generation that depends on when the rehearsal ran.
    /// </summary>
    internal static string WithoutSeedingMinute(string json) =>
        System.Text.RegularExpressions.Regex.Replace(json, @"(catalogVersion\\u0022:\\u0022\d+)-\d{12}", "$1-<seeded>");
}

internal sealed class MovableClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
    public DateTimeOffset Tick() => Now = Now.AddMinutes(1);
}

/// <summary>A disposable database (SQLite stand-ins of the five tables, the real catalog seed, the legacy configuration published) and the operations over it. Never a shared or production database.</summary>
public abstract class F9Base : LegacyCaptureBase
{
    internal readonly MovableClock Clock = new(DateTimeOffset.UtcNow.AddMinutes(5));

    /// <summary>The catalog as the seed gives it (no divergence) and the legacy configuration sealed from it.</summary>
    protected async Task LegacyReadyAsync()
    {
        using var db = Fixture.NewContext();
        await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
    }

    internal (EngineConfigOperations Operations, EngineConfigService Service, EngineConfigStore Store) Tools(TrazoDbContext db)
    {
        var store = new EngineConfigStore(db, new EngineConfigCache());
        var service = new EngineConfigService(store, Clock, NullLogger<EngineConfigService>.Instance);
        return (new EngineConfigOperations(db, store, service, Clock, NullLogger<EngineConfigOperations>.Instance), service, store);
    }

    internal async Task<T> WithToolsAsync<T>(Func<EngineConfigOperations, EngineConfigService, EngineConfigStore, TrazoDbContext, Task<T>> body)
    {
        using var db = Fixture.NewContext();
        var (operations, service, store) = Tools(db);
        return await body(operations, service, store, db);
    }

    internal Task<EngineOperationReport> PublishAsync(bool execute = true, string? expected = null) =>
        WithToolsAsync((o, _, _, _) => o.PublishAsync(execute, expected));

    internal static EngineActivationRequest Request(int config, string hash, int active, string id = "act-1", bool execute = true,
        string reference = "rehearsal-note-1", string reason = "rehearsal") => new(config, hash, reference, id, active, reason, execute);

    internal Task<EngineOperationReport> ActivateAsync(EngineActivationRequest request) => WithToolsAsync((o, _, _, _) => o.ActivateAsync(request));

    internal Task<EngineOperationReport> RollbackAsync(EngineActivationRequest request, bool toPrevious = false) => WithToolsAsync((o, _, _, _) => o.RollbackAsync(request, toPrevious));

    internal Task<EngineSnapshot> SnapshotAsync() => WithToolsAsync(async (_, service, _, _) => await service.SnapshotAsync());

    internal async Task<IReadOnlyList<ActivationRecord>> LogAsync() => await WithToolsAsync(async (_, _, store, _) => await store.LoadLogAsync());

    internal async Task<int> RowCountAsync(string table)
    {
        using var db = Fixture.NewContext();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        await db.Database.OpenConnectionAsync();
        command.CommandText = $"SELECT COUNT(*) FROM {table}";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    internal async Task ExecuteAsync(string sql)
    {
        using var db = Fixture.NewContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    internal async Task ExecuteSqlAsync(FormattableString sql)
    {
        using var db = Fixture.NewContext();
        await db.Database.ExecuteSqlInterpolatedAsync(sql);
    }

    /// <summary>The catalog and the context a plan operation would generate with, and the block it generates for a profile: the same calls the plan service makes, with the same steering.</summary>
    internal async Task<string> GenerateAsync(EngineSnapshot snapshot, PlanProfile profile, int seed, IReadOnlyList<string>? previous = null, bool raw = false)
    {
        using var db = Fixture.NewContext();
        var candidates = ExerciseCandidateMapper.Map(await db.ExerciseCatalog.AsNoTracking().ToListAsync(), snapshot.Context).Candidates;
        var steering = snapshot.Context.Objective?.Steering(profile.Goal.ToString(), seed, candidates, previous, new HashSet<string>(StringComparer.Ordinal));
        var generation = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), candidates, previous, observer: steering);
        var json = System.Text.Json.JsonSerializer.Serialize(generation);
        return raw ? json : F9Json.WithoutSeedingMinute(json);
    }
}

internal sealed class TestProfiles
{
    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday];
    private static readonly string[] FullGym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    private static PlanProfile Make(Trazo.Training.TrainingGoal goal, Trazo.Training.TrainingExperience level) =>
        new(goal, level, new DateOnly(2026, 11, 16), 12, Days, 75, FullGym, [], [], Trazo.Training.TrainingProgramSplit.UpperLower, true, 4);

    public PlanProfile Hypertrophy { get; } = Make(Trazo.Training.TrainingGoal.Hypertrophy, Trazo.Training.TrainingExperience.Intermediate);
    public PlanProfile Strength { get; } = Make(Trazo.Training.TrainingGoal.Strength, Trazo.Training.TrainingExperience.Intermediate);
}

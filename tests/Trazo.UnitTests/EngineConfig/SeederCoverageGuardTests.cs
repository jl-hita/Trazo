using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Domain.Training;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// The seeder never brings in an ACTIVE exercise the configuration in force does not cover (the deployment smoke requires every active exercise to be covered).
/// The scenario runs on SQLite here and on PostgreSQL in <see cref="PostgresEngineConfigTests"/>.
/// </summary>
public sealed class SeederCoverageGuardTests : IDisposable
{
    private readonly SetupFixture _fixture = new();

    public SeederCoverageGuardTests()
    {
        using var db = _fixture.NewContext();
        ExerciseTestSchema.Create(db);
        EngineConfigTestSupport.CreateTables(db);
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public Task TheGuardHoldsBackWhatTheConfigurationInForceDoesNotCover_AndChangesNothingElse() => Scenario.RunAsync(_fixture.NewContext);

    [Fact]
    public async Task ANewInstallationIsNotRestricted_BecauseNoConfigurationExistsYetToBeCoherentWith()
    {
        using var db = _fixture.NewContext();
        await Scenario.SeederFor(db).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        Assert.Equal(153, await db.ExerciseCatalog.CountAsync(e => e.IsActive));
    }

    [Fact]
    public async Task WhenTheCoverageCannotBeReadANewExerciseIsHeldInactive_AndNothingExistingChanges()
    {
        using var db = _fixture.NewContext();
        await Scenario.SeederFor(db).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        await new EngineConfigPublisher(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        await db.Database.ExecuteSqlRawAsync("DELETE FROM exercise_catalog_translations WHERE exercise_id = 'hack-squat'");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM exercise_catalog WHERE exercise_id = 'hack-squat'");
        // A guard that cannot read the configuration: a new exercise is never assumed covered.
        using (var seeding = _fixture.NewContext())
            await new ExerciseCatalogSeeder(seeding, NullLogger<ExerciseCatalogSeeder>.Instance, new Unreadable()).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        using var check = _fixture.NewContext();
        Assert.False((await check.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == "hack-squat")).IsActive);
        Assert.Equal(152, await check.ExerciseCatalog.CountAsync(e => e.IsActive));
    }

    private sealed class Unreadable : Trazo.Application.EngineConfig.IEngineFieldGuard
    {
        public Task<IReadOnlySet<string>?> ProtectedExerciseIdsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlySet<string>?>(null);
        public Task<Trazo.Application.EngineConfig.ExerciseCoverage?> CoverageAsync(CancellationToken ct = default) => Task.FromResult<Trazo.Application.EngineConfig.ExerciseCoverage?>(null);
    }

    /// <summary>Shared with the PostgreSQL run.</summary>
    public static class Scenario
    {
        private const string Seated = "seated-dumbbell-overhead-tricep-extension";
        private const string Pullover = "dumbbell-pullover";

        public static ExerciseCatalogSeeder SeederFor(TrazoDbContext db, ILogger<ExerciseCatalogSeeder>? logger = null) =>
            new(db, logger ?? NullLogger<ExerciseCatalogSeeder>.Instance,
                new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance));

        private static async Task<Dictionary<string, string>> StateAsync(Func<TrazoDbContext> open)
        {
            using var db = open();
            return (await db.ExerciseCatalog.AsNoTracking().OrderBy(e => e.Id).ToListAsync())
                .ToDictionary(e => e.Id, e => JsonSerializer.Serialize(new
                {
                    e.IsActive, e.SelectionPriority, e.LiftSpecificity, e.MuscleContributions, e.MuscleFunctions, e.PrimaryMuscles, e.SecondaryMuscles,
                    e.EffectiveSecondaryMuscles, e.Equipment, e.SeedVersion, e.UpdatedAt
                }));
        }

        private static async Task<string> SmokeAsync(Func<TrazoDbContext> open)
        {
            using var db = open();
            var report = await new EngineFunctionalSmokeService(db, new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance)).RunAsync();
            return report.Passed ? "" : string.Join("; ", report.Results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}"));
        }

        public static async Task RunAsync(Func<TrazoDbContext> open)
        {
            var seedFolder = EngineConfigTestSupport.SeedFolder();
            // The installation of 20 December: configuration 1 was captured from a catalog that did not have the two D-35 exercises.
            using (var db = open()) await SeederFor(db).SeedAsync(folder: seedFolder);
            Dictionary<string, string> beforeD35;
            using (var db = open())
            {
                beforeD35 = (await db.ExerciseCatalog.AsNoTracking().Where(e => e.Id == Seated || e.Id == Pullover).ToListAsync())
                    .ToDictionary(e => e.Id, e => JsonSerializer.Serialize(new { e.SelectionPriority, e.LiftSpecificity, e.MuscleContributions, e.MuscleFunctions, e.PrimaryMuscles, e.SecondaryMuscles, e.NameEs, e.Equipment }));
                await db.Database.ExecuteSqlRawAsync("DELETE FROM exercise_catalog_translations WHERE exercise_id IN ('" + Seated + "','" + Pullover + "')");
                await db.Database.ExecuteSqlRawAsync("DELETE FROM exercise_catalog WHERE exercise_id IN ('" + Seated + "','" + Pullover + "')");
                await new EngineConfigPublisher(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance).PublishLegacyAsync(seedFolder);
            }
            Assert.Equal(2, beforeD35.Count);
            var existing = await StateAsync(open);
            Assert.Equal("", await SmokeAsync(open));                                  // consistent before the release

            // B. The release brings the two exercises in. Seated is active in the seed and not covered: it comes in inactive. The smoke passes.
            using (var db = open()) await SeederFor(db).SeedAsync(folder: seedFolder);
            using (var db = open())
            {
                Assert.False((await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == Seated)).IsActive);
                Assert.False((await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == Pullover)).IsActive);
            }
            Assert.Equal("", await SmokeAsync(open));

            // G. Nothing that existed changed (not even UpdatedAt), and the two new rows carry the approved scientific data exactly as the seed has it.
            var afterFirst = await StateAsync(open);
            foreach (var (id, state) in existing) Assert.Equal(state, afterFirst[id]);
            using (var db = open())
                foreach (var (id, expected) in beforeD35)
                {
                    var e = await db.ExerciseCatalog.AsNoTracking().SingleAsync(x => x.Id == id);
                    Assert.Equal(expected, JsonSerializer.Serialize(new { e.SelectionPriority, e.LiftSpecificity, e.MuscleContributions, e.MuscleFunctions, e.PrimaryMuscles, e.SecondaryMuscles, e.NameEs, e.Equipment }));
                }

            // F and D. Repeating changes nothing: the held exercise stays inactive and every state is identical.
            using (var db = open()) await SeederFor(db).SeedAsync(folder: seedFolder);
            using (var db = open()) await SeederFor(db).SeedAsync(folder: seedFolder);
            Assert.Equal(afterFirst, await StateAsync(open));

            // C. An existing, active exercise the configuration does not cover (rows left by a release that was rolled back) is held inactive: the engine cannot use it and the smoke refuses it.
            using (var db = open())
            {
                await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"IsActive\" = " + (db.Database.IsNpgsql() ? "TRUE" : "1") + " WHERE exercise_id = '" + Seated + "'");
            }
            using (var db = open()) await SeederFor(db).SeedAsync(folder: seedFolder);
            using (var db = open()) Assert.False((await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == Seated)).IsActive);
            Assert.Equal("", await SmokeAsync(open));                                 // the smoke is not relaxed: the catalog is made coherent
            // Only that row changed; every other exercise (covered, active) is exactly as it was.
            var afterHold = await StateAsync(open);
            foreach (var (id, state) in afterFirst.Where(x => x.Key != Seated)) Assert.Equal(state, afterHold[id]);

            // No configuration was written or activated by any of this.
            using (var db = open())
            {
                Assert.Equal(1, await db.EngineConfigs.CountAsync());
                Assert.Equal(1, await db.EngineActivations.CountAsync());
            }
        }
    }
}

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.Catalog;
using Trazo.Application.Planning;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Seeding;
using Trazo.UnitTests.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The dumbbell convention (docs/dumbbell-load-convention.md): the weight of a set is the weight of ONE dumbbell. Each exercise that requires dumbbells is classified one by one
/// (never from isUnilateral); the total load is derived and never touches what was logged before the convention.
/// </summary>
public sealed class DumbbellConventionTests : IDisposable
{
    // The reviewed classification, from what each exercise's own instructions say (a dumbbell in each hand: 2; one dumbbell, however it is held or loaded: 1).
    private static readonly Dictionary<string, int> Expected = new()
    {
        ["arnold-press"] = 2, ["bulgarian-split-squat"] = 2, ["chest-supported-db-row"] = 2, ["db-bench-press"] = 2, ["db-fly"] = 2, ["db-squat"] = 2,
        ["dumbbell-bent-over-row"] = 2, ["dumbbell-curl"] = 2, ["dumbbell-farmers-walk"] = 2, ["dumbbell-front-raise"] = 2, ["dumbbell-reverse-fly"] = 2,
        ["dumbbell-romanian-deadlift"] = 2, ["dumbbell-shoulder-press"] = 2, ["dumbbell-shrug"] = 2, ["hammer-curl"] = 2, ["incline-bench-y-raise"] = 2,
        ["incline-db-curl"] = 2, ["incline-db-press"] = 2, ["lateral-raise"] = 2, ["reverse-lunge"] = 2, ["seated-dumbbell-calf-raise"] = 2,
        ["seated-dumbbell-lateral-raise"] = 2, ["walking-lunge"] = 2,
        ["dumbbell-single-leg-calf-raise"] = 1, ["overhead-tricep-extension"] = 1, ["single-arm-db-row"] = 1, ["weighted-dip"] = 1, ["weighted-pull-up"] = 1,
        ["dumbbell-pullover"] = 1, ["seated-dumbbell-overhead-tricep-extension"] = 1
    };

    private readonly SetupFixture _fixture = new();
    public DumbbellConventionTests() { using var db = _fixture.NewContext(); ExerciseTestSchema.Create(db); EngineConfigTestSupport.CreateTables(db); }
    public void Dispose() => _fixture.Dispose();

    private static List<ExerciseSeedEntry> Seed() =>
        JsonSerializer.Deserialize<List<ExerciseSeedEntry>>(File.ReadAllText(Path.Combine(EngineConfigTestSupport.SeedFolder(), "exercise-catalog.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    [Fact]
    public void EveryDumbbellExerciseOfTheSeedIsClassified_NoOtherExerciseIs_AndTheListIsTheReviewedOne()
    {
        var entries = Seed();
        var requiring = entries.Where(e => e.RequiredEquipment.Contains("dumbbell")).ToList();
        Assert.All(requiring, e => Assert.True(e.DumbbellCount is 1 or 2, $"{e.Id} is not classified"));
        Assert.All(entries.Except(requiring), e => Assert.Null(e.DumbbellCount));
        Assert.Equal(Expected.OrderBy(x => x.Key), requiring.ToDictionary(e => e.Id, e => e.DumbbellCount!.Value).OrderBy(x => x.Key));
    }

    [Fact]
    public void TheClassificationDoesNotFollowIsUnilateral()
    {
        var entries = Seed().ToDictionary(e => e.Id);
        // One-sided exercises with a dumbbell in each hand count 2; a bilateral one that uses a single dumbbell counts 1.
        Assert.Equal(2, entries["walking-lunge"].DumbbellCount);
        Assert.True(entries["walking-lunge"].IsUnilateral);
        Assert.Equal(1, entries["single-arm-db-row"].DumbbellCount);
        Assert.Equal(1, entries["overhead-tricep-extension"].DumbbellCount);
        Assert.False(entries["overhead-tricep-extension"].IsUnilateral);
        Assert.Equal(1, entries["weighted-dip"].DumbbellCount);          // a dumbbell between the feet
    }

    [Fact]
    public void TheValidatorAcceptsOneOrTwoForADumbbellExercise_AcceptsNoneAsNotClassified_AndRefusesTheRest()
    {
        var entry = Seed().Single(e => e.Id == "dumbbell-curl");
        string[] Errors(int? count) => ExerciseMetadataValidator.Validate(entry.Metadata() with { DumbbellCount = count }).Errors.Keys.ToArray();
        Assert.Empty(Errors(1)); Assert.Empty(Errors(2)); Assert.Empty(Errors(null));
        Assert.Contains("dumbbellCount", Errors(3)); Assert.Contains("dumbbellCount", Errors(0));
        var barbell = Seed().First(e => !e.RequiredEquipment.Contains("dumbbell"));
        Assert.Contains("dumbbellCount", ExerciseMetadataValidator.Validate(barbell.Metadata() with { DumbbellCount = 2 }).Errors.Keys);
    }

    [Fact]
    public async Task TheSeederStoresTheClassification_AndRepeatingItChangesNothing_AndDoesNotClassifyWhatTheSeedDoesNot()
    {
        for (var i = 0; i < 2; i++)
        {
            using var db = _fixture.NewContext();
            await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        }
        using var check = _fixture.NewContext();
        var rows = await check.ExerciseCatalog.AsNoTracking().ToListAsync();
        Assert.Equal(Expected.OrderBy(x => x.Key), rows.Where(r => r.DumbbellCount is not null).ToDictionary(r => r.Id, r => r.DumbbellCount!.Value).OrderBy(x => x.Key));
        Assert.Equal(155 - 30, rows.Count(r => r.DumbbellCount is null));
    }

    // ---- derived total load, and what is never touched

    private static ProgressExerciseInfo Info(int? dumbbells, bool oneSided = false) => new("x", ["Chest"], [], null, null, null, dumbbells, oneSided);

    private static ExercisePointView Point(string exercise, int? dumbbells, DateTimeOffset at, decimal weight, int reps, int sets, bool oneSided = false, int convention = 0)
    {
        var rows = Enumerable.Range(1, sets).Select(s => new ProgressSetRow(exercise, Guid.Parse("00000000-0000-0000-0000-000000000001"), at, weight, reps, s, 0, convention)).ToList();
        var view = ProgressCalculator.Build(rows, new Dictionary<string, ProgressExerciseInfo> { [exercise] = Info(dumbbells, oneSided) }, TimeZoneInfo.Utc, DateOnly.FromDateTime(at.UtcDateTime), 3);
        return view.Exercises.Single().Points.Single();
    }

    [Theory]
    [InlineData(2, 400)]     // 20 kg in each hand, 10 repetitions, 1 set: 20 x 10 x 2
    [InlineData(1, 200)]     // one dumbbell of 20 kg
    public void TheTotalLoadMultipliesByTheDumbbellsThatCarryTheSet_AndTheLoggedVolumeIsNeverChanged(int dumbbells, int total)
    {
        var point = Point("ex", dumbbells, DumbbellConvention.EffectiveFrom.AddHours(2), 20m, 10, 1);
        Assert.Equal(total, point.TotalLoadKg);
        Assert.Equal(200m, point.VolumeKg);                 // exactly as logged: weight x repetitions
        Assert.Equal(20m, point.TopWeightKg);               // the weight of one dumbbell, as typed
        Assert.Equal(26.7m, point.EstimatedOneRepMaxKg);    // Epley on the logged weight: the one-repetition maximum of ONE dumbbell
    }

    [Fact]
    public void WhatWasLoggedBeforeTheConventionIsKeptAndNeverGetsATotal()
    {
        var before = Point("ex", 2, DumbbellConvention.EffectiveFrom.AddMinutes(-1), 20m, 10, 3);
        Assert.Null(before.TotalLoadKg);
        Assert.Equal(600m, before.VolumeKg);
        Assert.Equal(20m, before.TopWeightKg);
    }

    [Fact]
    public void AnExerciseThatIsNotClassifiedGetsNoTotal_AndOneWithoutDumbbellsNeitherButKeepsItsVolume()
    {
        var after = DumbbellConvention.EffectiveFrom.AddDays(3);
        Assert.Null(Point("custom", null, after, 30m, 8, 2).TotalLoadKg);
        Assert.Equal(480m, Point("custom", null, after, 30m, 8, 2).VolumeKg);
    }

    [Fact]
    public void AOneSidedExerciseGetsNoTotalFromALogThatDoesNotSayItsRepetitionsArePerSide()
    {
        // Every log made before the convention (and any log that does not state it): the repetitions may be per side or in total, so nothing is computed, whatever the date.
        var after = DumbbellConvention.EffectiveFrom.AddDays(30);
        var lunge = Point("walking-lunge", 2, after, 12m, 10, 2, oneSided: true);
        Assert.Null(lunge.TotalLoadKg);
        Assert.Equal(240m, lunge.VolumeKg);                  // volumeKg keeps its meaning
        Assert.Null(Point("single-arm-db-row", 1, after, 30m, 8, 3, oneSided: true, convention: 0).TotalLoadKg);
        Assert.Null(Point("single-arm-db-row", 1, DumbbellConvention.EffectiveFrom.AddDays(-400), 30m, 8, 3, oneSided: true).TotalLoadKg);
    }

    [Theory]
    [InlineData("single-arm-db-row", 1, 20, 10, 1, 400)]   // 20 kg x 10 per arm x 1 dumbbell x 2 arms (the example of the convention)
    [InlineData("walking-lunge", 2, 12, 10, 2, 960)]        // 12 kg dumbbells, one in each hand, 10 per leg, 2 sets: 12 x 10 x 2 dumbbells x 2 legs x 2 sets
    [InlineData("dumbbell-single-leg-calf-raise", 1, 25, 12, 3, 1800)]
    public void ARepetitionsPerSideLogGivesTheTotalOfBothSides_AndDumbbellsAreNotSides(string id, int dumbbells, int kg, int reps, int sets, int total)
    {
        var point = Point(id, dumbbells, DumbbellConvention.EffectiveFrom.AddMinutes(-5), kg, reps, sets, oneSided: true, convention: 1);
        Assert.Equal(total, point.TotalLoadKg);
        Assert.Equal((decimal)kg * reps * sets, point.VolumeKg);   // volumeKg stays weight x logged repetitions
    }

    [Fact]
    public void ATwoSidedExerciseIsNotDoubledByTheMarker_AndNeedsAClassifiedNumberOfDumbbells()
    {
        var after = DumbbellConvention.EffectiveFrom.AddDays(1);
        Assert.Equal(400m, Point("dumbbell-curl", 2, after, 20m, 10, 1, oneSided: false, convention: 1).TotalLoadKg);   // two dumbbells, both arms: no extra x2
        Assert.Null(Point("custom-one-sided", null, after, 20m, 10, 1, oneSided: true, convention: 1).TotalLoadKg);       // implements unknown: nothing is invented
        Assert.Null(Point("bodyweight-split-squat", null, after, 0m, 10, 3, oneSided: true, convention: 1).TotalLoadKg);  // no external load
    }

    [Fact]
    public void TheLogValidatorAcceptsOnlyTheKnownConventions()
    {
        static LogSessionRequest Request(int? convention) => new("Completed", "None", "Unknown", null, false, null, [new LogSetRequest("e", 1, 20m, 10, null, true, null, false)], RepetitionConvention: convention);
        Assert.Equal(0, LogSessionValidator.Parse(Request(null)).Log!.RepetitionConvention);
        Assert.Equal(1, LogSessionValidator.Parse(Request(1)).Log!.RepetitionConvention);
        Assert.False(LogSessionValidator.Parse(Request(2)).Succeeded);
    }

    [Fact]
    public void TheTotalIsNeverAHypertrophyVolume_NothingButTheProgressViewReadsIt()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src"));
        var readers = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("TotalLoadKg")).Select(Path.GetFileName).OrderBy(x => x).ToArray();
        Assert.Equal(["ProgressCalculator.cs"], readers);
    }
}

using System.Text.Json;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// Plans for home and limited equipment (docs/planning-engine.md, "Home equipment"). With TRAZO_EQUIPMENT_OUT set, the whole
/// grid is also written there to compare two versions of the engine or of the catalog.
/// </summary>
public sealed class HomeEquipmentTests
{
    /// <summary>What a person ticks. "bodyweight" is what the app sends for "no equipment": nothing requires it.</summary>
    internal static readonly (string Name, string[] Tokens)[] Materials =
    [
        ("bodyweight", ["bodyweight"]),
        ("bands", ["resistance-band"]),
        ("db", ["dumbbell"]),
        ("db_bench", ["dumbbell", "bench"]),
        ("db_bar", ["dumbbell", "pull-up-bar"]),
        ("bar", ["pull-up-bar"]),
        ("bands_bar", ["resistance-band", "pull-up-bar"]),
        ("bb", ["barbell"]),
        ("bb_bench", ["barbell", "bench"]),
        ("bb_bench_rack", ["barbell", "bench", "squat-rack"]),
        ("home", ["dumbbell", "bench", "pull-up-bar", "resistance-band"]),
        ("gym", [])
    ];

    private static IReadOnlyCollection<TrainingExerciseCandidate> Catalog => RealCatalog.Candidates();
    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday, DayOfWeek.Saturday];

    internal static MesocycleGeneration Generate(
        string[] equipment, TrainingGoal goal, TrainingExperience level, int days, int minutes, int seed,
        Dictionary<TrainingMuscleGroup, TrainingMusclePriority>? priorities = null) =>
        MesocycleGenerator.Generate(
            new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, Days.Take(days).ToList(), minutes, equipment, [], [],
                TrainingProgramSplit.Automatic, true, 4, PlanSchedulingMode.Calendar, 0, priorities, TrainingReadiness.Regular, 0),
            seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);

    public static TheoryData<string> Names => new(Materials.Select(m => m.Name));

    [Theory]
    [MemberData(nameof(Names))]
    public void APlanOnlyAsksForWhatThePersonHas(string material)
    {
        var tokens = Materials.Single(m => m.Name == material).Tokens;
        var has = tokens.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        foreach (var level in Enum.GetValues<TrainingExperience>())
        foreach (var days in new[] { 2, 3, 4 })
        {
            var generation = Generate(tokens, goal, level, days, 60, 7);
            // Nothing to pull against: with the body alone, or for a beginner with a barbell and no rack. No plan is
            // invented; the message says what to add.
            if (material == "bodyweight" || level == TrainingExperience.Beginner && material is "bb" or "bb_bench")
            {
                Assert.False(generation.Succeeded);
                Assert.Contains(generation.Errors, e => e.Contains("no hay ningún ejercicio de tirón", StringComparison.Ordinal));
                continue;
            }
            Assert.True(generation.Succeeded, $"{material} {goal} {level} {days}: {string.Join(" ", generation.Errors)}");
            if (tokens.Length == 0) continue;
            var missing = generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
                .SelectMany(e => Catalog.Single(c => c.ExerciseId == e.ExerciseId).RequiredEquipment.Select(r => (e.ExerciseId, r)))
                .Where(x => !has.Contains(x.r)).Distinct().ToList();
            Assert.Empty(missing);
        }
    }

    private static IEnumerable<string> Ids(MesocycleGeneration generation) =>
        generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.ExerciseId);

    private static readonly string[] KneeFlexionIds =
    [
        "sliding-leg-curl", "banded-standing-curl", "ball-leg-curl", "trx-hamstring-curl",
        "nordic-hamstring-curl", "leg-curl", "seated-leg-curl"
    ];

    [Theory]
    [InlineData("db")]
    [InlineData("db_bench")]
    [InlineData("db_bar")]
    [InlineData("bb_bench_rack")]
    [InlineData("bar")]
    [InlineData("home")]
    public void KneeFlexionReachesAHomeHypertrophyPlan(string material)
    {
        var tokens = Materials.Single(m => m.Name == material).Tokens;
        foreach (var seed in new[] { 1, 2, 7 })
        {
            var generation = Generate(tokens, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, seed);
            Assert.Contains(Ids(generation), KneeFlexionIds.Contains);
        }
    }

    [Theory]
    [InlineData("bb")]
    [InlineData("bb_bench_rack")]
    public void AnImprovisedCurlDoesNotTakeTheRomanianDeadliftsPlace(string material)
    {
        var tokens = Materials.Single(m => m.Name == material).Tokens;
        foreach (var seed in new[] { 1, 2, 3, 7, 42 })
        {
            var ids = Ids(Generate(tokens, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, seed)).ToList();
            Assert.Contains("romanian-deadlift", ids);
            Assert.DoesNotContain("deadlift", ids);
        }
    }

    [Fact]
    public void APullUpBarAloneStillGivesAPlanAndSaysWhatItReplaced()
    {
        foreach (var level in Enum.GetValues<TrainingExperience>())
        {
            var generation = Generate(["pull-up-bar"], TrainingGoal.Hypertrophy, level, 3, 60, 7);
            Assert.True(generation.Succeeded, string.Join(" ", generation.Errors));
            Assert.Contains(Ids(generation), id => Catalog.Single(c => c.ExerciseId == id).MovementPattern == TrainingMovementPattern.VerticalPull);
            Assert.Contains(generation.Quality!.Warnings, w => w.Contains("HorizontalPull", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void TheBandPulldownIsUsedOnlyToPrioritizeTheLats()
    {
        string[] home = ["dumbbell", "bench", "pull-up-bar", "resistance-band"];
        var used = false;
        foreach (var seed in new[] { 1, 2, 7 })
        {
            Assert.DoesNotContain("band-straight-arm-pulldown",
                Ids(Generate(home, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, seed)));
            used |= Ids(Generate(home, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, seed,
                new() { [TrainingMuscleGroup.Lats] = TrainingMusclePriority.Emphasize })).Contains("band-straight-arm-pulldown");
        }
        Assert.True(used);
    }

    [Fact]
    public void WriteTheGridWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("TRAZO_EQUIPMENT_OUT") is not { Length: > 0 } path) return;
        var runs = new List<object>();
        void Run(string material, string[] tokens, TrainingGoal goal, TrainingExperience level, int days, int minutes, int seed, TrainingMuscleGroup? priority)
        {
            var generation = Generate(tokens, goal, level, days, minutes, seed,
                priority is { } m ? new() { [m] = TrainingMusclePriority.Emphasize } : null);
            runs.Add(new
            {
                material, equipment = tokens, goal = goal.ToString(), level = level.ToString(), days, minutes, seed,
                priority = priority?.ToString(), ok = generation.Succeeded, errors = generation.Errors,
                sessions = generation.Sessions.Where(s => s.WeekNumber == 3).Select(s => new
                {
                    title = s.Title, minutes = s.EstimatedDurationMinutes,
                    exercises = PrescriptionJson.Read(s.PrescriptionJson).Select(e => new { id = e.ExerciseId, sets = e.Sets })
                })
            });
        }
        foreach (var (material, tokens) in Materials)
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        foreach (var level in Enum.GetValues<TrainingExperience>())
        foreach (var seed in new[] { 1, 2, 7 })
        {
            foreach (var days in new[] { 2, 3, 4 })
            foreach (var minutes in new[] { 40, 60 })
                Run(material, tokens, goal, level, days, minutes, seed, null);
            if (goal == TrainingGoal.Hypertrophy && level != TrainingExperience.Beginner)
                foreach (var priority in new[] { TrainingMuscleGroup.Hamstrings, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Glutes, TrainingMuscleGroup.Deltoids })
                    Run(material, tokens, goal, level, 3, 60, seed, priority);
        }
        File.WriteAllText(path, JsonSerializer.Serialize(runs));
    }
}

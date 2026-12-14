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
    /// <summary>What a person ticks. "none" is what the app sends for "I have no equipment": nothing requires it.</summary>
    internal static readonly (string Name, string[] Tokens)[] Materials =
    [
        ("none", ["none"]),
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

    // A plan made before the three-day week keeps its six days in its later blocks: nothing is cut behind the person's back.
    [Theory]
    [InlineData("0.40.0", true)]
    [InlineData("0.41.0", false)]
    [InlineData("manual", false)]
    public void AnOlderPlanWithoutPullingKeepsItsWeek(string engine, bool keeps)
    {
        Assert.Equal(keeps, TrainingSessionRotation.PredatesShortWeekWithoutPulling(engine));
        var profile = new PlanProfile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 12,
            Enum.GetValues<DayOfWeek>().Where(d => d != DayOfWeek.Sunday).ToList(),
            60, ["none"], [], [], TrainingProgramSplit.PushPullLegs, true, 4) { KeepsWeekWithoutPulling = keeps };
        var generation = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(2, 1, "accumulation", 5, 4), Catalog);

        Assert.True(generation.Succeeded, string.Join(" ", generation.Errors));
        var week = generation.Sessions.Where(s => s.WeekNumber == 5).ToList();
        Assert.Equal(keeps ? 6 : 3, week.Count);
        Assert.All(week, s => Assert.NotEqual("[]", s.PrescriptionJson));
    }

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

    private static TrainingMovementPattern Pattern(string id) => Catalog.Single(c => c.ExerciseId == id).MovementPattern;

    private const string NoPulling = "no incluye tracción";

    private static MesocycleGeneration Plan(string[] equipment, TrainingExperience level, TrainingProgramSplit split, int days,
        TrainingGoal goal = TrainingGoal.Hypertrophy, PlanSchedulingMode mode = PlanSchedulingMode.Calendar) =>
        MesocycleGenerator.Generate(
            new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12,
                mode == PlanSchedulingMode.Calendar
                    ? [.. new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday }.Take(days)]
                    : [],
                60, equipment, [], [], split, true, 4, mode, mode == PlanSchedulingMode.Sequence ? days : 0, null, TrainingReadiness.Regular, 0),
            7, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);

    [Theory]
    [InlineData(TrainingProgramSplit.Automatic, 3)]
    [InlineData(TrainingProgramSplit.UpperLower, 4)]
    [InlineData(TrainingProgramSplit.PushPullLegs, 3)]
    [InlineData(TrainingProgramSplit.PushPullLegs, 6)]
    [InlineData(TrainingProgramSplit.Hybrid, 5)]
    public void WithNothingAtAllThereIsAPlanWithoutPullingThatSaysSo(TrainingProgramSplit split, int days)
    {
        foreach (var mode in new[] { PlanSchedulingMode.Calendar, PlanSchedulingMode.Sequence })
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength, TrainingGoal.GeneralFitness })
        foreach (var level in Enum.GetValues<TrainingExperience>())
        {
            var generation = Plan(["none"], level, split, days, goal, mode);
            Assert.True(generation.Succeeded, $"{mode} {goal} {level}: {string.Join(" ", generation.Errors)}");
            Assert.Contains(generation.Quality!.Warnings, w => w.Contains(NoPulling, StringComparison.Ordinal));
            var ids = Ids(generation).Distinct().ToList();
            Assert.All(ids, id => Assert.Empty(Catalog.Single(c => c.ExerciseId == id).RequiredEquipment));
            Assert.DoesNotContain(ids, id => Pattern(id) is TrainingMovementPattern.HorizontalPull or TrainingMovementPattern.VerticalPull);
            // No day is left with nothing to train but the core.
            Assert.All(generation.Sessions, session => Assert.Contains(PrescriptionJson.Read(session.PrescriptionJson),
                e => Pattern(e.ExerciseId) != TrainingMovementPattern.Core));
        }
    }

    private static bool Presses(string id) => Pattern(id) is TrainingMovementPattern.HorizontalPush or TrainingMovementPattern.VerticalPush;

    private static readonly DayOfWeek[][] Weeks =
    [
        [DayOfWeek.Monday, DayOfWeek.Thursday],
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday],
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Friday],
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday],
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Friday, DayOfWeek.Saturday],
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday]
    ];

    // Without pulling a week is full body on three days at most, apart from each other when the calendar allows it, and no
    // muscle of the back is claimed by an exercise that cannot train it.
    [Theory]
    [InlineData("none", TrainingExperience.Beginner)]
    [InlineData("none", TrainingExperience.Intermediate)]
    [InlineData("none", TrainingExperience.Advanced)]
    [InlineData("bb", TrainingExperience.Beginner)]
    [InlineData("bb_bench", TrainingExperience.Beginner)]
    public void WithoutPullingAWeekIsFullBodyOnThreeDaysAtMost(string material, TrainingExperience level)
    {
        var tokens = Materials.Single(m => m.Name == material).Tokens;
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength, TrainingGoal.GeneralFitness })
        foreach (var split in new[] { TrainingProgramSplit.Automatic, TrainingProgramSplit.FullBody, TrainingProgramSplit.UpperLower, TrainingProgramSplit.PushPullLegs, TrainingProgramSplit.Hybrid })
        foreach (var days in Weeks)
        foreach (var minutes in new[] { 35, 60, 90 })
        foreach (var mode in new[] { PlanSchedulingMode.Calendar, PlanSchedulingMode.Sequence })
        {
            if (mode == PlanSchedulingMode.Calendar ? !TrainingSessionRotation.IsSupportedWeekly(split, days.Length)
                    : !TrainingSessionRotation.IsSupportedSequence(split, days.Length)) continue;
            var generation = MesocycleGenerator.Generate(
                new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, mode == PlanSchedulingMode.Calendar ? days : [], minutes, tokens, [], [],
                    split, true, 4, mode, mode == PlanSchedulingMode.Sequence ? days.Length : 0, null, TrainingReadiness.Regular, 0),
                7, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);
            var at = $"{material} {goal} {level} {split} {days.Length} {minutes} {mode}";
            Assert.True(generation.Succeeded, $"{at}: {string.Join(" ", generation.Errors)}");

            var week = generation.Sessions.Where(s => s.WeekNumber == 3)
                .Select(s => (s.Date, Ids: PrescriptionJson.Read(s.PrescriptionJson).Select(e => (e.ExerciseId, e.Sets)).ToList())).ToList();
            Assert.True(week.Count == Math.Min(days.Length, TrainingSessionRotation.MaximumDaysWithoutPulling), $"{at}: {week.Count} sessions");
            Assert.All(week, s => Assert.True(s.Ids.Sum(e => e.Sets) >= 4, $"{at}: a session of {s.Ids.Sum(e => e.Sets)} sets"));
            Assert.All(week.SelectMany(s => s.Ids), e => Assert.DoesNotContain(
                Catalog.Single(c => c.ExerciseId == e.ExerciseId).PrimaryMuscleGroups,
                m => m is TrainingMuscleGroup.Lats));
            Assert.DoesNotContain(week.SelectMany(s => s.Ids), e => Pattern(e.ExerciseId) is TrainingMovementPattern.HorizontalPull or TrainingMovementPattern.VerticalPull);
            // Six days asked for, three taken: none of them next to another.
            if (mode == PlanSchedulingMode.Calendar && days.Length >= 5)
                Assert.All(week.Zip(week.Skip(1)), pair => Assert.True(pair.Second.Date!.Value.DayNumber - pair.First.Date!.Value.DayNumber >= 2, $"{at}: neighbouring days"));
        }
    }

    [Fact]
    public void FewerDaysAreTheOnesLeastNextToEachOther()
    {
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], TrainingSessionRotation.Spread(Weeks[5], 3));
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], TrainingSessionRotation.Spread(Weeks[4], 3));
        Assert.Equal(Weeks[1], TrainingSessionRotation.Spread(Weeks[1], 3));
    }

    // Bands need no anchor to row: without a high point to tie one to, the pulldown can be left out and the back is still trained.
    [Fact]
    public void WithBandsAndNowhereToAnchorThemThereIsStillARow()
    {
        var generation = MesocycleGenerator.Generate(
            new PlanProfile(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, new DateOnly(2026, 11, 16), 12, Weeks[2], 60,
                ["resistance-band"], ["band-lat-pulldown", "band-straight-arm-pulldown"], [], TrainingProgramSplit.Automatic, true, 4,
                PlanSchedulingMode.Calendar, 0, null, TrainingReadiness.Regular, 0),
            7, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);
        Assert.True(generation.Succeeded, string.Join(" ", generation.Errors));
        Assert.Contains("band-row", Ids(generation));
        Assert.DoesNotContain(generation.Quality!.Warnings, w => w.Contains(NoPulling, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("bb")]
    [InlineData("bb_bench")]
    public void ABeginnerWithABarbellAndNoRackGetsOnlyWhatCanBeSetUp(string material)
    {
        var tokens = Materials.Single(m => m.Name == material).Tokens;
        foreach (var days in new[] { 2, 3, 4 })
        {
            var generation = Plan(tokens, TrainingExperience.Beginner, TrainingProgramSplit.Automatic, days);
            Assert.True(generation.Succeeded, string.Join(" ", generation.Errors));
            Assert.Contains(generation.Quality!.Warnings, w => w.Contains(NoPulling, StringComparison.Ordinal));
            var used = Ids(generation).Distinct().Select(id => Catalog.Single(c => c.ExerciseId == id)).ToList();
            Assert.Contains(used, c => c.RequiredEquipment.Contains("barbell"));
            Assert.All(used, c => Assert.DoesNotContain("squat-rack", c.RequiredEquipment));
            // The level is not lowered to make an exercise fit.
            Assert.All(used, c => Assert.Equal(TrainingExperience.Beginner, c.MinimumExperience));
        }
    }

    // A barbell that has to start on the shoulders, on the back or above a bench needs something to hold it there.
    [Fact]
    public void EveryLiftThatStartsFromASupportAsksForTheRack()
    {
        foreach (var id in new[] { "squat", "front-squat", "pause-squat", "bench-press", "incline-bench-press", "close-grip-bench-press",
                     "paused-bench-press", "ohp", "push-press", "seated-barbell-overhead-press", "good-morning", "rack-pull",
                     "barbell-bulgarian-split-squat", "barbell-standing-calf-raise" })
            Assert.Contains("squat-rack", Catalog.Single(c => c.ExerciseId == id).RequiredEquipment);
    }

    [Fact]
    public void WithSomethingToPullWithNothingChanges()
    {
        var generation = Plan(["pull-up-bar"], TrainingExperience.Intermediate, TrainingProgramSplit.PushPullLegs, 6);
        Assert.True(generation.Succeeded, string.Join(" ", generation.Errors));
        Assert.DoesNotContain(generation.Quality!.Warnings, w => w.Contains(NoPulling, StringComparison.Ordinal));
        Assert.Contains(generation.Sessions, s => s.Title.StartsWith("Tracción", StringComparison.Ordinal));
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

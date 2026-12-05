using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.UnitTests.Planning.Baseline;

/// <summary>One synthetic profile of the baseline. The id is stable: snapshots of different versions are paired by it.</summary>
internal sealed record BaselineProfile(
    string Id, string Group, TrainingGoal Goal, TrainingExperience Level, int Days, int Minutes, string Material, string[] Equipment,
    string[] Limitations, SortedDictionary<TrainingMuscleGroup, TrainingMusclePriority>? Priorities, TrainingProgramSplit Split,
    // The same profile without priorities, to see what a priority changes. Null when there is none.
    string? TwinId = null);

/// <summary>
/// The fixed sample of the engine baseline (see docs/engine-baseline.md). It is a measuring instrument: changing it breaks the
/// comparison with archived snapshots, so <see cref="Version"/> must change with it.
/// </summary>
internal static class BaselineMatrix
{
    public const int Version = 1;
    public static readonly int[] Seeds = [1, 2, 3, 7, 42];
    public static readonly string[] Phases = ["accumulation", "intensification", "preparation", "deload"];

    private static readonly (string Name, string[] Equipment)[] Materials =
    [
        // An empty list is how the engine reads "everything is available".
        ("gym", []),
        ("home_db_bar", ["dumbbell", "bench", "pull-up-bar"]),
        ("home_db", ["dumbbell", "bench"]),
        ("garage_bb", ["barbell", "squat-rack", "bench", "pull-up-bar", "dumbbell"]),
        ("minimal", ["resistance-band", "pull-up-bar"]),
    ];

    private static readonly TrainingGoal[] Goals = [TrainingGoal.Hypertrophy, TrainingGoal.Strength];
    private static readonly TrainingExperience[] Levels =
        [TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced];

    public static IReadOnlyList<BaselineProfile> Profiles { get; } = Build();

    /// <summary>C01-C08 and the intermediate 60 minute profiles: where the sequence mode and the editing routes are measured.</summary>
    public static IReadOnlyList<BaselineProfile> Subset { get; } = Profiles
        .Where(p => p.Group == "cases" || (p.Group == "base" && p.Level == TrainingExperience.Intermediate && p.Minutes == 60))
        .ToList();

    private static TrainingProgramSplit SplitFor(int days) => days >= 5 ? TrainingProgramSplit.PushPullLegs : TrainingProgramSplit.Automatic;

    private static string[] EquipmentOf(string material) => Materials.Single(m => m.Name == material).Equipment;

    private static List<BaselineProfile> Build()
    {
        var result = new List<BaselineProfile>();
        foreach (var goal in Goals)
        foreach (var level in Levels)
        foreach (var days in new[] { 2, 3, 4, 5, 6 })
        foreach (var (material, equipment) in Materials)
        foreach (var minutes in new[] { 40, 60, 90 })
            result.Add(new($"base|{goal}|{level}|{days}|{material}|{minutes}", "base", goal, level, days, minutes, material,
                equipment, [], null, SplitFor(days)));

        foreach (var goal in Goals)
        foreach (var level in Levels)
        foreach (var days in new[] { 3, 4 })
        foreach (var material in new[] { "gym", "home_db_bar" })
        foreach (var limitation in new[] { "Shoulder", "Knee", "LowerBack" })
            result.Add(new($"lim|{goal}|{level}|{days}|{material}|{limitation}", "limitation", goal, level, days, 75, material,
                EquipmentOf(material), [limitation], null, SplitFor(days)));

        foreach (var level in Levels)
        foreach (var days in new[] { 2, 3, 4, 6 })
        foreach (var material in new[] { "gym", "home_db_bar" })
        foreach (var minutes in new[] { 60, 90 })
        foreach (var muscle in new[]
                 {
                     TrainingMuscleGroup.Glutes, TrainingMuscleGroup.Deltoids, TrainingMuscleGroup.Hamstrings,
                     TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats
                 })
            result.Add(new($"pri|{level}|{days}|{material}|{minutes}|{muscle}", "priority", TrainingGoal.Hypertrophy, level, days, minutes,
                material, EquipmentOf(material), [], new() { [muscle] = TrainingMusclePriority.Emphasize }, SplitFor(days),
                $"base|{TrainingGoal.Hypertrophy}|{level}|{days}|{material}|{minutes}"));

        result.AddRange(Cases());
        return result;
    }

    // The same inputs as ScenarioBatteryTests and ExpertReviewCases. Those stay the acceptance criteria; this only measures.
    private static IEnumerable<BaselineProfile> Cases()
    {
        BaselineProfile Case(string id, TrainingGoal goal, TrainingExperience level, int days, int minutes,
            string material = "gym", string[]? limitations = null, TrainingProgramSplit split = TrainingProgramSplit.Automatic) =>
            new(id, "cases", goal, level, days, minutes, material, EquipmentOf(material), limitations ?? [], null, split);

        yield return Case("C01", TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 60);
        yield return Case("C02", TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 45, limitations: ["Knee"]);
        yield return Case("C03", TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75);
        yield return Case("C04", TrainingGoal.Hypertrophy, TrainingExperience.Advanced, 6, 90, split: TrainingProgramSplit.PushPullLegs);
        yield return Case("C05", TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 2, 40);
        yield return Case("C06", TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, "home_db_bar");
        yield return Case("C07", TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75) with
        {
            Priorities = new()
            {
                [TrainingMuscleGroup.Glutes] = TrainingMusclePriority.Emphasize,
                [TrainingMuscleGroup.Deltoids] = TrainingMusclePriority.Emphasize,
                [TrainingMuscleGroup.Chest] = TrainingMusclePriority.Maintain
            },
            TwinId = "C03"
        };
        yield return Case("C08", TrainingGoal.Strength, TrainingExperience.Advanced, 4, 90, limitations: ["Shoulder"]);
    }

    public static PlanProfile PlanProfileOf(BaselineProfile p, bool sequence = false, bool preparation = false)
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday };
        return new PlanProfile(p.Goal, p.Level, new DateOnly(2026, 11, 16), 12, days.Take(p.Days).ToList(), p.Minutes, p.Equipment, [],
            p.Limitations, p.Split, true, 4,
            sequence ? PlanSchedulingMode.Sequence : PlanSchedulingMode.Calendar, sequence ? p.Days : 0,
            p.Priorities,
            !preparation ? TrainingReadiness.Regular : p.Level == TrainingExperience.Beginner ? TrainingReadiness.New : TrainingReadiness.Returning,
            preparation ? 2 : 0);
    }

    /// <summary>The block measured for each phase, and the week of it the indicators read.</summary>
    public static (MesocycleSlot Slot, int Week) SlotOf(string phase) => phase switch
    {
        "accumulation" => (new MesocycleSlot(1, 1, "accumulation", 1, 4), 3),
        // The last block of the plan, so its fourth week also goes through the final taper.
        "intensification" => (new MesocycleSlot(3, 1, IntensificationPhase.PhaseType, 9, 4), 3),
        "preparation" => (new MesocycleSlot(1, 1, PreparationPhase.PhaseType, 1, 2), 2),
        "deload" => (new MesocycleSlot(2, 1, "deload", 5, 1), 1),
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null)
    };
}

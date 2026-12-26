using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.Application.EngineConfig;

/// <summary>One verdict of the functional check: what was asked and whether the answer was sound.</summary>
public sealed record FunctionalCheckResult(string Name, bool Passed, string Detail);

/// <summary>The outcome of the functional check. <see cref="Passed"/> only when every single verdict passed.</summary>
public sealed record FunctionalCheckReport(IReadOnlyList<FunctionalCheckResult> Results)
{
    public bool Passed => Results.Count > 0 && Results.All(r => r.Passed);
}

/// <summary>
/// The minimal functional check of the engine after a deployment: with the configuration the process resolved, the real catalog and a few
/// SYNTHETIC profiles (fixed seed, fixed block, fixed instants), does the engine still select, size and count? It is not a scientific
/// validation of the decisions: it catches the operational failures an integration can cause (a provider that covers nothing, a plan
/// that cannot be generated, an exercise the configuration does not know, an impossible dose).
/// Pure by construction: no database, no clock, no random source, no network, no file, no write. Nothing it builds is persisted.
/// </summary>
public static class EngineFunctionalCheck
{
    public const int Seed = 7;
    /// <summary>More effective sets than this on one muscle in a single synthetic week is an impossible dose, not a heavy plan.</summary>
    public const decimal ImpossibleWeeklySets = 80m;

    private static readonly string[] FullGym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    private static readonly (string Name, TrainingGoal Goal, TrainingExperience Experience, int Days, TrainingProgramSplit Split, string[] Equipment)[] Scenarios =
    [
        ("hypertrophy-intermediate-3d-gym", TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, TrainingProgramSplit.Automatic, FullGym),
        ("strength-intermediate-4d-upperlower-gym", TrainingGoal.Strength, TrainingExperience.Intermediate, 4, TrainingProgramSplit.UpperLower, FullGym),
        ("hypertrophy-beginner-3d-no-equipment", TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, TrainingProgramSplit.Automatic, [])
    ];

    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    public static FunctionalCheckReport Run(IReadOnlyCollection<ExerciseCatalogItem> catalog, EngineContext context)
    {
        var results = new List<FunctionalCheckResult>();
        void Add(string name, bool passed, string detail) => results.Add(new(name, passed, detail));

        var active = catalog.Where(e => e.IsActive).ToList();
        var byId = active.ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);
        Add("catalog-readable", active.Count > 0, $"{active.Count} active exercises");
        if (active.Count == 0) return new(results);

        var covered = active.Count(e => context.Contributions.Covers(e.Id));
        Add("contribution-provider-covers-catalog", covered == active.Count, $"{covered}/{active.Count} active exercises covered");
        var prioritised = active.Count(e => context.Priorities.Covers(e.Id));
        Add("priority-provider-covers-catalog", prioritised == active.Count, $"{prioritised}/{active.Count} active exercises covered");

        CandidateMappingResult mapped;
        try { mapped = ExerciseCandidateMapper.Map(active, context); }
        catch (Exception ex) { Add("candidates-mapped", false, ex.GetType().Name); return new(results); }
        Add("candidates-mapped", mapped.Candidates.Count > 0, $"{mapped.Candidates.Count} candidates, {mapped.Skipped.Count} skipped");
        if (mapped.Candidates.Count == 0) return new(results);

        foreach (var scenario in Scenarios)
        {
            var name = scenario.Name;
            MesocycleGeneration generation;
            try
            {
                var profile = new PlanProfile(scenario.Goal, scenario.Experience, new DateOnly(2026, 11, 16), 12,
                    Days.Take(scenario.Days).ToList(), 75, scenario.Equipment, [], [], scenario.Split, true, 4);
                generation = MesocycleGenerator.Generate(profile, Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), mapped.Candidates);
            }
            catch (Exception ex) { Add($"{name}:generated", false, ex.GetType().Name); continue; }
            Add($"{name}:generated", generation.Succeeded, generation.Succeeded ? $"{generation.Sessions.Count} sessions" : string.Join(" | ", generation.Errors.Take(2)));
            if (!generation.Succeeded) continue;

            var exercises = generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).ToList();
            var unknown = exercises.Where(e => !byId.ContainsKey(e.ExerciseId)).Select(e => e.ExerciseId).Distinct().ToList();
            Add($"{name}:exercises-exist", exercises.Count > 0 && unknown.Count == 0, unknown.Count == 0 ? $"{exercises.Count} prescribed" : $"unknown: {string.Join(",", unknown.Take(3))}");
            var uncovered = exercises.Where(e => !context.Contributions.Covers(e.ExerciseId) || !context.Priorities.Covers(e.ExerciseId)).Select(e => e.ExerciseId).Distinct().ToList();
            Add($"{name}:providers-know-them", uncovered.Count == 0, uncovered.Count == 0 ? "all covered" : $"not covered: {string.Join(",", uncovered.Take(3))}");
            var badSets = exercises.Count(e => e.Sets <= 0);
            var repeated = generation.Sessions.Count(s => PrescriptionJson.Read(s.PrescriptionJson).GroupBy(e => e.ExerciseId).Any(g => g.Count() > 1));
            Add($"{name}:structure", badSets == 0 && repeated == 0, $"{badSets} without sets, {repeated} sessions repeating an exercise");

            // The dose of the first synthetic week, counted with the coefficients the providers gave the candidates (the statistics path).
            var candidates = mapped.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.OrdinalIgnoreCase);
            var first = generation.Sessions.Min(s => s.WeekNumber);
            var instant = new DateTimeOffset(2026, 11, 16, 12, 0, 0, TimeSpan.Zero);
            var workouts = generation.Sessions.Where(s => s.WeekNumber == first).Select((s, i) => new DoseWorkout(instant.AddDays(i),
                PrescriptionJson.Read(s.PrescriptionJson).Where(e => candidates.ContainsKey(e.ExerciseId)).Select(e =>
                {
                    var candidate = candidates[e.ExerciseId];
                    return new DoseExercise(e.ExerciseId, candidate.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(),
                        (candidate.EffectiveSecondaryMuscleGroups ?? []).Select(m => m.ToString()).ToList(), e.Sets,
                        candidate.MuscleContributions?.ToDictionary(c => c.Key.ToString(), c => c.Value),
                        candidate.ParticipatingWithoutMagnitude?.Select(m => m.ToString()).ToList(), candidate.ParticipationUnknown?.Select(m => m.ToString()).ToList());
                }).ToList())).ToList();
            var dose = LoadMetrics.Dose(workouts);
            var impossible = dose.Count(d => d.Sets < 0 || d.Sets > ImpossibleWeeklySets || d.Exposures < 0);
            Add($"{name}:dose", dose.Count > 0 && impossible == 0, $"{dose.Count} muscles counted, {impossible} impossible values");
        }
        return new(results);
    }
}

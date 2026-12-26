using Trazo.Application.EngineConfig;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>An exercise the engine cannot use, with the reason, so catalog gaps are visible.</summary>
public sealed record SkippedExercise(string ExerciseId, string Reason);

public sealed record CandidateMappingResult(
    IReadOnlyList<TrainingExerciseCandidate> Candidates,
    IReadOnlyList<SkippedExercise> Skipped);

/// <summary>
/// Converts catalog rows into the candidates the planning engine selects from. The catalog uses the same
/// vocabulary as the engine (movement patterns, muscle groups, goals, experience), so values are parsed, never
/// guessed: anything that does not match is dropped or the exercise is skipped and reported.
/// </summary>
public static class ExerciseCandidateMapper
{
    /// <summary>
    /// Maps the catalog with the context of the snapshot in force. The context is required: there is no default configuration. A consumer that
    /// only needs facts about the exercises uses <see cref="MapCatalogFacts"/>.
    /// </summary>
    public static CandidateMappingResult Map(IEnumerable<ExerciseCatalogItem> catalog, EngineContext context)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(context);
        var candidates = new List<TrainingExerciseCandidate>();
        var skipped = new List<SkippedExercise>();

        foreach (var item in catalog)
        {
            if (!item.IsActive) { skipped.Add(new(item.Id, "Hidden from the catalog.")); continue; }
            if (!context.Covers(item.Id)) { skipped.Add(new(item.Id, "Not part of the engine configuration in force; it needs a new configuration.")); continue; }
            if (item.RequiredEquipment.Any(value => string.Equals(value?.Trim(), "machine", StringComparison.OrdinalIgnoreCase)))
            { skipped.Add(new(item.Id, "Generic machine equipment is ambiguous; specify the exact machine type.")); continue; }

            if (!TryParse<TrainingMovementPattern>(item.MovementPattern, out var pattern))
            { skipped.Add(new(item.Id, $"Movement pattern '{item.MovementPattern}' is not supported by the engine.")); continue; }
            if (!TryParse<TrainingExperience>(item.MinimumExperience, out var experience))
            { skipped.Add(new(item.Id, $"Minimum experience '{item.MinimumExperience}' is not valid.")); continue; }

            var goals = ParseAll<TrainingGoal>(item.SuitableGoals);
            if (goals.Count == 0) { skipped.Add(new(item.Id, "No suitable goal the engine recognizes.")); continue; }
            var primary = ParseAll<TrainingMuscleGroup>(item.PrimaryMuscles);
            if (primary.Count == 0) { skipped.Add(new(item.Id, "No primary muscle group the engine recognizes.")); continue; }
            var secondary = ParseAll<TrainingMuscleGroup>(item.SecondaryMuscles).Where(m => !primary.Contains(m)).ToList();

            candidates.Add(new TrainingExerciseCandidate(
                ExerciseId: item.Id,
                CatalogVersion: $"{item.SeedVersion}-{item.UpdatedAt.UtcDateTime:yyyyMMddHHmm}",
                Name: item.NameEs.Length > 160 ? item.NameEs[..160] : item.NameEs,
                MovementPattern: pattern,
                RequiredEquipment: item.RequiredEquipment.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim()).ToList(),
                SuitableGoals: goals,
                MinimumExperience: experience,
                SelectionPriority: Math.Clamp(context.Priorities.LegacyPriority(item.Id, item.SelectionPriority), 0, 100),
                // Only an exercise whose metadata somebody reviewed is planned automatically.
                IsReviewed: item.MetadataReviewed,
                PrimaryMuscleGroups: primary,
                SecondaryMuscleGroups: secondary,
                EffectiveSecondaryMuscleGroups: ParseAll<TrainingMuscleGroup>(item.EffectiveSecondaryMuscles).Where(secondary.Contains).ToList(),
                Emphasis: ParseAll<TrainingExerciseEmphasis>(item.Emphasis),
                LimitationAreas: item.LimitationAreas.ToList(),
                AllowedTechniques: ParseAll<TrainingTechniqueType>(item.AllowedTechniques),
                MuscleContributions: TrainingStimulus.Parse(context.Contributions.Contributions(item.Id, item.MuscleContributions)),
                ParticipatingWithoutMagnitude: ParseAll<TrainingMuscleGroup>(context.Contributions.ParticipatingWithoutMagnitude(item.Id)) is { Count: > 0 } withoutMagnitude ? withoutMagnitude : null,
                ParticipationUnknown: ParseAll<TrainingMuscleGroup>(context.Contributions.ParticipationUnknown(item.Id)) is { Count: > 0 } unknownParticipation ? unknownParticipation : null,
                IsUnilateral: item.IsUnilateral,
                HypertrophyPreferredRepRange: Range(item.PreferredMinRepetitions, item.PreferredMaxRepetitions),
                HypertrophyAllowedRepRange: Range(item.AllowedMinRepetitions, item.AllowedMaxRepetitions),
                LiftSpecificity: Enum.TryParse<LiftSpecificity>(context.Priorities.LiftSpecificity(item.Id, item.LiftSpecificity), out var specificity) ? specificity : null,
                Functions: TrainingMuscleFunctions.Parse(item.MuscleFunctions)));
        }
        return new CandidateMappingResult(candidates, skipped);
    }

    /// <summary>
    /// For consumers that read facts about an exercise and never a coefficient, a priority or a specificity (<see cref="EngineContext.CatalogFacts"/>);
    /// also for the metadata checks of the tests. Not for selecting, ranking or counting.
    /// </summary>
    public static CandidateMappingResult MapCatalogFacts(IEnumerable<ExerciseCatalogItem> catalog) => Map(catalog, EngineContext.CatalogFacts);

    /// <summary>A range only when both ends are stored and make sense; anything else counts as not stated.</summary>
    private static TrainingRepetitionRange? Range(int? min, int? max) =>
        min is >= 1 && max is { } high && high > min && high <= 30 ? new(min.Value, high) : null;

    private static bool TryParse<T>(string? value, out T result) where T : struct, Enum =>
        Enum.TryParse(value?.Trim(), ignoreCase: true, out result) && Enum.IsDefined(result)
        && !int.TryParse(value, out _);

    private static List<T> ParseAll<T>(IEnumerable<string> values) where T : struct, Enum =>
        values.Select(v => TryParse<T>(v, out var parsed) ? (T?)parsed : null)
            .Where(v => v.HasValue).Select(v => v!.Value).Distinct().ToList();
}

using Trazo.Training;

namespace Trazo.Application.Catalog;

/// <summary>
/// What an editor that does not state the coefficients keeps of the stored ones. The role (the primary and secondary lists) and the size (the coefficient) are separate: a primary muscle keeps
/// whatever tenth it counted, a counted secondary keeps its tenth, and anything new gets the legacy default (1 for a primary, 0.5 for a counted secondary, 0 for an uncounted one).
/// </summary>
public static class ExerciseContributionKeeper
{
    /// <param name="participatingWithoutMagnitude">
    /// Muscles the configuration says take part with no reliable magnitude. The keeper writes no number for them (a default of 1 or 0.5 would invent one) and leaves them out of the result; the
    /// catalog column cannot hold the state, which belongs to the configuration (see <c>IMuscleContributionProvider</c>). Null or empty changes nothing.
    /// </param>
    public static Dictionary<string, decimal> Keep(ExerciseMetadata stored, ExerciseMetadata requested, IReadOnlyCollection<string>? participatingWithoutMagnitude = null)
    {
        var storedValues = stored.MuscleContributions ?? new Dictionary<string, decimal>();
        var primary = (requested.PrimaryMuscles ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var effective = (requested.EffectiveSecondaryMuscles ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cardio = string.Equals(requested.MovementPattern, "Cardio", StringComparison.OrdinalIgnoreCase);
        var kept = primary.ToDictionary(m => m, m =>
        {
            var before = storedValues.GetValueOrDefault(m, TrainingStimulus.Direct);
            return MuscleContribution.OnScale(before) && (MuscleContribution.HasAny(before) || cardio && before == 0m) ? before : TrainingStimulus.Direct;
        }, StringComparer.OrdinalIgnoreCase);
        foreach (var muscle in requested.SecondaryMuscles ?? [])
        {
            if (primary.Contains(muscle)) continue;
            var before = storedValues.GetValueOrDefault(muscle);
            kept[muscle] = !effective.Contains(muscle) ? 0m : MuscleContribution.OnScale(before) && MuscleContribution.HasAny(before) ? before : TrainingStimulus.Indirect;
        }
        if (participatingWithoutMagnitude is { Count: > 0 })
            foreach (var muscle in participatingWithoutMagnitude) kept.Remove(muscle);
        return kept;
    }
}

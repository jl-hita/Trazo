using Trazo.Application.Catalog;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// Turns a body area with a limitation or injury into exercises to avoid. Which areas an exercise is avoided for is reviewed
/// catalog data (<c>limitationAreas</c>), so an exercise added later is covered by declaring them, never by its name.
/// They narrow the choice, they never prescribe: the plan states it is not medical advice, and the user can exclude
/// more exercises by id. An exercise nobody has reviewed has no trustworthy declaration, so any limitation avoids it.
/// An area never makes a plan impossible on its own: when the exclusions leave overhead pressing or single-leg work
/// without any exercise the engine keeps or substitutes the sibling pattern (horizontal press, hinge) and says so in
/// the plan's warnings. Squat, hinge, horizontal press and row are never dropped: a profile left without one of them
/// still fails with the engine's explanation.
/// </summary>
public static class LimitationRules
{
    public static IReadOnlyList<string> Areas { get; } = ExerciseCatalogVocabulary.LimitationAreas;

    /// <summary>The canonical name of an area ("lower back" or "lowerback" give "LowerBack"), or null.</summary>
    public static string? Canonical(string? value)
    {
        var key = (value ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).Replace("_", string.Empty);
        return Areas.FirstOrDefault(area => area.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    private const string Shoulder = "Shoulder";
    /// <summary>Presses whose bar fixes the grip and the path of the arms.</summary>
    private static readonly string[] FixedBars = ["barbell", "smith-machine"];

    /// <summary>
    /// With a shoulder limitation nobody knows which movement bothers, so the horizontal presses that fix the grip give way to those
    /// that let the arms find their path (dumbbells, machines, cables), when the equipment offers one. Read from the movement pattern
    /// and the equipment, so it also holds for a catalog this repository has never seen. A precaution, not a diagnosis.
    /// </summary>
    private static string[] FixedBarPresses(
        IEnumerable<TrainingExerciseCandidate> catalog, IReadOnlyCollection<string>? availableEquipment,
        IReadOnlyCollection<string>? excludedByUser, HashSet<string> areas)
    {
        static string Token(string value) => value.Trim().ToLowerInvariant().Replace('_', '-').Replace(' ', '-');
        var available = (availableEquipment ?? []).Select(Token).ToHashSet(StringComparer.Ordinal);
        var excluded = (excludedByUser ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var presses = catalog.Where(c => c.MovementPattern == TrainingMovementPattern.HorizontalPush).ToArray();
        bool Fixed(TrainingExerciseCandidate c) => c.RequiredEquipment.Select(Token).Any(FixedBars.Contains);
        var alternative = presses.Any(c => !Fixed(c) && c.IsReviewed && !excluded.Contains(c.ExerciseId)
            && !(c.LimitationAreas?.Any(areas.Contains) ?? false)
            && (available.Count == 0 || c.RequiredEquipment.All(e => available.Contains(Token(e)))));
        return alternative ? presses.Where(Fixed).Select(c => c.ExerciseId).ToArray() : [];
    }

    /// <summary>With a shoulder limitation no press is prescribed heavier than this range, whatever the goal.</summary>
    public const int ShoulderPressMinimumRepetitions = 6;
    public const int ShoulderPressMaximumRepetitions = 10;

    public static IReadOnlyList<TrainingExercisePrescription> ProtectPresses(
        IReadOnlyList<TrainingExercisePrescription> exercises, IEnumerable<string> limitations, IReadOnlySet<string> pressIds) =>
        !limitations.Select(Canonical).Contains(Shoulder) ? exercises : exercises.Select(e =>
            !pressIds.Contains(e.ExerciseId) || e.MinRepetitions >= ShoulderPressMinimumRepetitions ? e : e with
            {
                MinRepetitions = ShoulderPressMinimumRepetitions,
                MaxRepetitions = Math.Max(ShoulderPressMaximumRepetitions, e.MaxRepetitions),
                TargetRepetitionsInReserve = Math.Max(2m, e.TargetRepetitionsInReserve ?? 2m),
                // The load was estimated for the heavier range: it is found again.
                TargetLoadKg = null, LoadBasis = null
            }).ToArray();

    /// <summary>Ids of the catalog exercises to avoid for the given limitations.</summary>
    public static IReadOnlyList<string> ExcludedExerciseIds(
        IEnumerable<string> limitations, IEnumerable<TrainingExerciseCandidate> catalog,
        IReadOnlyCollection<string>? availableEquipment = null, IReadOnlyCollection<string>? excludedByUser = null)
    {
        var areas = limitations.Select(Canonical).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (areas.Count == 0) return [];
        catalog = catalog.ToArray();
        var fixedPresses = areas.Contains(Shoulder) ? FixedBarPresses(catalog, availableEquipment, excludedByUser, areas) : [];
        return catalog
            .Where(candidate => !(candidate.IsReviewed || candidate.IsOwnedByCurrentProfessional) ||
                (candidate.LimitationAreas?.Any(areas.Contains) ?? false))
            .Select(candidate => candidate.ExerciseId)
            .Concat(fixedPresses)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }
}

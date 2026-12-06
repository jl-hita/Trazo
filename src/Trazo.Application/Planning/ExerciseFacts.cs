using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// What the closure of a stored session needs to know about the exercises of the catalog and a prescription does not carry: which are
/// demanding lifts (they want approach sets of their own) and which are done one side at a time (their sets take twice the work).
/// </summary>
public sealed record ExerciseFacts(IReadOnlySet<string> Demanding, IReadOnlySet<string> Unilateral)
{
    public static ExerciseFacts From(IEnumerable<TrainingExerciseCandidate> catalog)
    {
        var candidates = catalog as IReadOnlyCollection<TrainingExerciseCandidate> ?? catalog.ToList();
        return new(TrainingApproachSets.DemandingIds(candidates),
            candidates.Where(c => c.IsUnilateral).Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase));
    }
}

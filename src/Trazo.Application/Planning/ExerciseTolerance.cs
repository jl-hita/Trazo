using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>One time the user trained an exercise, reduced to what tolerance reads: discomfort or pain that the user reported.</summary>
public sealed record ToleranceExposure(string ExerciseId, DateTimeOffset PerformedAt, bool Complaint);

/// <summary>
/// Exercises the user has repeatedly not tolerated well. Only what the user said counts (discomfort or pain): a swap, a skipped set or
/// a lack of progress say nothing about it. One incident is never enough, the memory fades, and the effect is a preference for another
/// exercise in the next block, never an exclusion: with no alternative the exercise is still used. Not a diagnosis. Product values.
/// </summary>
public static class ExerciseTolerance
{
    public const int RecentExposures = 6;
    public const int MemoryDays = 84;
    public const int ComplaintsNeeded = 2;
    public const int PriorityPenalty = 30;

    public static IReadOnlySet<string> PoorlyTolerated(IEnumerable<ToleranceExposure> exposures, DateTimeOffset now) =>
        exposures.Where(e => (now - e.PerformedAt).TotalDays <= MemoryDays)
            .GroupBy(e => e.ExerciseId, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.OrderByDescending(e => e.PerformedAt).Take(RecentExposures).Count(e => e.Complaint) >= ComplaintsNeeded)
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<TrainingExerciseCandidate> Deprioritise(
        IReadOnlyList<TrainingExerciseCandidate> candidates, IReadOnlySet<string> poorlyTolerated) =>
        poorlyTolerated.Count == 0 ? candidates : candidates.Select(c => poorlyTolerated.Contains(c.ExerciseId)
            ? c with { SelectionPriority = Math.Max(0, c.SelectionPriority - PriorityPenalty) } : c).ToArray();
}

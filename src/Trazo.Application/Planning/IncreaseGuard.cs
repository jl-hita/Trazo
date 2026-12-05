using System.Text.Json;
using Trazo.Domain.Planning;

namespace Trazo.Application.Planning;

/// <summary>
/// The one reading of what the user reported that holds an automatic increase back. The adaptation, the load references of a new
/// block and the proposal shown with each session ask it, so none of them can raise what another one holds.
/// </summary>
public static class IncreaseGuard
{
    /// <summary>A pain report about a whole session holds every increase while it is among these latest workouts.</summary>
    public const int SessionPainWindow = 5;
    /// <summary>Pain or a strong discomfort on an exercise holds its increases while it is among its latest exposures.</summary>
    public const int ExerciseWindow = 3;

    public static bool HasPain(WorkoutSetLog set) =>
        set.PainReported || string.Equals(set.SkippedReason, "pain", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The exercises one workout marked as holding an increase: a strong discomfort, or pain told about an exercise that was no
    /// longer in the session. Unreadable feedback is missing feedback.
    /// </summary>
    public static IReadOnlySet<string> Marked(string? exerciseFeedbackJson) => Read(exerciseFeedbackJson, strong: true, pain: true);

    /// <summary>The exercises told to have a strong discomfort.</summary>
    public static IReadOnlySet<string> ToldStrong(string? exerciseFeedbackJson) => Read(exerciseFeedbackJson, strong: true, pain: false);

    /// <summary>The exercises told to hurt.</summary>
    public static IReadOnlySet<string> ToldPain(string? exerciseFeedbackJson) => Read(exerciseFeedbackJson, strong: false, pain: true);

    private static HashSet<string> Read(string? exerciseFeedbackJson, bool strong, bool pain)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(exerciseFeedbackJson)) return result;
        try
        {
            using var document = JsonDocument.Parse(exerciseFeedbackJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (var item in document.RootElement.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("exerciseId", out var id) && id.ValueKind == JsonValueKind.String
                    && ((strong && item.TryGetProperty("discomfort", out var d) && d.ValueKind == JsonValueKind.String
                         && string.Equals(d.GetString(), "strong", StringComparison.OrdinalIgnoreCase))
                        || (pain && item.TryGetProperty("pain", out var p) && p.ValueKind == JsonValueKind.True)))
                    result.Add(id.GetString()!);
        }
        catch (JsonException) { }
        return result;
    }

    /// <summary>
    /// Whether pain about a whole session holds: an open hold, whatever its age, or a report among the latest workouts that the
    /// person has not confirmed as gone. <paramref name="latestFirst"/> is newest first.
    /// </summary>
    public static bool SessionPain(IEnumerable<WorkoutLog> latestFirst, PainState? state = null)
    {
        state ??= PainState.None;
        return state.SessionOpen || latestFirst.Take(SessionPainWindow).Any(l => l.PainReported && state.SessionCounts(l));
    }

    /// <summary>
    /// The exercises held: those with an open pain hold, whatever its age, and those with a strong discomfort (or pain not yet
    /// confirmed as gone) in their latest exposures. The logs come newest first, with their sets.
    /// </summary>
    public static IReadOnlySet<string> HeldExercises(IEnumerable<WorkoutLog> latestFirst, PainState? state = null)
    {
        state ??= PainState.None;
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var held = new HashSet<string>(state.OpenExercises, StringComparer.OrdinalIgnoreCase);
        foreach (var log in latestFirst)
        {
            var marked = Marked(log.ExerciseFeedbackJson);
            var strong = ToldStrong(log.ExerciseFeedbackJson);
            var painful = PainState.PainfulExercises(log);
            foreach (var exercise in log.Sets.Select(s => s.ExerciseId).Concat(marked).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var exposure = seen.GetValueOrDefault(exercise);
                if (exposure >= ExerciseWindow) continue;
                seen[exercise] = exposure + 1;
                if (strong.Contains(exercise) || (painful.Contains(exercise) && state.ExerciseCounts(exercise, log)))
                    held.Add(exercise);
            }
        }
        return held;
    }
}

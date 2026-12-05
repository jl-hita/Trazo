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
    public static IReadOnlySet<string> Marked(string? exerciseFeedbackJson)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(exerciseFeedbackJson)) return result;
        try
        {
            using var document = JsonDocument.Parse(exerciseFeedbackJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (var item in document.RootElement.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("exerciseId", out var id) && id.ValueKind == JsonValueKind.String
                    && ((item.TryGetProperty("discomfort", out var d) && d.ValueKind == JsonValueKind.String
                         && string.Equals(d.GetString(), "strong", StringComparison.OrdinalIgnoreCase))
                        || (item.TryGetProperty("pain", out var p) && p.ValueKind == JsonValueKind.True)))
                    result.Add(id.GetString()!);
        }
        catch (JsonException) { }
        return result;
    }

    /// <summary>Whether one of the latest workouts was reported with pain. <paramref name="latestFirst"/> is newest first.</summary>
    public static bool SessionPain(IEnumerable<WorkoutLog> latestFirst) => latestFirst.Take(SessionPainWindow).Any(l => l.PainReported);

    /// <summary>The exercises with pain or a strong discomfort in their latest exposures. The logs come newest first, with their sets.</summary>
    public static IReadOnlySet<string> HeldExercises(IEnumerable<WorkoutLog> latestFirst)
    {
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var log in latestFirst)
        {
            var strong = Marked(log.ExerciseFeedbackJson);
            foreach (var exercise in log.Sets.Select(s => s.ExerciseId).Concat(strong).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var exposure = seen.GetValueOrDefault(exercise);
                if (exposure >= ExerciseWindow) continue;
                seen[exercise] = exposure + 1;
                if (strong.Contains(exercise) || log.Sets.Any(s => string.Equals(s.ExerciseId, exercise, StringComparison.OrdinalIgnoreCase) && HasPain(s)))
                    held.Add(exercise);
            }
        }
        return held;
    }
}

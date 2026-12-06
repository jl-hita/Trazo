using Trazo.Domain.Planning;

namespace Trazo.Application.Planning;

/// <summary>What the person's pain holds say: what is held now, and which earlier reports they have already closed.</summary>
public sealed class PainState
{
    private readonly HashSet<string> _open = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _resolved = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset? _sessionResolved;

    public static PainState None { get; } = new([]);

    public PainState(IEnumerable<PainHold> holds)
    {
        foreach (var hold in holds)
        {
            if (hold.ResolvedAt is not { } at)
            {
                if (hold.ExerciseId is { } open) _open.Add(open);
                else SessionOpen = true;
            }
            else if (hold.ExerciseId is { } id)
            {
                if (!_resolved.TryGetValue(id, out var known) || at > known) _resolved[id] = at;
            }
            else if (!(_sessionResolved >= at)) _sessionResolved = at;
        }
    }

    /// <summary>Pain about a whole session is still held: nothing may go up.</summary>
    public bool SessionOpen { get; }

    public IReadOnlySet<string> OpenExercises => _open;

    /// <summary>Whether the session pain of this workout still counts: it was registered after the last confirmation.</summary>
    public bool SessionCounts(WorkoutLog log) => !(_sessionResolved >= log.LoggedAt);

    /// <summary>Whether pain on this exercise in this workout still counts.</summary>
    public bool ExerciseCounts(string exerciseId, WorkoutLog log) =>
        !(_resolved.TryGetValue(exerciseId, out var at) && at >= log.LoggedAt);

    /// <summary>The exercises a workout reports pain on: its sets, and what was told about an exercise no longer in it.</summary>
    public static IReadOnlySet<string> PainfulExercises(WorkoutLog log) =>
        log.Sets.Where(IncreaseGuard.HasPain).Select(s => s.ExerciseId)
            .Concat(IncreaseGuard.ToldPain(log.ExerciseFeedbackJson)).ToHashSet(StringComparer.OrdinalIgnoreCase);
}

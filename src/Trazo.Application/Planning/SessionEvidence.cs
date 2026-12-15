using Trazo.Domain.Planning;

namespace Trazo.Application.Planning;

/// <summary>
/// What a logged or omitted session may say about how the person is coping with the training. A session that did not happen says
/// nothing about stress, progress or stagnation: an omission for a reason of the agenda (time, equipment, motivation, another reason, or none
/// given) leaves no evidence, and a session from before a long break does not describe the person who comes back. A physical reason
/// (fatigue, illness) is evidence, as it always was. Nothing here is compensated afterwards: omitted work is not given back as extra volume.
/// </summary>
public static class SessionEvidence
{
    private static readonly string[] PhysicalReasons = ["fatigue", "illness"];

    /// <summary>
    /// The session was left out or not done at all, and not for a physical reason. It is not an exposure, not a day of rest that went well
    /// and not a day that went badly.
    /// </summary>
    public static bool IsOmittedForAgenda(WorkoutOutcome outcome, string? reason) =>
        outcome == WorkoutOutcome.NotCompleted && !IsPhysical(reason);

    public static bool IsPhysical(string? reason) => PhysicalReasons.Contains(reason?.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A shortfall of sets is a sign of stress only when it was not caused by the agenda: a session cut short for lack of time or
    /// equipment did not show anything about recovery. With no reason given it stays a signal, as before.
    /// </summary>
    public static bool ShortfallSaysNothing(string? reason) =>
        reason is { Length: > 0 } && !IsPhysical(reason) && !string.Equals(reason, "None", StringComparison.OrdinalIgnoreCase);

    /// <summary>The sessions the session-level reading may use: no omission of the agenda and nothing before the last break (<see cref="StaleHistory"/>).</summary>
    public static IReadOnlyList<SessionRecord> Readable(IReadOnlyList<SessionRecord> oldestFirst) =>
        StaleHistory.SinceLastBreak(
            oldestFirst.Where(s => !IsOmittedForAgenda(s.Outcome, s.Reason)).ToList(), s => s.At);

    /// <summary>An exposure of an exercise in a session that was left out: it holds no set done and no sign of how it went.</summary>
    public static bool IsOmitted(ExerciseExposureRecord exposure) =>
        exposure.Outcome == WorkoutOutcome.NotCompleted && exposure.Sets.All(s => !s.Completed && !s.Pain);

    /// <summary>The exposures of one exercise that count as practice of it: no omitted session, nothing before the last break.</summary>
    public static IReadOnlyList<ExerciseExposureRecord> Practised(IReadOnlyList<ExerciseExposureRecord> oldestFirst)
    {
        var done = oldestFirst.Where(e => !IsOmitted(e)).ToList();
        return StaleHistory.SinceLastBreak(done.Count > 0 ? done : oldestFirst.ToList(), e => e.At);
    }
}

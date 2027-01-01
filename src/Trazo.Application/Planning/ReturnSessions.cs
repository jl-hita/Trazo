namespace Trazo.Application.Planning;

/// <summary>
/// The first workouts after a break (docs/return-after-break.md). What is answered about them adapts the sessions ahead, but the
/// performance is low for a reason that passes: once the person has trained normally again it says nothing about their level.
/// The breaks and how many sessions they cover are those of the lighter return (<see cref="AdjustmentAdvisor.EaseBackSessionsFor"/>):
/// product values, not findings.
/// </summary>
public static class ReturnSessions
{
    /// <param name="workouts">Workouts really done, in any order: an omitted session is not training.</param>
    /// <returns>The ids of those that were a way back after a break.</returns>
    public static IReadOnlySet<Guid> Of(IEnumerable<(Guid Id, DateTimeOffset At)> workouts)
    {
        var result = new HashSet<Guid>();
        DateTimeOffset? previous = null;
        var left = 0;
        foreach (var (id, at) in workouts.OrderBy(w => w.At))
        {
            if (previous is { } before && AdjustmentAdvisor.EaseBackSessionsFor((int)Math.Floor((at - before).TotalDays)) is > 0 and var covered)
                left = covered;
            previous = at;
            if (left == 0) continue;
            result.Add(id);
            left--;
        }
        return result;
    }

    /// <summary>
    /// What may speak for the person's level: everything except a return that a normal workout has since replaced. A return with
    /// nothing normal after it stays, because it is still the only thing known about the person now.
    /// </summary>
    public static IReadOnlyList<T> Settled<T>(IReadOnlyList<T> oldestFirst, Func<T, bool> isReturn)
    {
        var normalAfter = false;
        var kept = new List<T>(oldestFirst.Count);
        for (var i = oldestFirst.Count - 1; i >= 0; i--)
        {
            var back = isReturn(oldestFirst[i]);
            if (!back || !normalAfter) kept.Add(oldestFirst[i]);
            normalAfter |= !back;
        }
        kept.Reverse();
        return kept;
    }
}

namespace Trazo.Application.Planning;

/// <summary>
/// How old a performance may be and still say what the user can lift today. After longer than this the load is not proposed: the next
/// session of the exercise finds it again from the repetitions in reserve, and that first workout becomes the new reference. No
/// percentage of the old load is applied: how much strength is kept after a break differs too much between people and exercises to
/// choose one. The number of days is a product value (the same as the second step of <see cref="AdjustmentAdvisor"/>), not a finding.
/// </summary>
public static class StaleHistory
{
    public const int Days = 42;

    public static bool IsStale(DateTimeOffset performedAt, DateTimeOffset now) => (now - performedAt).TotalDays > Days;

    /// <summary>The part of an exposure history that belongs together: nothing before a gap longer than <see cref="Days"/>.</summary>
    public static IReadOnlyList<T> SinceLastBreak<T>(IReadOnlyList<T> oldestFirst, Func<T, DateTimeOffset> at)
    {
        for (var i = oldestFirst.Count - 1; i > 0; i--)
            if (IsStale(at(oldestFirst[i - 1]), at(oldestFirst[i]))) return oldestFirst.Skip(i).ToArray();
        return oldestFirst;
    }
}

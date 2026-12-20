using System.Globalization;

namespace Trazo.Training;

// F5.2, delivery 7: what one request for alternatives emits. Everything here describes what the finder already did; nothing decides anything.
// The trace object exists only when somebody observes (the finder passes null otherwise).

/// <summary>One request to <see cref="TrainingExerciseAlternativeFinder.Find"/>: its gap, the eligibility step, the match level, the ordering, what was returned and why.</summary>
internal sealed class AlternativesTrace(SelectionWatch watch, string currentExerciseId)
{
    private string Gap => SelectionIds.AlternativesGap(currentExerciseId);
    private OrderingRow[] _rows = [];

    public void Open(string? pattern, int poolSize, string? goal, string? experience, IReadOnlyList<string> equipment, IReadOnlyList<string> primary, int excluded, int limit, string? reason)
    {
        watch.Emit(a => new AlternativesRequested(a, Gap, goal, experience, equipment, primary, excluded, limit));
        watch.Emit(a => new GapOpened(a, Gap, GapKind.Alternatives, 0, "", 0, pattern, null, null, null, "AlternativesPool", poolSize, false, reason));
    }

    public void Removed(string rule, SelectionDisposition disposition, IReadOnlyList<string> survivors, IReadOnlyList<RemovedCandidate> removed) =>
        watch.Emit(a => new CandidatesEvaluated(a, Gap, rule, survivors, removed));

    /// <summary>The finder ended before ranking anything.</summary>
    public void NoneAvailable(string detail) =>
        watch.Emit(a => new GapResolved(a, Gap, GapOutcome.NoneAvailable, null, null, ObservationState.NotApplicable, null, null, [], [], detail));

    public void Ordered(IReadOnlyList<(string Id, string[] Values)> rows)
    {
        var result = new OrderingRow[rows.Count];
        string[]? previous = null;
        for (var i = 0; i < rows.Count; i++)
        {
            int? separated = null;
            if (previous is not null)
            {
                separated = -1;
                for (var k = 0; k < previous.Length; k++)
                    if (!string.Equals(previous[k], rows[i].Values[k], StringComparison.Ordinal)) { separated = k; break; }
            }
            result[i] = new OrderingRow(rows[i].Id, rows[i].Values, separated);
            previous = rows[i].Values;
        }
        _rows = result;
        if (result.Length == 0) return;
        watch.Emit(a => new OrderingApplied(a, Gap, SelectionOrderingIds.Alternatives, result));
    }

    public void Cut(string matchLevel, IReadOnlyList<string> poolIds, int limit, IReadOnlyList<ReturnedAlternative> returned) =>
        watch.Emit(a => new AlternativesCut(a, Gap, matchLevel, poolIds, limit, returned.Select(r => r.ExerciseId).ToArray()) { Details = returned });

    /// <summary>
    /// The end of a request that ranked something. The finder gives back the first <paramref name="limit"/> of the ranking: the first one is the one it puts forward
    /// (<c>SelectedId</c>), the others returned or cut are the ones that came after it. The decisive key is the first one separating the first from the second.
    /// </summary>
    public void Resolve(IReadOnlyList<string> ranked, int limit)
    {
        var losers = new List<Loser>();
        for (var i = 1; i < ranked.Count; i++)
        {
            if (i >= limit) { losers.Add(new Loser(ranked[i], SelectionDisposition.LostByOrdering, "X-04", null)); continue; }
            losers.Add(new Loser(ranked[i], SelectionDisposition.LostByOrdering, "X-03", KeyBetween(0, i)));
        }
        string? rule = null, criterion = null;
        var state = ObservationState.NotApplicable;
        if (ranked.Count > 1)
        {
            state = ObservationState.Observed;
            rule = "X-03";
            criterion = Criterion(KeyBetween(0, 1));
        }
        watch.Emit(a => new GapResolved(a, Gap, GapOutcome.Chosen, ranked[0], "FirstReturned", state, rule, criterion, ranked, losers, null));
    }

    // The first key of the chain that separates the candidate at the winner's rank from the one at the other rank: the smallest separation in between.
    private int KeyBetween(int winner, int other)
    {
        var key = int.MaxValue;
        for (var i = Math.Min(winner, other) + 1; i <= Math.Max(winner, other); i++) key = Math.Min(key, _rows[i].SeparatedBy ?? int.MaxValue);
        return key;
    }

    private static string Criterion(int key) => key switch
    {
        0 or 1 or 3 or 5 => "MuscleCoverage",
        2 or 6 => "IntrinsicPriority",
        4 => "Equipment",
        _ => "TieBreak"
    };

    public static string Text(bool value) => value ? "true" : "false";
    public static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
    public static string Text(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}

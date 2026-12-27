using System.Globalization;

namespace Trazo.Training;

// F5.2, delivery 6: what one attempt of the shortfall step emits. Everything here describes what FillShortfalls already did; nothing decides anything.
// The trace object exists only when somebody observes (the generator passes null otherwise).

/// <summary>One attempt of the shortfall step: one muscle, its candidates, the sessions tried for each, the choice and what it did to the muscle.</summary>
internal sealed class ShortfallTrace(SelectionWatch watch, int ordinal, string muscle)
{
    private string GapOf(int attempt) => SelectionIds.ShortfallGap(attempt, muscle, ordinal);
    private OrderingRow[] _rows = [];

    /// <summary>F5.9: the steering the observer may give this shortfall (null: none). See <see cref="ISelectionSteering"/>.</summary>
    public string? Steer(IReadOnlyList<string> eligible) => watch.Steer(a => new SteeringPoint(a, GapOf(a), GapKind.Shortfall, false, eligible));

    public void Detected(decimal threshold, IReadOnlyList<ShortfallEntry> lacking) =>
        watch.Emit(a => new ShortfallsDetected(a, GapOf(a), threshold, lacking));

    public void Open(decimal shortfall, int poolSize, string reason) =>
        watch.Emit(a => new GapOpened(a, GapOf(a), GapKind.Shortfall, 0, "", ordinal, null, null, muscle, shortfall, "ShortfallPool", poolSize, false, reason));

    public void Removed(string rule, SelectionDisposition disposition, IReadOnlyList<string> survivors, IReadOnlyList<RemovedCandidate> removed) =>
        watch.Emit(a => new CandidatesEvaluated(a, GapOf(a), rule, survivors, removed));

    /// <summary>The chain's result: seven key values per candidate and the first key on which each differs from the previous one.</summary>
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
        watch.Emit(a => new OrderingApplied(a, GapOf(a), SelectionOrderingIds.Shortfall, result));
    }

    public void Placement(string exerciseId, int session, bool fits, string? cause, decimal? seconds, int? sets) =>
        watch.Emit(a => new PlacementAttempted(a, GapOf(a), exerciseId, session, fits, cause, seconds is { } s ? (int)Math.Ceiling(s) : null) { Sets = sets });

    /// <summary>
    /// The end of the attempt. The generator walks the ranked candidates and stops at the first that fits some session, so every candidate ahead of the chosen one was tried in every
    /// session and did not fit (and with no choice, all of them): that is read from the final order. The decisive key is the first one separating the chosen from the next candidate.
    /// </summary>
    public void Resolve(IReadOnlyList<string> finalIds, string? chosen)
    {
        var losers = new List<Loser>();
        string? rule = null, criterion = null;
        var state = ObservationState.NotApplicable;
        var at = chosen is null ? int.MaxValue : IndexOf(finalIds, chosen);
        var detail = chosen is null ? (finalIds.Count == 0 ? "NoCandidate" : "NoCandidatePlaced") : at > 0 ? "FirstThatCanBePlaced" : null;
        for (var i = 0; i < finalIds.Count; i++)
        {
            if (i == at) continue;
            if (i < at) { losers.Add(new Loser(finalIds[i], SelectionDisposition.DidNotFit, "H-03", null)); continue; }
            var (lRule, lDisposition, key) = Between(at, i);
            losers.Add(new Loser(finalIds[i], lDisposition, lRule, key));
        }
        if (chosen is not null && at + 1 < finalIds.Count)
        {
            var (dRule, _, key) = Between(at, at + 1);
            state = ObservationState.Observed;
            rule = dRule;
            criterion = KeyCriterion(key);
        }
        watch.Emit(a => new GapResolved(a, GapOf(a), chosen is null ? GapOutcome.NoneAvailable : GapOutcome.Chosen, chosen, chosen is null ? null : "AddedToSession",
            state, rule, criterion, finalIds, losers, detail));
    }

    public void Effect(decimal before, decimal after, decimal threshold, bool exhausted, int? session, int? sets) =>
        watch.Emit(a => new ShortfallEffect(a, GapOf(a), muscle, before, after, after >= threshold, exhausted, session, sets));

    // The first key of the chain that separates the position of the winner from the position of the other: the minimum separation between them.
    private (string Rule, SelectionDisposition Disposition, int Key) Between(int winner, int other)
    {
        var key = int.MaxValue;
        for (var i = Math.Min(winner, other) + 1; i <= Math.Max(winner, other); i++) key = Math.Min(key, _rows[i].SeparatedBy ?? int.MaxValue);
        return key == 5 ? ("T-02", SelectionDisposition.LostByTieBreak, key) : ("H-02", SelectionDisposition.LostByOrdering, key);
    }

    private static string KeyCriterion(int key) => key switch
    {
        0 or 1 => "MuscleCoverage",
        2 => "IntrinsicPriority",
        3 or 4 => "Equipment",
        _ => "TieBreak"
    };

    private static int IndexOf(IReadOnlyList<string> list, string id)
    {
        for (var i = 0; i < list.Count; i++)
            if (string.Equals(list[i], id, StringComparison.OrdinalIgnoreCase)) return i;
        return int.MaxValue;
    }

    public static string Text(bool value) => value ? "true" : "false";
    public static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
    public static string Text(uint value) => value.ToString(CultureInfo.InvariantCulture);
}

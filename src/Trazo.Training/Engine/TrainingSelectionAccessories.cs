using System.Globalization;

namespace Trazo.Training;

// F5.2, delivery 5: what an accessory slot emits. Everything here describes what the slot already did; nothing decides anything. The trace object exists only
// when somebody observes (the generator passes null otherwise and every stage is then the plain Where it always was).

/// <summary>One accessory slot of one session, seen by an observer: opens the gap, reports each stage that took candidates out, the ordering chain, the reorderings and the end.</summary>
internal sealed class AccessoryTrace(SelectionWatch watch, int session, string title, int place)
{
    private string GapOf(int attempt) => SelectionIds.AccessoryGap(attempt, 0, session, place);
    private OrderingRow[] _chainRows = [];
    // The list as the chain left it, then after each reordering that changed it: (rule, ids). Used to say which rule put one candidate ahead of another.
    private readonly List<(string Rule, string[] Ids)> _orders = [];

    /// <summary>F5.9: the steering the observer may give this slot (null: none). See <see cref="ISelectionSteering"/>.</summary>
    public string? Steer(IReadOnlyList<string> eligible) => watch.Steer(a => new SteeringPoint(a, GapOf(a), GapKind.Accessory, false, eligible));

    public void Open(string slotKind, int poolSize, string reason) =>
        watch.Emit(a => new GapOpened(a, GapOf(a), GapKind.Accessory, session, title, place, null, slotKind, null, null, "AccessoryPool", poolSize, false, reason));

    /// <summary>The slot ended before looking at a single candidate (the regular slots were already exhausted).</summary>
    public void SkippedUnevaluated(string reason) =>
        watch.Emit(a => new GapResolved(a, GapOf(a), GapOutcome.Skipped, null, null, ObservationState.NotApplicable, null, null, [], [], reason));

    public void Removed(string rule, SelectionDisposition disposition, IReadOnlyList<string> survivors, IReadOnlyList<RemovedCandidate> removed) =>
        watch.Emit(a => new CandidatesEvaluated(a, GapOf(a), rule, survivors, removed));

    /// <summary>The chain's result: rows with the fifteen key values (strings) and the first key on which each row differs from the previous one.</summary>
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
        _chainRows = result;
        _orders.Add(("chain", result.Select(r => r.ExerciseId).ToArray()));
        // A chain with nobody left to sort is not an ordering that happened.
        if (result.Length == 0) return;
        watch.Emit(a => new OrderingApplied(a, GapOf(a), SelectionOrderingIds.Accessories, result));
    }

    /// <summary>A reordering rule changed the list: each exercise whose position changed is reported with where it was and where it is.</summary>
    public void Reorder(string rule, IReadOnlyList<string> before, IReadOnlyList<string> after, bool movedToFront = false)
    {
        if (before.SequenceEqual(after)) return;
        var last = _orders[^1].Ids;
        _orders.Add((rule, after.ToArray()));
        // A move to the front is one exercise jumping the queue: only it is reported (the rest shift by one without any rule acting on them).
        for (var i = 0; i < (movedToFront ? 1 : after.Count); i++)
        {
            var from = IndexOf(before, after[i]);
            if (from != i) { var to = i; var id = after[i]; watch.Emit(a => new Reordered(a, GapOf(a), rule, id, from, to)); }
        }
    }

    /// <summary>
    /// The end of the slot. The generator takes the first ranked candidate that fits the session time, so every candidate ahead of the chosen one was tried and did not fit
    /// (and with no choice, all of them were): that is read from the final order, not tracked separately.
    /// </summary>
    public void Resolve(IReadOnlyList<string> finalIds, string? chosen, Func<string, bool> renewed)
    {
        var losers = new List<Loser>();
        string? rule = null, criterion = null;
        var state = ObservationState.NotApplicable;
        var outcome = chosen is null ? GapOutcome.NoneAvailable : GapOutcome.Chosen;
        var detail = chosen is null ? (finalIds.Count == 0 ? "NoCandidate" : "NoCandidateFitsTheSessionTime")
            : IndexOf(finalIds, chosen) > 0 ? "FirstThatFitsTheSessionTime" : null;
        if (chosen is null)
            foreach (var id in finalIds) losers.Add(new Loser(id, SelectionDisposition.DidNotFit, "A-C01", null));
        else
        {
            var at = IndexOf(finalIds, chosen);
            foreach (var id in finalIds)
            {
                if (id == chosen) continue;
                if (IndexOf(finalIds, id) < at) { losers.Add(new Loser(id, SelectionDisposition.DidNotFit, "A-C01", null)); continue; }
                var (lRule, lDisposition, lKey) = Between(chosen, id);
                losers.Add(new Loser(id, lDisposition, lRule, lKey));
            }
            if (at + 1 < finalIds.Count)
            {
                var (dRule, _, key) = Between(chosen, finalIds[at + 1]);
                state = ObservationState.Observed;
                rule = dRule;
                criterion = key is { } k ? KeyCriterion(k, renewed(chosen) || renewed(finalIds[at + 1])) : "MuscleCoverage";
            }
        }
        watch.Emit(a => new GapResolved(a, GapOf(a), outcome, chosen, chosen is null ? null : "AddedToSession", state, rule, criterion, finalIds, losers, detail));
    }

    /// <summary>Why <paramref name="winner"/> is ahead of <paramref name="other"/>: the reordering that put it there, else the first key of the chain that separates them.</summary>
    private (string Rule, SelectionDisposition Disposition, int? Key) Between(string winner, string other)
    {
        for (var i = 1; i < _orders.Count; i++)
        {
            var wasAhead = IndexOf(_orders[i - 1].Ids, winner) < IndexOf(_orders[i - 1].Ids, other);
            var isAhead = IndexOf(_orders[i].Ids, winner) < IndexOf(_orders[i].Ids, other);
            if (wasAhead != isAhead) return (_orders[i].Rule, SelectionDisposition.LostByOrdering, null);
        }
        var a = IndexOf(_chainRows.Select(r => r.ExerciseId).ToArray(), winner);
        var b = IndexOf(_chainRows.Select(r => r.ExerciseId).ToArray(), other);
        var key = int.MaxValue;
        for (var i = Math.Min(a, b) + 1; i <= Math.Max(a, b); i++) key = Math.Min(key, _chainRows[i].SeparatedBy ?? int.MaxValue);
        return key switch
        {
            0 => ("A-O01", SelectionDisposition.LostByOrdering, key),
            >= 1 and <= 4 => ("A-O02", SelectionDisposition.LostByOrdering, key),
            >= 5 and <= 7 => ("A-O03", SelectionDisposition.LostByOrdering, key),
            8 => ("A-O04", SelectionDisposition.LostByOrdering, key),
            9 => ("A-O05", SelectionDisposition.LostByOrdering, key),
            13 => ("T-02", SelectionDisposition.LostByTieBreak, key),
            _ => ("A-O06", SelectionDisposition.LostByOrdering, key)
        };
    }

    // Key 9 is the curated priority, lowered for what the previous block used: it is a renewal (Rotation) only when one of the two was used, otherwise plain priority.
    private static string KeyCriterion(int key, bool renewalInvolved) => key switch
    {
        9 => renewalInvolved ? "Rotation" : "IntrinsicPriority",
        10 or 12 => "Equipment",
        13 or 14 => "TieBreak",
        _ => "MuscleCoverage"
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
    public static string Text(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}

internal static class AccessoryStages
{
    /// <summary>
    /// One condition of the accessory filter as its own step. Without a trace it is exactly <c>Where(keep)</c> (the same lazy conjunction the generator always had);
    /// with one the list is materialised and the candidates the step removed are reported, with the finer cause when <paramref name="detail"/> knows it.
    /// </summary>
    public static IEnumerable<T> Stage<T>(
        this IEnumerable<T> input, AccessoryTrace? trace, string rule, SelectionDisposition disposition, Func<T, string> idOf, Func<T, bool> keep,
        Func<T, (string Code, string? Qualifier)?>? detail = null)
    {
        if (trace is null) return input.Where(keep);
        var kept = new List<T>();
        var removed = new List<RemovedCandidate>();
        foreach (var item in input)
        {
            if (keep(item)) { kept.Add(item); continue; }
            var why = detail?.Invoke(item);
            removed.Add(new RemovedCandidate(idOf(item), disposition, rule, why?.Code) { Qualifier = why?.Qualifier });
        }
        if (removed.Count > 0) trace.Removed(rule, disposition, kept.Select(idOf).ToArray(), removed);
        return kept;
    }
}

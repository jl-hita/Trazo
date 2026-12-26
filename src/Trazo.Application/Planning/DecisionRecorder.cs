using System.Globalization;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// Records what the engine did while it chose exercises, as a passive observer of the real selection trace (the same events the shadow comparison reads). It computes no ranking and takes no part
/// in generation: it keeps only the events of the build the generator returned and turns them into <see cref="EngineSelectionFacts"/> per placed exercise. An aspect the trace does not carry stays
/// null, which an explanation reports as "not recorded"; a trace the engine had to cut is marked truncated so every aspect reads as partial.
/// </summary>
public sealed class DecisionRecorder : ISelectionObserver
{
    private readonly List<SelectionEvent> events = [];
    private RunSummary? summary;
    private int returnedAttempt;

    public SelectionRunContext? Context => null;

    public void Observe(SelectionEvent selectionEvent)
    {
        if (selectionEvent is RunSummary s) { summary = s; return; }
        if (events.Count < SelectionLimits.MaxEventsPerRun) events.Add(selectionEvent);
        if (selectionEvent is ResultReturned r) returnedAttempt = r.Attempt;
    }

    /// <summary>The run was cut, or the observer or an event construction faulted: nothing recorded can be called complete.</summary>
    public bool Truncated => faulted || summary is null || summary.Truncated || summary.ObserverFaults > 0 || summary.EventConstructionFaults > 0;

    private bool faulted;

    /// <summary>The recorder itself failed while observing: whatever it holds is incomplete.</summary>
    public void MarkFaulted() => faulted = true;

    /// <summary>The exercises the returned plan placed through a resolved gap, with the session each was placed in (a gap's session is its position in the plan).</summary>
    public IReadOnlyList<(string ExerciseId, int Session)> Placed() => ReturnedGaps()
        .Select(g => (g.Resolved.SelectedId!, g.Opened.Session)).Distinct().OrderBy(p => p.Session).ThenBy(p => p.Item1, StringComparer.Ordinal).ToList();

    private IEnumerable<(GapOpened Opened, GapResolved Resolved)> ReturnedGaps()
    {
        if (returnedAttempt == 0) yield break;
        var opened = events.OfType<GapOpened>().Where(e => e.Attempt == returnedAttempt).ToDictionary(e => e.GapId);
        foreach (var resolved in events.OfType<GapResolved>().Where(e => e.Attempt == returnedAttempt && e.SelectedId is not null && e.Outcome is GapOutcome.Chosen or GapOutcome.Substituted))
            if (opened.TryGetValue(resolved.GapId, out var open)) yield return (open, resolved);
    }

    /// <summary>
    /// The facts the trace holds about why the exercise stands in the session, or null when the returned plan did not place it there through a gap the trace saw.
    /// Each aspect is null when the trace carries nothing for it.
    /// </summary>
    public EngineSelectionFacts? FactsFor(string exerciseId, int? session = null)
    {
        var found = ReturnedGaps().FirstOrDefault(g => string.Equals(g.Resolved.SelectedId, exerciseId, StringComparison.OrdinalIgnoreCase) && (session is null || g.Opened.Session == session));
        if (found.Opened is null) return null;
        var gap = found.Opened.GapId;
        static string N(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        ExplanationFact Fact(string code, params (string, string)[] values) => new(code, values.ToDictionary(v => v.Item1, v => v.Item2));

        // The need: the hole the exercise was placed in, and the muscle shortfall the generator measured for it.
        var need = new List<ExplanationFact> { Fact("NEED.GAP",
            ("kind", found.Opened.Kind.ToString()), ("pattern", found.Opened.Pattern ?? ""), ("slotKind", found.Opened.SlotKind ?? ""), ("muscle", found.Opened.Muscle ?? ""),
            ("origin", found.Opened.Origin), ("leadsSession", found.Opened.Leads ? "true" : "false")) };
        var shortfall = events.OfType<ShortfallsDetected>().Where(e => e.Attempt == returnedAttempt && e.GapId == gap)
            .SelectMany(e => e.Lacking).FirstOrDefault(l => l.Muscle == found.Opened.Muscle);
        if (shortfall is not null)
            need.Add(Fact("NEED.MUSCLE_BELOW_RANGE", ("muscle", shortfall.Muscle), ("target", N(shortfall.Target)), ("volumeBefore", N(shortfall.Volume)), ("shortfall", N(shortfall.Shortfall))));

        // The choice against the others: the decisive criterion as the generator named it (only when it observed it), what it considered and what lost.
        var choice = new List<ExplanationFact>();
        var r = found.Resolved;
        if (r.DecisiveState == ObservationState.Observed && r.DecisiveCriterion is not null)
            choice.Add(Fact("DECISION.CRITERION", ("criterion", r.DecisiveCriterion), ("ruleId", r.DecisiveRuleId ?? ""), ("via", r.Via ?? "")));
        choice.Add(Fact("DECISION.CONSIDERED", ("count", r.Considered.Count.ToString(CultureInfo.InvariantCulture))));
        foreach (var loser in r.Losers.OrderBy(l => l.ExerciseId, StringComparer.Ordinal))
            choice.Add(Fact("ALTERNATIVE.LOST", ("exerciseId", loser.ExerciseId), ("ruleId", loser.RuleId), ("disposition", loser.Disposition.ToString()),
                ("decidedByKey", loser.DecidedByKey?.ToString(CultureInfo.InvariantCulture) ?? "")));

        // Intrinsic priority: where the exercise stood in the pool ordering by priority (the position, never the provisional value).
        List<ExplanationFact>? priority = null;
        var pool = events.OfType<OrderingApplied>().FirstOrDefault(e => e.Attempt == returnedAttempt && e.GapId == gap && e.OrderingId == SelectionOrderingIds.Pool);
        if (pool is not null && pool.Rows.Select((row, index) => (row, index)).FirstOrDefault(x => string.Equals(x.row.ExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase)) is { row: not null } at)
            priority = [Fact("PRIORITY.POOL_POSITION", ("position", (at.index + 1).ToString(CultureInfo.InvariantCulture)), ("of", pool.Rows.Count.ToString(CultureInfo.InvariantCulture)),
                ("separatedBy", at.row.SeparatedBy?.ToString(CultureInfo.InvariantCulture) ?? ""))];

        // Constraints: what the hard filters and reductions took out of this gap's candidates, by cause.
        var removed = events.OfType<CandidatesEvaluated>().Where(e => e.Attempt == returnedAttempt && e.GapId == gap).SelectMany(e => e.Removed)
            .GroupBy(c => (c.RuleId, c.DetailCode ?? "")).OrderBy(g => g.Key.RuleId, StringComparer.Ordinal).ThenBy(g => g.Key.Item2, StringComparer.Ordinal)
            .Select(g => Fact("CONSTRAINT.REMOVED", ("ruleId", g.Key.RuleId), ("cause", g.Key.Item2), ("count", g.Count().ToString(CultureInfo.InvariantCulture)))).ToList();

        // Continuity: the rotation the generator applied to this gap, when it applied one.
        var rotation = events.OfType<RotationApplied>().FirstOrDefault(e => e.Attempt == returnedAttempt && e.GapId == gap);
        var continuity = rotation is null ? null
            : new List<ExplanationFact> { Fact("CONTINUITY.ROTATION", ("mode", rotation.Mode.ToString()), ("previousUsed", string.Join(',', rotation.PreviousUsed.Order(StringComparer.Ordinal)))) };

        return new EngineSelectionFacts(priority, need, choice, removed.Count == 0 ? null : removed, continuity, Truncated);
    }
}

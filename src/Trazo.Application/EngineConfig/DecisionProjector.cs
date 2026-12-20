using System.Globalization;
using Trazo.Training;

namespace Trazo.Application.EngineConfig;

// F5.2 delivery 8: the projection of a selection trace onto the shadow comparison's vocabulary. It is pure: it reads the events of ONE run, keeps nothing and decides nothing.
// It only says, for each gap the returned attempt really opened, what was selected, which candidates were discarded and by which rule, who was still eligible and in which order,
// and the criterion the generator itself declared as decisive. What the comparison has no place for (counters, key values, the stage that left each loser) stays in the trace.

/// <summary>
/// The decisions of one run, ready to be replayed by <see cref="RecordedDecisions"/>. <see cref="Complete"/> is false when the trace was truncated or has no summary of an attempt:
/// a gap that was opened and never resolved is then in <see cref="Gaps"/> but has no record, which the comparison reports as a technical error, never as a decision.
/// </summary>
public sealed record ProjectedTrace(
    string RunId, string ConfigurationId, string EngineVersion, bool Complete,
    IReadOnlyList<ShadowGap> Gaps, IReadOnlyList<(ShadowGap Gap, ShadowDecision Decision)> Records)
{
    /// <summary>The recorded side of a comparison, under the rule id the caller gives it. The configuration and engine are the ones of THIS trace.</summary>
    public RecordedDecisions AsDecider(string ruleId) => new(ruleId, ConfigurationId, EngineVersion, Records);
}

public static class DecisionProjector
{
    /// <summary>The prefix of the reason a candidate was dropped by the window of priority (the window is not a stage with candidates of its own).</summary>
    public const string WindowDiscard = "RemovedByPreference:WINDOW";

    /// <summary>
    /// Projects the events of one run. Only the returned attempt counts (a generator run with several attempts returns one); a run without a header (an alternatives request) is attempt 0.
    /// A gap that did not apply (<see cref="GapOutcome.NotApplicable"/>) is left out of the gaps: it is not a missing decision. A gap that applied and has no resolution stays a gap without a record.
    /// </summary>
    public static ProjectedTrace Project(IReadOnlyList<SelectionEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var header = events.OfType<RunDeclared>().FirstOrDefault();
        var summary = events.OfType<RunSummary>().LastOrDefault();
        var attempt = summary?.ReturnedAttempt ?? 0;
        var complete = header is null ? true : summary is { Truncated: false };
        var runId = header?.RunId ?? "alternatives";
        var configuration = header?.Stamp is { } stamp
            ? string.Create(CultureInfo.InvariantCulture, $"cfg:{stamp.ConfigId}:{stamp.ManifestHash[..Math.Min(16, stamp.ManifestHash.Length)]}")
            : "cfg:none";
        var goal = header?.Goal ?? "";
        var level = header?.Experience ?? "";
        var equipment = header?.EquipmentKey ?? "";
        var seed = header?.Seed ?? 0;

        var mine = events.Where(e => e.Attempt == attempt && e is not RunDeclared and not RunSummary).ToArray();
        var resolved = mine.OfType<GapResolved>().GroupBy(r => r.GapId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        var evaluated = mine.OfType<CandidatesEvaluated>().ToLookup(c => c.GapId, StringComparer.Ordinal);
        var windows = mine.OfType<WindowApplied>().ToLookup(w => w.GapId, StringComparer.Ordinal);

        var gaps = new List<ShadowGap>();
        var records = new List<(ShadowGap, ShadowDecision)>();
        var ordinal = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var opened in mine.OfType<GapOpened>())
        {
            resolved.TryGetValue(opened.GapId, out var end);
            if (end is { Outcome: GapOutcome.NotApplicable }) continue;
            var pattern = PatternOf(opened);
            var slot = string.Create(CultureInfo.InvariantCulture, $"{opened.Session}|{pattern}");
            var place = ordinal.GetValueOrDefault(slot);
            ordinal[slot] = place + 1;
            var gap = new ShadowGap(runId, 1, opened.Session, place, pattern, goal, level, equipment, seed);
            gaps.Add(gap);
            if (end is null) continue;
            records.Add((gap, DecisionOf(end, evaluated[opened.GapId], windows[opened.GapId], configuration, header?.EngineVersion)));
        }
        return new ProjectedTrace(runId, configuration, header?.EngineVersion ?? TrainingProgramGenerator.EngineVersion, complete, gaps, records);
    }

    private static string PatternOf(GapOpened opened) => opened.Kind switch
    {
        GapKind.Main => "main:" + (opened.Pattern ?? "unknown"),
        GapKind.Accessory => "acc:" + (opened.SlotKind ?? "unknown"),
        GapKind.Shortfall => "short:" + (opened.Muscle ?? "unknown"),
        _ => "alt:" + (opened.GapId.StartsWith("alt:", StringComparison.Ordinal) ? opened.GapId[4..] : opened.GapId)
    };

    private static ShadowDecision DecisionOf(
        GapResolved end, IEnumerable<CandidatesEvaluated> stages, IEnumerable<WindowApplied> windows, string configuration, string? engine)
    {
        var discarded = new List<ShadowCandidate>();
        var gone = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stage in stages)
            foreach (var removed in stage.Removed)
                if (gone.Add(removed.ExerciseId))
                    discarded.Add(new ShadowCandidate(removed.ExerciseId, null, $"{removed.Disposition}:{stage.StageId}"));
        foreach (var window in windows)
            foreach (var outside in window.Outside)
                if (gone.Add(outside))
                    discarded.Add(new ShadowCandidate(outside, null, WindowDiscard));
        var eligible = end.Considered.Where(id => !gone.Contains(id)).Distinct(StringComparer.Ordinal)
            .Select((id, position) => new ShadowCandidate(id, position)).ToArray();
        var candidates = discarded.Concat(eligible).ToArray();

        var criterion = end.DecisiveState == ObservationState.Observed && Enum.TryParse<DecisiveCriterion>(end.DecisiveCriterion, out var named)
            ? named : DecisiveCriterion.Undeclared;
        var error = end.Outcome == GapOutcome.Failed ? "gap-failed:" + (end.DetailCode ?? "unknown") : null;
        return new ShadowDecision(end.SelectedId, criterion, candidates, configuration, error, engine, end.DecisiveRuleId);
    }
}

using System.Globalization;
using Trazo.Application.EngineConfig;
using Trazo.Training;

namespace Trazo.UnitTests.EngineConfig;

// F5.8 (test-only on purpose: no product file knows this): the hierarchical rule of F5.7 applied to the holes the REAL generator opened, in shadow only. The generator runs once, unchanged, with an observer that only
// records (F5.2). For every hole it resolved, this replay takes the SAME eligible candidates the generator presented and the SAME facts (previous block, weekly use,
// tolerance, seed) and asks what the candidate rule would have taken. Both sides therefore decide over identical inputs; nothing of the candidate reaches the generator,
// the configuration in force or any stored data. No integer projection: the rule keeps its tiers.
//
// What this is NOT: a second generation. The generator's later holes were decided knowing its own earlier choices, so a difference at one hole is not propagated to the
// holes after it. The counterfactual chain (ChainCandidate) only changes the continuity fact the rule reads from the previous block. See docs/engine-shadow-comparison.md.

internal enum ReplayKind { Main, Accessory, Shortfall }

internal enum ReplayStatus { Compared, NotComparable }

/// <summary>What the replay needs to know about the run besides its events. <see cref="PreviousBlock"/> is what the generator itself was given; <see cref="CandidatePreviousBlock"/> is the previous block of the candidate's own counterfactual chain (null: no chain).</summary>
internal sealed record ReplayInputs(
    string Goal, string Level, string Equipment, int Seed, string Label,
    IReadOnlySet<string> PreviousBlock, IReadOnlySet<string>? CandidatePreviousBlock, IReadOnlySet<string> Discouraged);

/// <summary>One hole of the real generator, with the decision of each side. Everything the comparison needs is here: nothing is recomputed later.</summary>
internal sealed record ReplayGap(
    ShadowGap Gap, ReplayKind Kind, ReplayStatus Status, string Reason, string? Axis, string? Pattern, bool PrincipalSlot, bool Leader,
    IReadOnlyList<string> Eligible, string? Legacy, DecisiveCriterion LegacyCriterion, string? Candidate, DecisiveCriterion CandidateCriterion, string? ChainCandidate,
    bool Provisional, IReadOnlyList<string> EquivalenceSet, IReadOnlyList<ShadowCandidateFact> Facts, IReadOnlyList<string> LegacyOrder, IReadOnlyList<string> CandidateOrder, string Trace = "")
{
    /// <summary>The rule moved to a worse acceptable tier only because every candidate of the best tier was discouraged by tolerance.</summary>
    public bool ToleranceMovedTier => Trace.Contains("tolerance-moved", StringComparison.Ordinal);

    public bool Compared => Status == ReplayStatus.Compared;
    public bool Differs => Compared && !string.Equals(Legacy, Candidate, StringComparison.Ordinal);
}

internal sealed record ReplayResult(IReadOnlyList<ReplayGap> Gaps, bool TraceComplete, int UnresolvedGaps);

internal static class GeneratorReplay
{
    public const string Evidence = "hole-by-hole replay of the real generator's trace, candidate in shadow only; the generator's later holes are not re-decided";

    /// <summary>
    /// Replays one run. <paramref name="candidates"/> are the generator's own candidates (the replay reads their primary groups and aptitude; it never changes them).
    /// A hole the rule cannot rank (no axis for the goal or the pattern, nothing it can classify) is NotComparable with the reason, never filled with the legacy choice.
    /// </summary>
    public static ReplayResult Replay(IReadOnlyList<SelectionEvent> events, ReplayInputs inputs, PriorityCandidateSet set, IReadOnlyCollection<TrainingExerciseCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(candidates);
        var byId = candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var projected = DecisionProjector.Project(events);
        var summary = events.OfType<RunSummary>().LastOrDefault();
        var attempt = summary?.ReturnedAttempt ?? 0;
        var mine = events.Where(e => e.Attempt == attempt && e is not RunDeclared and not RunSummary).ToArray();
        var resolved = mine.OfType<GapResolved>().GroupBy(r => r.GapId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        var weekly = mine.OfType<WeeklyUseObserved>().ToDictionary(w => w.GapId, w => w.Uses.ToDictionary(u => u.ExerciseId, u => u.Uses, StringComparer.Ordinal), StringComparer.Ordinal);
        var applicable = mine.OfType<GapOpened>().Where(o => !(resolved.TryGetValue(o.GapId, out var r) && r.Outcome == GapOutcome.NotApplicable)).ToArray();

        var gaps = new List<ReplayGap>();
        var tally = new Dictionary<string, int>(StringComparer.Ordinal);
        var unresolved = 0;
        for (var i = 0; i < applicable.Length && i < projected.Gaps.Count; i++)
        {
            var opened = applicable[i];
            var gap = projected.Gaps[i];
            var kind = opened.Kind switch { GapKind.Main => ReplayKind.Main, GapKind.Shortfall => ReplayKind.Shortfall, _ => ReplayKind.Accessory };
            if (!resolved.TryGetValue(opened.GapId, out var end)) { unresolved++; gaps.Add(Not(gap, kind, "unresolved-gap", opened)); continue; }
            if (opened.Kind == GapKind.Alternatives) { gaps.Add(Not(gap, kind, "alternatives-request", opened)); continue; }
            if (end.Outcome is not (GapOutcome.Chosen or GapOutcome.Substituted) || end.SelectedId is null)
            { gaps.Add(Not(gap, kind, "no-legacy-selection:" + end.Outcome, opened)); continue; }

            var eligibleIds = end.Considered.Distinct(StringComparer.Ordinal).Where(byId.ContainsKey).ToArray();
            var legacyCriterion = end.DecisiveState == ObservationState.Observed && Enum.TryParse<DecisiveCriterion>(end.DecisiveCriterion, out var named) ? named : DecisiveCriterion.Undeclared;
            var principal = kind == ReplayKind.Main;
            var axis = AxisOf(inputs.Goal, opened, kind, end.SelectedId, eligibleIds, byId, set, out var reason);
            if (axis is null) { Count(tally, end.SelectedId); gaps.Add(Not(gap, kind, reason, opened) with { Eligible = eligibleIds, Legacy = end.SelectedId, LegacyCriterion = legacyCriterion }); continue; }

            weekly.TryGetValue(opened.GapId, out var uses);
            PriorityCandidateFact Fact(string id, IReadOnlySet<string> previous) => new(
                id, 0, StrengthAptitudes.Of(byId[id]) == StrengthAptitude.High,
                inputs.Discouraged.Contains(id) ? ToleranceState.Discouraged : ToleranceState.Preferred,
                previous.Contains(id), uses is not null ? uses.GetValueOrDefault(id) : tally.GetValueOrDefault(id));
            var facts = eligibleIds.Select(id => Fact(id, inputs.PreviousBlock)).ToArray();
            var decision = PriorityCandidateSelector.Decide(set, axis.Gap(inputs.Seed, principal, opened.Leads), facts);
            string? chain = null;
            if (inputs.CandidatePreviousBlock is { } own)
                chain = PriorityCandidateSelector.Decide(set, axis.Gap(inputs.Seed, principal, opened.Leads), eligibleIds.Select(id => Fact(id, own)).ToArray()).SelectedId;

            var evaluated = eligibleIds.Select(id => new ShadowCandidateFact(id, axis.Evaluated(set, id), null)).ToArray();
            var ranked = decision.Order.ToHashSet(StringComparer.Ordinal);
            var order = decision.Order.Concat(eligibleIds.Where(id => !ranked.Contains(id)).OrderBy(id => id, StringComparer.Ordinal)).ToArray();
            if (decision.SelectedId is null) { Count(tally, end.SelectedId); gaps.Add(Not(gap, kind, "candidate-has-no-source:" + decision.Trace, opened) with { Eligible = eligibleIds, Legacy = end.SelectedId, LegacyCriterion = legacyCriterion, Axis = axis.Name }); continue; }

            gaps.Add(new ReplayGap(gap, kind, ReplayStatus.Compared, "", axis.Name, PatternOf(opened), principal, opened.Leads, eligibleIds, end.SelectedId, legacyCriterion,
                decision.SelectedId, decision.Decisive, chain, decision.Provisional, decision.EquivalenceSet, evaluated, eligibleIds, order, decision.Trace));
            Count(tally, end.SelectedId);
        }
        return new ReplayResult(gaps, projected.Complete, unresolved);
    }

    private static void Count(Dictionary<string, int> tally, string id) => tally[id] = tally.GetValueOrDefault(id) + 1;

    private static string? PatternOf(GapOpened opened) => opened.Pattern;

    private static ReplayGap Not(ShadowGap gap, ReplayKind kind, string reason, GapOpened opened) => new(
        gap, kind, ReplayStatus.NotComparable, reason, null, opened.Pattern, kind == ReplayKind.Main, opened.Leads, [], null, DecisiveCriterion.Undeclared, null,
        DecisiveCriterion.Undeclared, null, false, [], [], [], []);

    /// <summary>One axis of a hole: a muscle group (hypertrophy) or a lift (strength). Never both.</summary>
    private sealed record Axis(string Name, string? Group, string? Lift)
    {
        public PriorityGap Gap(int seed, bool principal, bool leader) => Group is not null ? PriorityGap.ForGroup(Group, principal, seed) : PriorityGap.ForLift(Lift!, leader, seed);
        public bool Evaluated(PriorityCandidateSet set, string id) => Group is not null
            ? set.HypertrophyOf(id, Group)?.Tier is { } tier && tier != HypertrophyTier.NotEvaluated
            : set.RoleOf(id, Lift!) != LiftRole.NotEvaluated;
    }

    /// <summary>
    /// The axis the rule needs, taken from DATA only. Hypertrophy: a main slot asks for the primary group most of its candidates share; an accessory or a shortfall asks for the
    /// group the generator itself decided to fill (its own choice's primary group, or the shortfall's muscle). Strength: the lift whose pattern the main slot has.
    /// The accessory axis is therefore the generator's, not the rule's: the replay measures "which exercise for this muscle", never "which muscle".
    /// </summary>
    private static Axis? AxisOf(
        string goal, GapOpened opened, ReplayKind kind, string legacySelected, IReadOnlyList<string> eligible,
        IReadOnlyDictionary<string, TrainingExerciseCandidate> byId, PriorityCandidateSet set, out string reason)
    {
        reason = "";
        if (string.Equals(goal, "Hypertrophy", StringComparison.OrdinalIgnoreCase))
        {
            string? group = null;
            if (kind == ReplayKind.Main)
                group = eligible.SelectMany(id => byId[id].PrimaryMuscleGroups.Select(g => g.ToString())).GroupBy(g => g, StringComparer.Ordinal)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();
            else if (kind == ReplayKind.Shortfall) group = opened.Muscle;
            else group = byId[legacySelected].PrimaryMuscleGroups.Select(g => g.ToString()).OrderBy(g => g, StringComparer.Ordinal).FirstOrDefault(g => set.Hypertrophy.Any(c => c.Group == g));
            if (group is null) { reason = "no-hypertrophy-axis"; return null; }
            if (!set.Hypertrophy.Any(c => c.Group == group)) { reason = "group-without-cells:" + group; return null; }
            return new Axis("group:" + group, group, null);
        }
        if (string.Equals(goal, "Strength", StringComparison.OrdinalIgnoreCase))
        {
            if (kind != ReplayKind.Main || opened.Pattern is null) { reason = "strength-axis-needs-a-main-lift-slot"; return null; }
            var lift = PriorityLifts.All.Where(p => string.Equals(p.Value, opened.Pattern, StringComparison.Ordinal)).Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault();
            if (lift is null) { reason = "pattern-without-lift-cells:" + opened.Pattern; return null; }
            return new Axis("lift:" + lift, null, lift);
        }
        reason = "goal-without-candidate:" + goal;
        return null;
    }

    /// <summary>Both sides of the replay as shadow deciders over the compared holes, so the F5.0 comparator and its report apply unchanged. Only compared holes enter.</summary>
    public static ShadowRunResult Compare(string runId, IEnumerable<ReplayGap> gaps)
    {
        var compared = gaps.Where(g => g.Compared).ToArray();
        var legacy = compared.Select(g => (g.Gap, new ShadowDecision(g.Legacy, g.LegacyCriterion, ShadowCandidates.FromFacts(g.Facts, g.LegacyOrder), "cfg:legacy-in-force", null, EngineVersionText, "legacy-selection"))).ToArray();
        var alternative = compared.Select(g => (g.Gap, new ShadowDecision(g.Candidate, g.CandidateCriterion, ShadowCandidates.FromFacts(g.Facts, g.CandidateOrder), PriorityCandidateSet.SetId, null, EngineVersionText, "priority-candidate-f5.7"))).ToArray();
        var source = new FactsSource(compared.ToDictionary(g => g.Gap.Key, g => g.Facts, StringComparer.Ordinal));
        return ShadowRunner.Run(new ShadowRunDefinition(runId, compared.Select(g => g.Gap).ToList(), source,
            new RecordedDecisions("legacy-selection", "cfg:legacy-in-force", EngineVersionText, legacy),
            new RecordedDecisions("priority-candidate-f5.7", PriorityCandidateSet.SetId, EngineVersionText, alternative)));
    }

    private static string EngineVersionText => Trazo.Application.EngineConfig.EngineConfigManifest.LegacyEngineVersion;

    private sealed class FactsSource(IReadOnlyDictionary<string, IReadOnlyList<ShadowCandidateFact>> facts) : IShadowCandidateSource
    {
        public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap) => facts.TryGetValue(gap.Key, out var f) ? f : [];
    }

    public static string Describe(ReplayGap gap) => string.Create(CultureInfo.InvariantCulture,
        $"{gap.Gap.CaseName}|s{gap.Gap.Session}|{gap.Kind}|{gap.Axis}|legacy={gap.Legacy}|candidate={gap.Candidate}|{gap.CandidateCriterion}");
}

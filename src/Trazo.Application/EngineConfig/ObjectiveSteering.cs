using Trazo.Training;

namespace Trazo.Application.EngineConfig;

// F9.2: the production consumer of the per-objective priority rule (F5.7, rule version f5.7-candidate-1). It is built from the snapshot of one plan operation, only
// when that snapshot carries an objective selection (that is, only when the configuration in force names the candidate rule); with the legacy configuration there is
// no steering at all, the generator receives no observer, and its output is byte for byte what it was.
//
// It speaks to the generator through the neutral seam of F5.9 (ISelectionSteering): the generator opens a hole, offers the exercises that survived every hard filter,
// and takes the answer only if it is one of them. The rule never sees a filter it could override, adds no number, and sums nothing across objectives: hypertrophy
// ranks by the tier of the exercise for a muscle group, strength by its role for a lift, each with its own order.

/// <summary>What a configuration that names the candidate rule hands to a plan operation: the set and the identity it was resolved against.</summary>
public sealed record ObjectiveSelection(PriorityCandidateSet Set, string RuleVersion, string SetHash, string CatalogHash)
{
    /// <summary>The steering of one generator call. One instance per call: it holds that call's state and nothing else.</summary>
    public ObjectiveSteering Steering(
        string goal, int seed, IReadOnlyCollection<TrainingExerciseCandidate> catalog, IReadOnlyList<string>? previousBlock, IReadOnlySet<string>? discouraged) =>
        new(goal, seed, Set, catalog.GroupBy(c => c.ExerciseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal),
            (previousBlock ?? []).ToHashSet(StringComparer.Ordinal), discouraged ?? new HashSet<string>(StringComparer.Ordinal));
}

/// <summary>The hierarchical rule applied to the holes of one generator call. Pure given its inputs; deterministic (the tie-break is a hash of the seed and the id).</summary>
public sealed class ObjectiveSteering(
    string goal, int seed, PriorityCandidateSet set, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId, IReadOnlySet<string> previous, IReadOnlySet<string> discouraged)
    : ISelectionObserver, ISelectionSteering
{
    private readonly Dictionary<string, GapOpened> opened = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, int>> weekly = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> tally = new(StringComparer.Ordinal);

    /// <summary>The holes the rule answered and the ones it left to the generator (with the reason): what a trace of the run would say about the steering.</summary>
    public List<ObjectiveHoleOutcome> Outcomes { get; } = [];

    public void Observe(SelectionEvent selectionEvent)
    {
        switch (selectionEvent)
        {
            case GapOpened o: opened[o.GapId] = o; break;
            case WeeklyUseObserved w: weekly[w.GapId] = w.Uses.ToDictionary(u => u.ExerciseId, u => u.Uses, StringComparer.Ordinal); break;
            case SlotChosen c: Bump(c.ExerciseId); break;
            case AccessoryChosen a when a.ExerciseId is not null: Bump(a.ExerciseId); break;
            case ShortfallRanked s when s.ChosenExerciseId is not null: Bump(s.ChosenExerciseId); break;
        }
    }

    private void Bump(string id) => tally[id] = tally.GetValueOrDefault(id) + 1;

    public string? Prefer(SteeringPoint point)
    {
        if (!opened.TryGetValue(point.GapId, out var hole)) return null;
        var eligible = point.Eligible.Where(byId.ContainsKey).ToArray();
        if (eligible.Length == 0) return null;
        var axis = AxisOf(goal, hole, eligible, byId, set, out var reason);
        if (axis is null) { Outcomes.Add(new(point.GapId, null, null, "defaulted:" + reason)); return null; }
        weekly.TryGetValue(point.GapId, out var uses);
        var decision = Decide(set, axis, seed, hole, eligible, byId, previous, discouraged, id => uses is not null ? uses.GetValueOrDefault(id) : tally.GetValueOrDefault(id));
        if (decision.SelectedId is null) { Outcomes.Add(new(point.GapId, axis.Name, null, "defaulted:" + decision.Trace)); return null; }
        Outcomes.Add(new(point.GapId, axis.Name, decision.SelectedId, decision.Decisive.ToString()));
        return decision.SelectedId;
    }

    public sealed record Axis(string Name, string? Group, string? Lift)
    {
        public PriorityGap Gap(int seed, bool principal, bool leader) => Group is not null ? PriorityGap.ForGroup(Group, principal, seed) : PriorityGap.ForLift(Lift!, leader, seed);
    }

    /// <summary>The axis of a hole, from data only. Null with the reason when the rule cannot rank the hole: the generator then keeps its own choice.</summary>
    public static Axis? AxisOf(string goal, GapOpened opened, IReadOnlyList<string> eligible, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId, PriorityCandidateSet set, out string reason)
    {
        reason = "";
        if (string.Equals(goal, "Hypertrophy", StringComparison.OrdinalIgnoreCase))
        {
            string? group;
            if (opened.Kind == GapKind.Main)
                group = eligible.SelectMany(id => byId[id].PrimaryMuscleGroups.Select(g => g.ToString())).GroupBy(g => g, StringComparer.Ordinal)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();
            else if (opened.Kind == GapKind.Shortfall) group = opened.Muscle;
            else // the generator ranks the slot by deficit: the group of its own first-ranked candidate that the set can classify
                group = byId[eligible[0]].PrimaryMuscleGroups.Select(g => g.ToString()).OrderBy(g => g, StringComparer.Ordinal).FirstOrDefault(g => set.Hypertrophy.Any(c => c.Group == g));
            if (group is null || !set.Hypertrophy.Any(c => c.Group == group)) { reason = "hypertrophy-group-without-cells"; return null; }
            return new Axis("group:" + group, group, null);
        }
        if (string.Equals(goal, "Strength", StringComparison.OrdinalIgnoreCase))
        {
            if (opened.Kind != GapKind.Main || opened.Pattern is null) { reason = "strength-axis-needs-a-main-lift-slot"; return null; }
            var lift = PriorityLifts.LiftOfPattern(opened.Pattern);
            if (lift is null) { reason = "pattern-without-lift-cells"; return null; }
            return new Axis("lift:" + lift, null, lift);
        }
        reason = "goal-without-candidate";
        return null;
    }

    public static PriorityDecision Decide(PriorityCandidateSet set, Axis axis, int seed, GapOpened opened, IReadOnlyList<string> eligible, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId,
        IReadOnlySet<string> previous, IReadOnlySet<string> discouraged, Func<string, int> uses)
    {
        var facts = eligible.Select(id => new PriorityCandidateFact(
            id, 0, StrengthAptitudes.Of(byId[id]) == StrengthAptitude.High, discouraged.Contains(id) ? ToleranceState.Discouraged : ToleranceState.Preferred, previous.Contains(id), uses(id))).ToArray();
        return PriorityCandidateSelector.Decide(set, axis.Gap(seed, opened.Kind == GapKind.Main, opened.Leads), facts);
    }
}

/// <summary>What the rule did with one hole: the axis it ranked, the exercise it chose (null when it left the hole to the generator) and why.</summary>
public sealed record ObjectiveHoleOutcome(string GapId, string? Axis, string? Selected, string Note);

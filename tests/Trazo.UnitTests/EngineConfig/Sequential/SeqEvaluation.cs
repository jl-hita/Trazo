using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.UnitTests.EngineConfig.Sequential;

// F5.9: two independent sequential walks of the REAL generator. Walk A is the rule in force, unobserved except for recording. Walk B is the same generator, from the same
// initial state, whose holes are steered by the F5.7 hierarchical rule through the neutral seam of the generator (ISelectionSteering): the rule decides, the generator carries
// the consequences (time, ceilings, the next holes, the next blocks). Each walk feeds its own blocks to its own next block and shares nothing mutable with the other.
// Nothing here is product code: the rule, its facts and the experiments below live in the test project only.

/// <summary>Variants of how the rule's best-tier set may be widened for renewal. <see cref="Strict"/> is F5.7 as it is; the others are HYPOTHESES, never decisions.</summary>
internal enum RuleVariant { Strict, RenewalAcrossAdjacentTiers, RenewalByStimulusFamily }

internal enum HistoryProfile { None, Sparse, RecentRepetitive, Varied, CloseVariants, DeclaredLifts, Old, ChangingMaterial }

/// <summary>One scenario of the battery. <see cref="EquipmentByBlock"/> (when given) replaces the profile's material block by block, for both walks alike.</summary>
internal sealed record SeqScenario(
    string Name, string Family, PlanProfile Profile, int Seed, HistoryProfile History = HistoryProfile.None, IReadOnlyList<IReadOnlyList<string>>? EquipmentByBlock = null);

/// <summary>What a scenario starts from, identical for every walk: the previous block (if any) and the exercises the tolerance step already discouraged.</summary>
internal sealed record SeqInitialState(IReadOnlySet<string> PreviousBlock, IReadOnlySet<string> Discouraged, string Description);

internal sealed record SeqHole(
    string GapId, GapKind Kind, int Session, string? Pattern, string? Selected, IReadOnlyList<string> Eligible, string? Axis, bool Steered, string Note,
    int BestTier, bool Provisional, DecisiveCriterion Criterion, bool Leads);

internal sealed record SeqBlock(int Number, bool Generated, IReadOnlyList<IReadOnlyList<string>> Sessions, IReadOnlyList<string> Exercises, IReadOnlyList<SeqHole> Holes, int Faults)
{
    public IReadOnlySet<string> Set => Exercises.ToHashSet(StringComparer.Ordinal);
}

internal sealed record SeqWalk(string Name, IReadOnlyList<SeqBlock> Blocks);

/// <summary>A scenario's four walks. <see cref="RuleOnStateOfB"/> is the rule in force run from B's state at every block: B against it isolates the rule, it against A isolates the propagation.</summary>
internal sealed record SeqResult(SeqScenario Scenario, SeqInitialState Initial, SeqWalk A, SeqWalk B, SeqWalk RuleOnStateOfB, IReadOnlyDictionary<RuleVariant, SeqWalk> Variants);

/// <summary>The hierarchical rule applied to one hole of the generator. Pure given its inputs.</summary>
internal static class SeqRule
{
    public sealed record Axis(string Name, string? Group, string? Lift)
    {
        public PriorityGap Gap(int seed, bool principal, bool leader) => Group is not null ? PriorityGap.ForGroup(Group, principal, seed) : PriorityGap.ForLift(Lift!, leader, seed);
    }

    /// <summary>The axis of a hole, from data only. Null with the reason when the rule cannot rank the hole: the generator then keeps its own choice, and the hole is reported as defaulted.</summary>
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

    /// <summary>
    /// The experimental widening for renewal (hypotheses only). When the best tier has ONE member and a non-principal slot would repeat it from the previous block, the strict rule has no
    /// alternative inside the tier; a hypothesis may look at the next tiers in the rule's own order. The intrinsic classification is never changed and nothing is scored.
    /// </summary>
    public static (string Selected, string Note) Widen(RuleVariant variant, PriorityDecision strict, IReadOnlySet<string> previous, bool principal, IReadOnlyDictionary<string, StimulusDescriptor> descriptors)
    {
        var selected = strict.SelectedId!;
        if (variant == RuleVariant.Strict) return (selected, "strict");
        if (principal || !previous.Contains(selected) || strict.EquivalenceSet.Count != 1) return (selected, "strict");
        foreach (var id in strict.Order.Skip(1))
        {
            if (previous.Contains(id)) continue;
            if (variant == RuleVariant.RenewalByStimulusFamily)
            {
                if (!descriptors.TryGetValue(id, out var a) || !descriptors.TryGetValue(selected, out var b)) continue;
                var relation = StimulusRedundancy.Judge(a, b).Relation;
                if (relation is StimulusRelation.SameExercise or StimulusRelation.VeryCloseVariant or StimulusRelation.NotEvaluable) continue;
            }
            return (id, "hypothesis-applied");
        }
        return (selected, "hypothesis-no-alternative");
    }
}

/// <summary>Records every event of a run and, when asked, steers the holes the rule can rank. One instance per generator call: it holds that walk's state and nothing else.</summary>
internal class SeqObserver(
    string label, string goal, int seed, PriorityCandidateSet set, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId, IReadOnlySet<string> previous,
    IReadOnlySet<string> discouraged, RuleVariant? steer, IReadOnlyDictionary<string, StimulusDescriptor> descriptors) : ISelectionObserver, ISelectionSteering
{
    public List<SelectionEvent> Events { get; } = [];
    protected readonly Dictionary<string, GapOpened> opened = new(StringComparer.Ordinal);
    protected readonly Dictionary<string, Dictionary<string, int>> weekly = new(StringComparer.Ordinal);
    protected readonly Dictionary<string, int> tally = new(StringComparer.Ordinal);
    protected readonly Dictionary<string, (string? Axis, string Note, int Tier, bool Provisional, DecisiveCriterion Criterion)> steered = new(StringComparer.Ordinal);
    public SelectionRunContext? Context { get; } = new(label, null);
    public IReadOnlyDictionary<string, (string? Axis, string Note, int Tier, bool Provisional, DecisiveCriterion Criterion)> Steered => steered;
    public int SteeringCalls { get; private set; }

    public void Observe(SelectionEvent e)
    {
        Events.Add(e);
        switch (e)
        {
            case GapOpened o: opened[o.GapId] = o; break;
            case WeeklyUseObserved w: weekly[w.GapId] = w.Uses.ToDictionary(u => u.ExerciseId, u => u.Uses, StringComparer.Ordinal); break;
            case SlotChosen c: Bump(c.ExerciseId); break;
            case AccessoryChosen a when a.ExerciseId is not null: Bump(a.ExerciseId); break;
            case ShortfallRanked s when s.ChosenExerciseId is not null: Bump(s.ChosenExerciseId); break;
        }
    }

    private void Bump(string id) => tally[id] = tally.GetValueOrDefault(id) + 1;

    public virtual string? Prefer(SteeringPoint point)
    {
        if (steer is not { } variant || !opened.TryGetValue(point.GapId, out var hole)) return null;
        SteeringCalls++;
        var eligible = point.Eligible.Where(byId.ContainsKey).ToArray();
        if (eligible.Length == 0) return null;
        var axis = SeqRule.AxisOf(goal, hole, eligible, byId, set, out var reason);
        if (axis is null) { steered[point.GapId] = (null, "defaulted:" + reason, 0, false, DecisiveCriterion.Undeclared); return null; }
        weekly.TryGetValue(point.GapId, out var uses);
        var decision = SeqRule.Decide(set, axis, seed, hole, eligible, byId, previous, discouraged, id => uses is not null ? uses.GetValueOrDefault(id) : tally.GetValueOrDefault(id));
        if (decision.SelectedId is null) { steered[point.GapId] = (axis.Name, "defaulted:" + decision.Trace, 0, false, DecisiveCriterion.Undeclared); return null; }
        var (selected, note) = SeqRule.Widen(variant, decision, previous, hole.Kind == GapKind.Main, descriptors);
        steered[point.GapId] = (axis.Name, note, decision.EquivalenceSet.Count, decision.Provisional, selected == decision.SelectedId ? decision.Decisive : DecisiveCriterion.Rotation);
        return selected;
    }
}

internal static class SeqRunner
{
    public const int Blocks = 4;
    public static readonly DateTimeOffset Now = new(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);
    private static readonly string[] FullGym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    // ------------------------------------------------------------------------------------------------------------------------ battery

    public static IReadOnlyList<SeqScenario> Battery()
    {
        var list = new List<SeqScenario>();
        // The 94 scenarios of F5.8 as they were (the grid's empty material list is an UNSPECIFIED list, see INC-133), so the earlier evaluation can be compared with this one.
        foreach (var s in ShadowGrid.Standard()) list.Add(new SeqScenario(s.Name, s.Profile.AvailableEquipment.Count == 0 ? "ref-unspecified-material" : "ref-grid", s.Profile, s.Seed));
        var gymDays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        PlanProfile Base(TrainingGoal goal) => new(goal, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 12, gymDays, 75, FullGym, [], [], TrainingProgramSplit.UpperLower, true, 4);
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        {
            var g = goal.ToString().ToLowerInvariant();
            foreach (var seed in new[] { 3, 4, 5 }) list.Add(new($"{g}-intermediate-4d-gym-s{seed}", "ref-extra-seed", Base(goal), seed));
            foreach (var seed in new[] { 1, 2 })
            {
                list.Add(new($"{g}-bodyweight-only-s{seed}", "ref-bodyweight-token", Base(goal) with { AvailableEquipment = ["mat"] }, seed));
                list.Add(new($"{g}-exclusions-s{seed}", "ref-excluded-exercises", Base(goal) with { ExcludedExerciseIds = ["bench-press", "barbell-row", "leg-press"] }, seed));
                list.Add(new($"{g}-tolerance-s{seed}", "ref-tolerance", Base(goal), seed, HistoryProfile.CloseVariants));
            }
        }
        foreach (var seed in new[] { 1, 2, 3 })
            list.Add(new($"strength-declared-lifts-s{seed}", "ref-declared-lifts", Base(TrainingGoal.Strength) with { PriorityLifts = [TrainingMovementPattern.Squat, TrainingMovementPattern.HorizontalPush] }, seed));
        list.Add(new("strength-declared-lifts-tolerance-s1", "ref-declared-lifts-tolerance", Base(TrainingGoal.Strength) with { PriorityLifts = [TrainingMovementPattern.Squat, TrainingMovementPattern.HorizontalPush] }, 1, HistoryProfile.DeclaredLifts));

        // INC-133: the material the person actually has, said without ambiguity. ["none"] is the contract's "I have nothing"; [] is "not said".
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced })
                foreach (var seed in new[] { 1, 2 })
                {
                    var days = new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday };
                    list.Add(new($"{goal}-{level}-3d-nomaterial-s{seed}".ToLowerInvariant(), "material-none-explicit",
                        new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, days, 75, [PlanProfileParser.NoEquipment], [], [], TrainingProgramSplit.Automatic, true, 4), seed));
                }

        // History: the same intermediate four-day gym profile under each representative history.
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var history in Enum.GetValues<HistoryProfile>().Where(h => h != HistoryProfile.None))
                foreach (var seed in new[] { 1, 2 })
                {
                    var profile = Base(goal);
                    if (history == HistoryProfile.DeclaredLifts) profile = profile with { PriorityLifts = [TrainingMovementPattern.Squat, TrainingMovementPattern.HorizontalPush] };
                    IReadOnlyList<IReadOnlyList<string>>? byBlock = history == HistoryProfile.ChangingMaterial
                        ? [FullGym, ["dumbbell", "bench"], FullGym, [PlanProfileParser.NoEquipment]] : null;
                    list.Add(new($"{goal}-history-{history}-s{seed}".ToLowerInvariant(), "history", profile, seed, history, byBlock));
                }
        return list;
    }

    // ------------------------------------------------------------------------------------------------------------------------ history

    /// <summary>The exposures a history profile stands for. Synthetic by construction: no real person is described.</summary>
    public static IReadOnlyList<ToleranceExposure> Exposures(HistoryProfile history, IReadOnlyList<string> previousBlock)
    {
        ToleranceExposure E(string id, int daysAgo, bool complaint) => new(id, Now.AddDays(-daysAgo), complaint);
        var first = previousBlock.FirstOrDefault() ?? "bench-press";
        return history switch
        {
            HistoryProfile.None => [],
            HistoryProfile.Sparse => [E(first, 10, true)],
            HistoryProfile.RecentRepetitive => Enumerable.Range(0, 6).Select(i => E(first, 3 + i * 4, i % 2 == 0)).ToArray(),
            HistoryProfile.Varied => previousBlock.Distinct().Take(12).SelectMany((id, i) => new[] { E(id, 5 + i, i % 5 == 0), E(id, 25 + i, false) }).ToArray(),
            HistoryProfile.CloseVariants => new[] { "incline-db-press", "squat", "cable-curl", "lat-pulldown" }.SelectMany(id => new[] { E(id, 6, true), E(id, 14, true), E(id, 20, false) }).ToArray(),
            HistoryProfile.DeclaredLifts => new[] { "squat", "bench-press" }.SelectMany(id => new[] { E(id, 7, true), E(id, 12, true), E(id, 30, false) }).ToArray(),
            HistoryProfile.Old => new[] { "squat", "bench-press", "incline-db-press" }.SelectMany(id => new[] { E(id, 100, true), E(id, 110, true) }).ToArray(),
            HistoryProfile.ChangingMaterial => [E("squat", 9, true), E("squat", 16, true)],
            _ => []
        };
    }

    // ------------------------------------------------------------------------------------------------------------------------ walks

    private static PlanProfile ProfileFor(SeqScenario scenario, int block) =>
        scenario.EquipmentByBlock is { } byBlock ? scenario.Profile with { AvailableEquipment = byBlock[Math.Min(block - 1, byBlock.Count - 1)] } : scenario.Profile;

    internal static SeqBlock Generate(SeqScenario scenario, int number, IReadOnlyCollection<TrainingExerciseCandidate> candidates, IReadOnlyList<string>? previous,
        SeqObserver observer)
    {
        var slot = new MesocycleSlot(number, number, "accumulation", 1 + 4 * (number - 1), 4);
        var generation = MesocycleGenerator.Generate(ProfileFor(scenario, number), scenario.Seed, slot, candidates, previousBlockExerciseIds: previous, observer: observer);
        var faults = observer.Events.OfType<RunSummary>().LastOrDefault()?.ObserverFaults ?? 0;
        if (!generation.Succeeded) return new SeqBlock(number, false, [], [], [], faults);
        var sessions = generation.Sessions.Select(s => (IReadOnlyList<string>)PrescriptionJson.Read(s.PrescriptionJson).Select(x => x.ExerciseId).ToArray()).ToArray();
        return new SeqBlock(number, true, sessions, sessions.SelectMany(s => s).ToArray(), HolesOf(observer), faults);
    }

    private static IReadOnlyList<SeqHole> HolesOf(SeqObserver observer)
    {
        var summary = observer.Events.OfType<RunSummary>().LastOrDefault();
        var attempt = summary?.ReturnedAttempt ?? 0;
        var mine = observer.Events.Where(e => e.Attempt == attempt && e is not RunDeclared and not RunSummary).ToArray();
        var resolved = mine.OfType<GapResolved>().GroupBy(r => r.GapId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        var holes = new List<SeqHole>();
        foreach (var o in mine.OfType<GapOpened>())
        {
            if (!resolved.TryGetValue(o.GapId, out var end) || end.Outcome is not (GapOutcome.Chosen or GapOutcome.Substituted)) continue;
            var steered = observer.Steered.TryGetValue(o.GapId, out var s);
            var declared = end.DecisiveState == ObservationState.Observed && Enum.TryParse<DecisiveCriterion>(end.DecisiveCriterion, out var c) ? c : DecisiveCriterion.Undeclared;
            var wasSteered = steered && s.Note is not null && !s.Note.StartsWith("defaulted", StringComparison.Ordinal);
            holes.Add(new SeqHole(o.GapId, o.Kind, o.Session, o.Pattern, end.SelectedId, end.Considered.Distinct(StringComparer.Ordinal).ToArray(), steered ? s.Axis : null, wasSteered,
                steered ? s.Note : "unsteered", wasSteered ? s.Tier : 0, steered && s.Provisional, wasSteered ? s.Criterion : declared, o.Leads));
        }
        return holes;
    }

    internal static SeqWalk Walk(string name, SeqScenario scenario, SeqInitialState initial, IReadOnlyCollection<TrainingExerciseCandidate> candidates, PriorityCandidateSet set,
        RuleVariant? steer, IReadOnlyDictionary<string, StimulusDescriptor> descriptors, SeqWalk? stateFrom = null)
    {
        var byId = candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var blocks = new List<SeqBlock>();
        IReadOnlyList<string>? previous = initial.PreviousBlock.Count == 0 ? null : initial.PreviousBlock.Order(StringComparer.Ordinal).ToArray();
        for (var number = 1; number <= Blocks; number++)
        {
            // A walk's next block receives what ITS OWN previous block produced; "rule on the state of B" receives what B produced, and nothing else.
            if (number > 1) previous = (stateFrom ?? new SeqWalk(name, blocks)).Blocks[number - 2].Exercises.Distinct(StringComparer.Ordinal).ToArray();
            var observer = new SeqObserver($"{scenario.Name}/{name}/b{number}", scenario.Profile.Goal.ToString(), scenario.Seed, set, byId,
                (previous ?? []).ToHashSet(StringComparer.Ordinal), initial.Discouraged, steer, descriptors);
            var block = Generate(scenario, number, candidates, previous, observer);
            blocks.Add(block);
            if (!block.Generated) break;
        }
        return new SeqWalk(name, blocks);
    }

    public static SeqInitialState InitialOf(SeqScenario scenario, IReadOnlyCollection<TrainingExerciseCandidate> catalog, PriorityCandidateSet set,
        IReadOnlyDictionary<string, StimulusDescriptor> descriptors)
    {
        IReadOnlySet<string> previous = new HashSet<string>(StringComparer.Ordinal);
        var history = scenario.History;
        if (history is HistoryProfile.RecentRepetitive or HistoryProfile.Varied or HistoryProfile.CloseVariants)
        {
            // A block the person already did, made by the rule in force from nothing: shared, immutable, the same for both walks.
            var observer = new SeqObserver(scenario.Name + "/block0", scenario.Profile.Goal.ToString(), scenario.Seed, set, catalog.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal),
                new HashSet<string>(), new HashSet<string>(), null, descriptors);
            var zero = Generate(scenario, 1, catalog, null, observer);
            previous = zero.Exercises.ToHashSet(StringComparer.Ordinal);
        }
        var exposures = Exposures(history, previous.Order(StringComparer.Ordinal).ToArray());
        var discouraged = ExerciseTolerance.PoorlyTolerated(exposures, Now).ToHashSet(StringComparer.Ordinal);
        return new SeqInitialState(previous, discouraged, $"history={history} exposures={exposures.Count} previous={previous.Count} discouraged={discouraged.Count}");
    }

    public static SeqResult Run(SeqScenario scenario, PriorityCandidateSet set, IReadOnlyCollection<TrainingExerciseCandidate> catalog, IReadOnlyDictionary<string, StimulusDescriptor> descriptors,
        IEnumerable<RuleVariant>? variants = null)
    {
        var initial = InitialOf(scenario, catalog, set, descriptors);
        // The immutable input both walks share: the catalog, with the tolerance step's priorities already lowered (as the plan service hands it to the generator).
        var candidates = initial.Discouraged.Count == 0 ? catalog.ToList() : ExerciseTolerance.Deprioritise(catalog.ToList(), initial.Discouraged).ToList();
        var a = Walk("A", scenario, initial, candidates, set, null, descriptors);
        var b = Walk("B", scenario, initial, candidates, set, RuleVariant.Strict, descriptors);
        var onB = Walk("A-on-state-of-B", scenario, initial, candidates, set, null, descriptors, stateFrom: b);
        var hypotheses = (variants ?? []).Where(v => v != RuleVariant.Strict).ToDictionary(v => v, v => Walk("B-" + v, scenario, initial, candidates, set, v, descriptors));
        return new SeqResult(scenario, initial, a, b, onB, hypotheses);
    }
}

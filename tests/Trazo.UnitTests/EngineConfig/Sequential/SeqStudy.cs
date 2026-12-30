using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.UnitTests.EngineConfig.Sequential;

// F5.10: the study behind decision D-27 (may the strict hierarchy yield to the renewal of accessories?). It reuses the F5.9 walks (the real generator, four
// blocks, each walk feeding its own next block, the rule deciding through the neutral seam) and varies ONLY how the rule treats continuity, renewal and the tier
// next to the best one. Every policy here is a hypothesis under study; none is the active rule and none is wired to anything in the product.

/// <summary>The policies compared. <see cref="Strict"/> is F5.7 as integrated; the others change one thing each.</summary>
internal enum StudyPolicy
{
    /// <summary>Not a policy: the rule in force, wrapped so that the same measures apply to it.</summary>
    Legacy,
    /// <summary>F5.7: tier, then tolerance, then continuity (principal) or renewal (accessory), then weekly variety, then the deterministic tie-break.</summary>
    Strict,
    /// <summary>Inside the best tier only tolerance and the deterministic tie-break decide: no continuity and no renewal at all.</summary>
    TieBreakOnly,
    /// <summary>Renewal inside the best tier for accessories; principal slots do not look at the previous block (tie-break only).</summary>
    RenewalAccessoriesOnly,
    /// <summary>Strict, but an accessory whose best tier has one member that the previous block used may take the contiguous tier, every time it would repeat.</summary>
    AdjacentUncapped,
    /// <summary>Same, but only from the first block in which the single member would be used for the Nth consecutive time, never a discouraged exercise, never a close variant of what it replaces.</summary>
    AdjacentCap1,
    AdjacentCap2,
    /// <summary>Cap 2 and the renewal must keep the stated function (muscle portion) the replaced exercise trains directly: a different variant of the same job, never another job.</summary>
    AdjacentCap2KeepsFunction,
    AdjacentCap3
}

/// <summary>What the rule saw and did at one hole, beyond what the generator finally chose.</summary>
internal sealed record StudyNote(string? Preferred, int SetSize, int NotPreviousInSet, int Eligible, int BestRank, int ChosenRank, bool Adjacent, string? Replaced, string Axis, bool Principal);

internal sealed class StudyObserver(
    string label, string goal, int seed, PriorityCandidateSet set, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId, IReadOnlySet<string> previous,
    IReadOnlySet<string> discouraged, StudyPolicy policy, IReadOnlyDictionary<string, StimulusDescriptor> descriptors, IReadOnlyDictionary<string, int> streak)
    : SeqObserver(label, goal, seed, set, byId, previous, discouraged, RuleVariant.Strict, descriptors)
{
    public Dictionary<string, StudyNote> Notes { get; } = new(StringComparer.Ordinal);

    public override string? Prefer(SteeringPoint point)
    {
        if (!opened.TryGetValue(point.GapId, out var hole)) return null;
        var eligible = point.Eligible.Where(byId.ContainsKey).ToArray();
        if (eligible.Length == 0) return null;
        var axis = SeqRule.AxisOf(goal, hole, eligible, byId, set, out var reason);
        if (axis is null) { steered[point.GapId] = (null, "defaulted:" + reason, 0, false, DecisiveCriterion.Undeclared); return null; }
        var principal = hole.Kind == GapKind.Main;
        IReadOnlySet<string> seen = policy == StudyPolicy.TieBreakOnly || (policy == StudyPolicy.RenewalAccessoriesOnly && principal) ? new HashSet<string>() : previous;
        weekly.TryGetValue(point.GapId, out var uses);
        Func<string, int> weeklyUses = policy == StudyPolicy.TieBreakOnly ? _ => 0 : id => uses is not null ? uses.GetValueOrDefault(id) : tally.GetValueOrDefault(id);
        var decision = SeqRule.Decide(set, axis, seed, hole, eligible, byId, seen, discouraged, weeklyUses);
        if (decision.SelectedId is null) { steered[point.GapId] = (axis.Name, "defaulted:" + decision.Trace, 0, false, DecisiveCriterion.Undeclared); return null; }

        var selected = decision.SelectedId;
        string? replaced = null;
        var bestRank = decision.SelectedId is { } s0 ? RankOf(axis, s0) : 0;
        var adjacent = false;
        if (policy is StudyPolicy.AdjacentCap1 or StudyPolicy.AdjacentCap2 or StudyPolicy.AdjacentCap2KeepsFunction or StudyPolicy.AdjacentCap3 && !principal)
        {
            // The product's own candidate rule (D-27), fed with the facts this walk knows: nothing here re-implements it.
            var facts = eligible.Select(id => new PriorityCandidateFact(id, 0, StrengthAptitudes.Of(byId[id]) == StrengthAptitude.High,
                discouraged.Contains(id) ? ToleranceState.Discouraged : ToleranceState.Preferred, previous.Contains(id), weeklyUses(id))).ToArray();
            var n = policy switch { StudyPolicy.AdjacentCap1 => 1, StudyPolicy.AdjacentCap2 or StudyPolicy.AdjacentCap2KeepsFunction => 2, _ => 3 };
            var renewed = StudyRenewal.Decide(set, axis.Gap(seed, principal, hole.Leads), facts, streak, policy == StudyPolicy.AdjacentCap2KeepsFunction ? KeepsFunction : Different, new RenewalParameters(n));
            if (renewed.SelectedId is { } chosen && !string.Equals(chosen, selected, StringComparison.Ordinal)) { replaced = selected; selected = chosen; adjacent = true; }
        }
        else if (policy == StudyPolicy.AdjacentUncapped && !principal && axis.Group is not null && decision.EquivalenceSet.Count == 1 && previous.Contains(selected))
        {
            foreach (var id in decision.Order.Skip(1))
            {
                if (previous.Contains(id) || RankOf(axis, id) != bestRank + 1) continue;
                replaced = selected; selected = id; adjacent = true;
                break;
            }
        }
        Notes[point.GapId] = new StudyNote(selected, decision.EquivalenceSet.Count, decision.EquivalenceSet.Count(id => !previous.Contains(id)), eligible.Length, bestRank, RankOf(axis, selected), adjacent, replaced, axis.Name, principal);
        steered[point.GapId] = (axis.Name, adjacent ? "hypothesis-applied" : "strict", decision.EquivalenceSet.Count, decision.Provisional, decision.Decisive);
        return selected;
    }

    /// <summary>Substantially different in stimulus: only a pair the catalog can judge and that is neither the same exercise nor a very close variant.</summary>
    private bool Different(string a, string b) =>
        descriptors.TryGetValue(a, out var x) && descriptors.TryGetValue(b, out var y)
        && StimulusRedundancy.Judge(x, y).Relation is not (StimulusRelation.SameExercise or StimulusRelation.VeryCloseVariant or StimulusRelation.NotEvaluable);

    /// <summary>Different in stimulus AND the alternative trains, directly or partially, every function the replaced exercise trains directly. Both must state their functions: without them the portion cannot be verified, so there is no renewal.</summary>
    private bool KeepsFunction(string alternative, string replaced)
    {
        if (!Different(alternative, replaced)) return false;
        var a = descriptors[alternative]; var r = descriptors[replaced];
        if (a.Functions.Count == 0 || r.Functions.Count == 0) return false;
        return r.Functions.Where(f => f.Value == "Direct").All(f => a.Functions.TryGetValue(f.Key, out var v) && v is "Direct" or "Partial");
    }

    private int RankOf(ObjectiveSteering.Axis axis, string id)
    {
        if (axis.Group is not null) return set.HypertrophyOf(id, axis.Group) is { } cell ? PriorityCandidateRules.HypertrophyRank(cell.Tier) : int.MaxValue;
        return PriorityCandidateRules.StrengthRank(set.RoleOf(id, axis.Lift!));
    }
}

internal sealed record StudyBlock(SeqBlock Block, IReadOnlyDictionary<string, StudyNote> Notes);
internal sealed record StudyWalk(StudyPolicy Policy, SeqScenario Scenario, SeqInitialState Initial, IReadOnlyList<StudyBlock> Blocks);

internal static class SeqStudyRunner
{
    public static StudyWalk Walk(SeqScenario scenario, StudyPolicy policy, PriorityCandidateSet set, IReadOnlyCollection<TrainingExerciseCandidate> catalog, IReadOnlyDictionary<string, StimulusDescriptor> descriptors)
    {
        var initial = SeqRunner.InitialOf(scenario, catalog, set, descriptors);
        var candidates = initial.Discouraged.Count == 0 ? catalog.ToList() : ExerciseTolerance.Deprioritise(catalog.ToList(), initial.Discouraged).ToList();
        var byId = candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var blocks = new List<StudyBlock>();
        IReadOnlyList<string>? previous = initial.PreviousBlock.Count == 0 ? null : initial.PreviousBlock.Order(StringComparer.Ordinal).ToArray();
        for (var number = 1; number <= SeqRunner.Blocks; number++)
        {
            if (number > 1) previous = blocks[^1].Block.Exercises.Distinct(StringComparer.Ordinal).ToArray();
            var streak = Streaks(blocks);
            var observer = new StudyObserver($"{scenario.Name}/{policy}/b{number}", scenario.Profile.Goal.ToString(), scenario.Seed, set, byId,
                (previous ?? []).ToHashSet(StringComparer.Ordinal), initial.Discouraged, policy, descriptors, streak);
            var block = SeqRunner.Generate(scenario, number, candidates, previous, observer);
            blocks.Add(new StudyBlock(block, observer.Notes));
            if (!block.Generated) break;
        }
        return new StudyWalk(policy, scenario, initial, blocks);
    }

    /// <summary>For every exercise: how many consecutive blocks, ending at the last one, it was chosen in an accessory slot.</summary>
    private static Dictionary<string, int> Streaks(IReadOnlyList<StudyBlock> blocks)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        if (blocks.Count == 0) return result;
        foreach (var id in blocks[^1].Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!).Distinct(StringComparer.Ordinal))
        {
            var n = 0;
            for (var b = blocks.Count - 1; b >= 0 && blocks[b].Block.Holes.Any(h => h.Kind != GapKind.Main && h.Selected == id); b--) n++;
            result[id] = n;
        }
        return result;
    }
}

internal static class SeqStudyReport
{
    private static string P(int part, int whole) => whole == 0 ? "n/a" : (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";
    private static string M(double sum, int n) => n == 0 ? "n/a" : (sum / n).ToString("0.00", CultureInfo.InvariantCulture);

    private static HashSet<string> Accessories(StudyBlock b) => b.Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!).ToHashSet(StringComparer.Ordinal);

    public sealed record Row(StudyPolicy Policy, int Walks, int Holes, int Repeats, int RepeatsWithFreshAlternative, int Adjacent, int BelowBest, int Distinct, int Families, int Groups, int Functions,
        Dictionary<StimulusRelation, int> Change, int Changed);

    public static Row Measure(IReadOnlyList<StudyWalk> walks, IReadOnlyDictionary<string, StimulusDescriptor> d, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId)
    {
        int holes = 0, repeats = 0, fresh = 0, adjacent = 0, below = 0, distinct = 0, families = 0, groups = 0, functions = 0, changed = 0;
        var change = new Dictionary<StimulusRelation, int>();
        foreach (var w in walks)
        {
            var all = w.Blocks.SelectMany(b => b.Block.Exercises).Distinct(StringComparer.Ordinal).Where(d.ContainsKey).Order(StringComparer.Ordinal).ToArray();
            distinct += all.Length;
            var parent = Enumerable.Range(0, all.Length).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            for (var i = 0; i < all.Length; i++)
                for (var j = i + 1; j < all.Length; j++)
                    if (StimulusRedundancy.Judge(d[all[i]], d[all[j]]).Relation is StimulusRelation.VeryCloseVariant or StimulusRelation.SameExercise) parent[Find(i)] = Find(j);
            families += Enumerable.Range(0, all.Length).Select(Find).Distinct().Count();
            groups += all.Where(byId.ContainsKey).SelectMany(id => byId[id].PrimaryMuscleGroups).Distinct().Count();
            functions += all.SelectMany(id => d[id].Functions.Select(f => f.Key + ":" + f.Value)).Distinct(StringComparer.Ordinal).Count();
            for (var b = 1; b < w.Blocks.Count; b++)
            {
                var previous = Accessories(w.Blocks[b - 1]);
                var before = w.Blocks[b - 1].Block.Holes.Where(h => h.Kind != GapKind.Main).ToDictionary(h => h.GapId, StringComparer.Ordinal);
                foreach (var h in w.Blocks[b].Block.Holes.Where(h => h.Kind != GapKind.Main))
                {
                    holes++;
                    var isRepeat = previous.Contains(h.Selected!);
                    if (isRepeat) repeats++;
                    if (w.Blocks[b].Notes.TryGetValue(h.GapId, out var n))
                    {
                        if (isRepeat && n.NotPreviousInSet > 0 && n.SetSize > 1) fresh++;
                        if (n.Adjacent) adjacent++;
                        if (n.ChosenRank > n.BestRank) below++;
                    }
                    if (before.TryGetValue(h.GapId, out var prior) && !string.Equals(prior.Selected, h.Selected, StringComparison.Ordinal) && d.ContainsKey(prior.Selected!) && d.ContainsKey(h.Selected!))
                    {
                        changed++;
                        var relation = StimulusRedundancy.Judge(d[prior.Selected!], d[h.Selected!]).Relation;
                        change[relation] = change.GetValueOrDefault(relation) + 1;
                    }
                }
            }
        }
        return new Row(walks[0].Policy, walks.Count, holes, repeats, fresh, adjacent, below, distinct, families, groups, functions, change, changed);
    }

    private static string Line(Row r) =>
        $"{r.Policy,-24} walks={r.Walks} accessory-holes(b2..b4)={r.Holes} repeat={r.Repeats} ({P(r.Repeats, r.Holes)}) repeat-with-an-unused-peer-in-the-tier={r.RepeatsWithFreshAlternative} contiguous-tier-used={r.Adjacent} ({P(r.Adjacent, r.Holes)}) below-best-tier={r.BelowBest} ({P(r.BelowBest, r.Holes)}) | per walk: distinct={M(r.Distinct, r.Walks)} families={M(r.Families, r.Walks)} groups={M(r.Groups, r.Walks)} stated-functions={M(r.Functions, r.Walks)} | changed-slots={r.Changed} -> {string.Join(" ", r.Change.OrderBy(x => x.Key).Select(x => $"{x.Key}={P(x.Value, r.Changed)}"))}";

    public static string Build(IReadOnlyList<SeqScenario> scenarios, PriorityCandidateSet set, IReadOnlyCollection<TrainingExerciseCandidate> candidates, IReadOnlyDictionary<string, StimulusDescriptor> d, string startSha)
    {
        var text = new StringBuilder();
        void L(string s = "") => text.Append(s).Append('\n');
        var byId = candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var policies = Enum.GetValues<StudyPolicy>().Where(p => p != StudyPolicy.Legacy).ToArray();
        var hyper = scenarios.Where(s => s.Profile.Goal == TrainingGoal.Hypertrophy).ToList();
        var strength = scenarios.Where(s => s.Profile.Goal == TrainingGoal.Strength).ToList();
        L($"f5.10 D-27 study | start-sha={startSha} engine={Trazo.Application.EngineConfig.EngineConfigManifest.LegacyEngineVersion} rule=f5.7-candidate-1 hypertrophy-scenarios={hyper.Count} strength-scenarios={strength.Count}");
        L("every policy is a hypothesis under study; none is the active rule. Repetition is reported, never scored: more or fewer repeats is not better or worse by itself.");

        var byPolicy = policies.ToDictionary(p => p, p => hyper.Select(s => SeqStudyRunner.Walk(s, p, set, candidates, d)).ToList());
        L(); L("== 1. Hypertrophy, all scenarios, by policy");
        foreach (var p in policies) L(Line(Measure(byPolicy[p], d, byId)));

        L(); L("== 2. Why the strict rule repeats (hypertrophy): size of the best tier at the hole");
        var strict = byPolicy[StudyPolicy.Strict];
        foreach (var (label, from, to) in new[] { ("1 member", 1, 1), ("2-3 members", 2, 3), ("4+ members", 4, 99) })
        {
            int holes = 0, repeats = 0;
            foreach (var w in strict) for (var b = 1; b < w.Blocks.Count; b++)
                {
                    var previous = Accessories(w.Blocks[b - 1]);
                    foreach (var h in w.Blocks[b].Block.Holes.Where(h => h.Kind != GapKind.Main && w.Blocks[b].Notes.TryGetValue(h.GapId, out var n) && n.SetSize >= from && n.SetSize <= to)) { holes++; if (previous.Contains(h.Selected!)) repeats++; }
                }
            L($"best tier with {label}: accessory holes={holes} repeat={repeats} ({P(repeats, holes)})");
        }
        int defaultsToGenerator = 0, preferredNotChosen = 0, preferredHoles = 0;
        foreach (var w in strict) foreach (var b in w.Blocks) foreach (var h in b.Block.Holes.Where(h => h.Kind != GapKind.Main))
                {
                    if (!b.Notes.TryGetValue(h.GapId, out var n)) { defaultsToGenerator++; continue; }
                    preferredHoles++;
                    if (!string.Equals(n.Preferred, h.Selected, StringComparison.Ordinal)) preferredNotChosen++;
                }
        L($"accessory holes the rule could not rank (left to the generator)={defaultsToGenerator}; holes the rule ranked={preferredHoles}; of which the generator placed something other than the rule's first choice (duration or ceiling did not fit it)={preferredNotChosen} ({P(preferredNotChosen, preferredHoles)})");

        var singles = strict.SelectMany(w => w.Blocks.SelectMany(b => b.Block.Holes.Where(h => h.Kind != GapKind.Main && b.Notes.TryGetValue(h.GapId, out var n) && n.SetSize == 1).Select(h => (n: b.Notes[h.GapId], h)))).ToList();
        L($"accessory holes whose best tier has one member, by axis (where a curation of the tiers would matter most): {string.Join(", ", singles.GroupBy(x => x.n.Axis).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(10).Select(g => $"{g.Key}={g.Count()}"))}");
        L($"the same holes by exercise (top 12): {string.Join(", ", singles.GroupBy(x => x.h.Selected!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(12).Select(g => $"{g.Key}={g.Count()}"))}");
        var provisional = strict.SelectMany(w => w.Blocks).SelectMany(b => b.Block.Holes).Count(h => h.Provisional);
        L($"holes decided on a provisional (not evaluated) cell: {provisional} of {strict.SelectMany(w => w.Blocks).SelectMany(b => b.Block.Holes).Count(h => h.Steered)} steered holes");

        L(); L("== 3. Sensitivity of the repetition to the seed, the history and the material (hypertrophy)");
        foreach (var p in new[] { StudyPolicy.Strict, StudyPolicy.AdjacentCap2 })
        {
            L($"policy {p}:");
            foreach (var g in hyper.GroupBy(s => s.Seed).OrderBy(g => g.Key)) L($"  seed {g.Key}: {Line(Measure(byPolicy[p].Where(w => g.Contains(w.Scenario)).ToList(), d, byId)).Split('|')[0]}");
            foreach (var g in hyper.GroupBy(s => s.History).OrderBy(g => g.Key)) L($"  history {g.Key}: {Line(Measure(byPolicy[p].Where(w => g.Contains(w.Scenario)).ToList(), d, byId)).Split('|')[0]}");
            foreach (var g in hyper.GroupBy(s => s.Family).OrderBy(g => g.Key, StringComparer.Ordinal)) L($"  family {g.Key}: {Line(Measure(byPolicy[p].Where(w => g.Contains(w.Scenario)).ToList(), d, byId)).Split('|')[0]}");
        }

        L(); L("== 4. Strength (the contiguous tier is never used for strength; principal slots keep their lift)");
        var strengthWalks = strength.Select(s => SeqStudyRunner.Walk(s, StudyPolicy.Strict, set, candidates, d)).ToList();
        L(Line(Measure(strengthWalks, d, byId)));
        foreach (var lift in PriorityLifts.All)
        {
            var rs = strengthWalks.Where(w => w.Blocks.SelectMany(b => b.Block.Holes).Any(h => h.Kind == GapKind.Main && h.Pattern == lift.Value)).ToList();
            int main = 0, kept = 0;
            foreach (var w in rs) for (var b = 1; b < w.Blocks.Count; b++)
                {
                    var prev = w.Blocks[b - 1].Block.Holes.Where(h => h.Kind == GapKind.Main && h.Pattern == lift.Value).Select(h => h.Selected).ToHashSet();
                    foreach (var h in w.Blocks[b].Block.Holes.Where(h => h.Kind == GapKind.Main && h.Pattern == lift.Value)) { main++; if (prev.Contains(h.Selected)) kept++; }
                }
            L($"lift {lift.Key} ({lift.Value}): scenarios={rs.Count} main slots b2..b4={main} kept from the previous block={kept} ({P(kept, main)})");
        }

        // ---- 5. the rule in force, F5.7 as it is, and the consolidated rule, side by side
        var runs = scenarios.Select(s => SeqRunner.Run(s, set, candidates, d)).ToList();
        StudyWalk Wrap(SeqScenario sc, SeqInitialState init, SeqWalk w) => new(StudyPolicy.Legacy, sc, init, w.Blocks.Select(b => new StudyBlock(b, new Dictionary<string, StudyNote>())).ToArray());
        var legacy = runs.Where(r => r.Scenario.Profile.Goal == TrainingGoal.Hypertrophy).Select(r => Wrap(r.Scenario, r.Initial, r.A)).ToList();
        L(); L("== 5. Hypertrophy: rule in force, F5.7 strict and the consolidated rule (AdjacentCap2 = study hypothesis, not a product rule)");
        L(Line(Measure(legacy, d, byId)).Replace("Legacy                  ", "RuleInForce             "));
        L(Line(Measure(byPolicy[StudyPolicy.Strict], d, byId)).Replace("Strict                  ", "F5.7Strict              "));
        L(Line(Measure(byPolicy[StudyPolicy.AdjacentCap2], d, byId)).Replace("AdjacentCap2            ", "Cap2 (no function guard)"));
        L(Line(Measure(byPolicy[StudyPolicy.AdjacentCap2KeepsFunction], d, byId)).Replace("AdjacentCap2KeepsFunction", "Cap2+function-kept"));

        // ---- 6. deltoid portions (INC-131): does ordering the GROUP lose the portions the catalog states?
        L(); L("== 6. Deltoid portions with direct work per block (the catalog states AnteriorDeltoid, LateralDeltoid, PosteriorDeltoid): blocks that train each portion directly");
        string[] portions = ["AnteriorDeltoid", "LateralDeltoid", "PosteriorDeltoid"];
        bool Direct(string id, string portion) => d.TryGetValue(id, out var x) && x.Functions.TryGetValue(portion, out var f) && f == "Direct";
        foreach (var (label, blocks) in new[] { ("rule in force", legacy.SelectMany(w => w.Blocks)), ("F5.7 strict", byPolicy[StudyPolicy.Strict].SelectMany(w => w.Blocks)), ("cap2 without function guard", byPolicy[StudyPolicy.AdjacentCap2].SelectMany(w => w.Blocks)), ("cap2 + function kept", byPolicy[StudyPolicy.AdjacentCap2KeepsFunction].SelectMany(w => w.Blocks)) })
        {
            var list = blocks.ToList();
            L($"{label}: blocks={list.Count} " + string.Join(" ", portions.Select(pt => $"{pt}={P(list.Count(b => b.Block.Exercises.Any(id => Direct(id, pt))), list.Count)}")) + $" lateral-and-posterior-together={P(list.Count(b => b.Block.Exercises.Any(id => Direct(id, "LateralDeltoid")) && b.Block.Exercises.Any(id => Direct(id, "PosteriorDeltoid"))), list.Count)}");
        }

        // ---- 7. strength by lift: how the principal slots are filled in each walk
        L(); L("== 7. Strength by target lift: role of the exercise that fills the principal slot of the lift's pattern (rule in force A / F5.7 B)");
        foreach (var lift in PriorityLifts.All)
            foreach (var side in new[] { "A", "B" })
            {
                int slots = 0, competition = 0, specific = 0, other = 0;
                foreach (var r in runs.Where(r => r.Scenario.Profile.Goal == TrainingGoal.Strength))
                    foreach (var h in (side == "A" ? r.A : r.B).Blocks.SelectMany(b => b.Holes).Where(h => h.Kind == GapKind.Main && h.Pattern == lift.Value))
                    {
                        slots++;
                        var role = set.RoleOf(h.Selected!, lift.Key);
                        if (role == LiftRole.Competition) competition++; else if (role == LiftRole.SpecificVariant) specific++; else other++;
                    }
                L($"{lift.Key} {side}: principal slots={slots} competition={P(competition, slots)} specific-variant={P(specific, slots)} other-roles={P(other, slots)}");
            }

        // ---- 8. the tolerance horizon (INC-134): what the cap of 40 sessions does to the 84 days
        L(); L("== 8. Tolerance horizon: days of history that 40 sessions cover, by sessions per week (the memory is 84 days)");
        foreach (var perWeek in new[] { 2, 3, 4, 5, 6 })
        {
            var covered = Math.Min(84.0, 40.0 / perWeek * 7);
            L($"{perWeek} sessions/week: 40 sessions cover {covered.ToString("0", CultureInfo.InvariantCulture)} days of the 84 ({P((int)Math.Round(100 * covered / 84.0), 100)} of the window); effective horizon={(covered < 84 ? "40 sessions" : "84 days")}");
        }
        return text.ToString();
    }
}

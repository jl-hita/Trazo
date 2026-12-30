using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>The deterministic report of the sequential evaluation. It describes; it scores nothing and names no winner.</summary>
internal static class SeqReport
{
    private static string Pct(int part, int whole) => whole == 0 ? "n/a" : (100m * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";
    private static string Mean(double sum, int n) => n == 0 ? "n/a" : (sum / n).ToString("0.00", CultureInfo.InvariantCulture);
    public static string Sha(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static bool Both(SeqResult r) => r.A.Blocks.Count == SeqRunner.Blocks && r.B.Blocks.Count == SeqRunner.Blocks && r.A.Blocks.All(b => b.Generated) && r.B.Blocks.All(b => b.Generated);

    private static HashSet<string> Ids(SeqBlock b, Func<SeqHole, bool> pick) => b.Holes.Where(pick).Select(h => h.Selected!).ToHashSet(StringComparer.Ordinal);
    private static bool IsMain(SeqHole h) => h.Kind == GapKind.Main;
    private static bool IsAccessory(SeqHole h) => h.Kind != GapKind.Main;

    /// <summary>Distinct exercises of a walk, how many are in the same family of stimulus (same exercise or very close variants joined), and how many muscle groups they train directly.</summary>
    private static (int Distinct, int Families, int Groups) Diversity(SeqWalk walk, IReadOnlyDictionary<string, StimulusDescriptor> d, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId)
    {
        var ids = walk.Blocks.SelectMany(b => b.Exercises).Distinct(StringComparer.Ordinal).Where(d.ContainsKey).Order(StringComparer.Ordinal).ToArray();
        var parent = Enumerable.Range(0, ids.Length).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        for (var i = 0; i < ids.Length; i++)
            for (var j = i + 1; j < ids.Length; j++)
                if (StimulusRedundancy.Judge(d[ids[i]], d[ids[j]]).Relation is StimulusRelation.VeryCloseVariant or StimulusRelation.SameExercise) parent[Find(i)] = Find(j);
        var groups = ids.Where(byId.ContainsKey).SelectMany(id => byId[id].PrimaryMuscleGroups).Distinct().Count();
        return (ids.Length, Enumerable.Range(0, ids.Length).Select(Find).Distinct().Count(), groups);
    }

    private static Dictionary<StimulusRelation, int> SessionPairs(SeqWalk walk, IReadOnlyDictionary<string, StimulusDescriptor> d)
    {
        var tally = new Dictionary<StimulusRelation, int>();
        foreach (var block in walk.Blocks)
            foreach (var session in block.Sessions.Select(s => s.Where(d.ContainsKey).ToArray()).Distinct(new SequenceComparer()))
                for (var i = 0; i < session.Length; i++)
                    for (var j = i + 1; j < session.Length; j++)
                    {
                        var relation = StimulusRedundancy.Judge(d[session[i]], d[session[j]]).Relation;
                        tally[relation] = tally.GetValueOrDefault(relation) + 1;
                    }
        return tally;
    }

    private sealed class SequenceComparer : IEqualityComparer<string[]>
    {
        public bool Equals(string[]? x, string[]? y) => x is not null && y is not null && x.SequenceEqual(y, StringComparer.Ordinal);
        public int GetHashCode(string[] value) => string.Join("|", value).GetHashCode(StringComparison.Ordinal) ^ 0; // only used inside one run
    }

    private static string Tally(Dictionary<StimulusRelation, int> t) => string.Join(" ", t.OrderBy(x => x.Key).Select(x => $"{x.Key}={x.Value}"));

    /// <summary>Accessory holes of blocks 2..4 that repeat an exercise the walk's own previous block took, with what could have made them different.</summary>
    private sealed record Repeat(SeqResult Result, int Block, SeqHole Hole);

    private static IEnumerable<Repeat> Repeats(SeqResult r, SeqWalk walk)
    {
        for (var b = 1; b < walk.Blocks.Count; b++)
        {
            var previous = Ids(walk.Blocks[b - 1], IsAccessory);
            foreach (var h in walk.Blocks[b].Holes.Where(IsAccessory)) if (previous.Contains(h.Selected!)) yield return new Repeat(r, b + 1, h);
        }
    }

    public static string Build(IReadOnlyList<SeqResult> results, PriorityCandidateSet set, IReadOnlyList<ExerciseCatalogItem> catalog, IReadOnlyCollection<TrainingExerciseCandidate> candidates,
        string startSha)
    {
        var text = new StringBuilder();
        void Line(string value = "") => text.Append(value).Append('\n');
        var d = catalog.Where(i => i.IsActive).ToDictionary(i => i.Id, StimulusDescriptor.Of, StringComparer.Ordinal);
        var byId = candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var complete = results.Where(Both).ToList();
        string[] goals = ["Hypertrophy", "Strength"];
        bool Goal(SeqResult r, string g) => r.Scenario.Profile.Goal.ToString() == g;

        Line($"f5.9 sequential shadow evaluation | start-sha={startSha} engine={Trazo.Application.EngineConfig.EngineConfigManifest.LegacyEngineVersion} candidate-set={PriorityCandidateSet.SetId} rule=f5.7-candidate-1");
        Line("walks: A = the rule in force, B = the same generator with its holes steered by the F5.7 rule; each walk feeds its own blocks to its own next block; A-on-state-of-B = the rule in force run from B's state at every block");
        Line($"scenarios={results.Count} complete={complete.Count} blocks-per-walk={SeqRunner.Blocks} walks-per-scenario=3 steering-faults={results.Sum(r => r.B.Blocks.Sum(b => b.Faults))} blocks-not-generated={results.Sum(r => new[] { r.A, r.B, r.RuleOnStateOfB }.Sum(w => w.Blocks.Count(b => !b.Generated)))}");
        Line($"initial-states-hash={Sha(string.Join("|", results.Select(r => r.Scenario.Name + ":" + string.Join(",", r.Initial.PreviousBlock.Order(StringComparer.Ordinal)) + ":" + string.Join(",", r.Initial.Discouraged.Order(StringComparer.Ordinal)))))[..16]} scenario-names-hash={Sha(string.Join("|", results.Select(r => r.Scenario.Name + "#" + r.Scenario.Seed)))[..16]}");
        foreach (var family in results.GroupBy(r => r.Scenario.Family).OrderBy(g => g.Key, StringComparer.Ordinal)) Line($"family {family.Key}: scenarios={family.Count()}");

        // ------------------------------------------------------------------------------------------------ A. propagation and selection
        Line();
        Line("== A. Two independent sequential walks");
        foreach (var goal in goals)
        {
            Line($"goal {goal}:");
            for (var b = 0; b < SeqRunner.Blocks; b++)
            {
                var rs = complete.Where(r => Goal(r, goal)).ToList();
                double jaccard = 0, jaccardRule = 0, jaccardProp = 0; int alignedHoles = 0, differentHoles = 0, ruleHoles = 0, ruleDifferent = 0, propHoles = 0, propDifferent = 0, steered = 0, defaulted = 0, holes = 0;
                foreach (var r in rs)
                {
                    var a = r.A.Blocks[b]; var bb = r.B.Blocks[b]; var on = r.RuleOnStateOfB.Blocks[b];
                    double J(HashSet<string> x, HashSet<string> y) => x.Union(y).Count() == 0 ? 1 : (double)x.Intersect(y).Count() / x.Union(y).Count();
                    jaccard += J(a.Set.ToHashSet(StringComparer.Ordinal), bb.Set.ToHashSet(StringComparer.Ordinal));
                    jaccardRule += J(on.Set.ToHashSet(StringComparer.Ordinal), bb.Set.ToHashSet(StringComparer.Ordinal));
                    jaccardProp += J(a.Set.ToHashSet(StringComparer.Ordinal), on.Set.ToHashSet(StringComparer.Ordinal));
                    void Align(SeqBlock x, SeqBlock y, ref int n, ref int diff)
                    {
                        var by = y.Holes.ToDictionary(h => h.GapId, StringComparer.Ordinal);
                        foreach (var h in x.Holes) if (by.TryGetValue(h.GapId, out var o) && o.Kind == h.Kind) { n++; if (!string.Equals(h.Selected, o.Selected, StringComparison.Ordinal)) diff++; }
                    }
                    Align(a, bb, ref alignedHoles, ref differentHoles);
                    Align(on, bb, ref ruleHoles, ref ruleDifferent);
                    Align(a, on, ref propHoles, ref propDifferent);
                    holes += bb.Holes.Count; steered += bb.Holes.Count(h => h.Steered); defaulted += bb.Holes.Count(h => !h.Steered);
                }
                Line($"  block {b + 1}: scenarios={rs.Count} mean-set-similarity A~B={Mean(jaccard, rs.Count)} (rule only B~A-on-B={Mean(jaccardRule, rs.Count)}, state only A~A-on-B={Mean(jaccardProp, rs.Count)}) aligned-holes A~B different={differentHoles}/{alignedHoles} ({Pct(differentHoles, alignedHoles)}) rule-only={ruleDifferent}/{ruleHoles} ({Pct(ruleDifferent, ruleHoles)}) state-only={propDifferent}/{propHoles} ({Pct(propDifferent, propHoles)}) B-holes steered={steered} left-to-the-generator={defaulted}");
            }
        }
        var defaultReasons = complete.SelectMany(r => r.B.Blocks.SelectMany(b => b.Holes)).Where(h => !h.Steered).GroupBy(h => h.Note.Contains(':') ? h.Note.Split(':')[1].Split(' ')[0] : h.Note).OrderBy(g => g.Key, StringComparer.Ordinal);
        foreach (var g in defaultReasons) Line($"  not-comparable (left to the generator) {g.Key}={g.Count()}");
        var unexplained = complete.SelectMany(r => r.B.Blocks.SelectMany(b => b.Holes)).Count(h => h.Steered && h.Criterion == DecisiveCriterion.Undeclared);
        Line($"  steered holes whose decisive criterion the rule did not declare (unexplained)={unexplained}");

        // ------------------------------------------------------------------------------------------------ B. continuity and renewal
        Line();
        Line("== B. Continuity and renewal (each walk against its own previous block; no acceptance threshold: more of either is not better)");
        foreach (var goal in goals)
            foreach (var (label, pick) in new (string, Func<SeqHole, bool>)[] { ("principal", IsMain), ("accessory", IsAccessory) })
                foreach (var side in new[] { "A", "B" })
                {
                    var parts = new List<string>();
                    for (var b = 1; b < SeqRunner.Blocks; b++)
                    {
                        int kept = 0, total = 0;
                        foreach (var r in complete.Where(r => Goal(r, goal)))
                        {
                            var walk = side == "A" ? r.A : r.B;
                            var previous = Ids(walk.Blocks[b - 1], pick);
                            foreach (var id in Ids(walk.Blocks[b], pick)) { total++; if (previous.Contains(id)) kept++; }
                        }
                        parts.Add($"b{b}->b{b + 1}: {kept}/{total} ({Pct(kept, total)})");
                    }
                    Line($"{goal} {label} {side}: kept {string.Join("; ", parts)}");
                }
        foreach (var goal in goals)
            foreach (var side in new[] { "A", "B" })
            {
                var repeats = complete.Where(r => Goal(r, goal)).SelectMany(r => Repeats(r, side == "A" ? r.A : r.B)).Count();
                var holes = complete.Where(r => Goal(r, goal)).SelectMany(r => (side == "A" ? r.A : r.B).Blocks.Skip(1).SelectMany(b => b.Holes.Where(IsAccessory))).Count();
                Line($"{goal} accessory holes in blocks 2..4 {side}: {holes}; repeat the walk's previous block={repeats} ({Pct(repeats, holes)})");
            }
        foreach (var side in new[] { "A", "B" })
        {
            var runs = new Dictionary<int, int>();
            foreach (var r in complete)
            {
                var walk = side == "A" ? r.A : r.B;
                var sets = walk.Blocks.Select(b => Ids(b, IsAccessory)).ToArray();
                foreach (var id in sets.SelectMany(s => s).Distinct(StringComparer.Ordinal))
                {
                    int best = 0, run = 0;
                    foreach (var s in sets) { run = s.Contains(id) ? run + 1 : 0; best = Math.Max(best, run); }
                    runs[best] = runs.GetValueOrDefault(best) + 1;
                }
            }
            Line($"accessory permanence {side}: longest run of consecutive blocks -> accessories {string.Join(" ", runs.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"))}");
        }
        foreach (var goal in goals)
        {
            int principalRotated = 0, principalSlots = 0;
            foreach (var r in complete.Where(r => Goal(r, goal)))
                for (var b = 1; b < SeqRunner.Blocks; b++)
                {
                    var previous = Ids(r.B.Blocks[b - 1], IsMain);
                    foreach (var h in r.B.Blocks[b].Holes.Where(h => IsMain(h) && h.Steered)) { principalSlots++; if (!previous.Contains(h.Selected!)) principalRotated++; }
                }
            Line($"{goal} B principal slots rotated away from the previous block={principalRotated}/{principalSlots}");
        }

        // ------------------------------------------------------------------------------------------------ C. concentration of accessories
        Line();
        Line("== C. Why accessories repeat (walk B; every repetition is assigned to the first cause that applies)");
        foreach (var goal in goals)
        {
            var reps = complete.Where(r => Goal(r, goal)).SelectMany(r => Repeats(r, r.B)).ToList();
            var eligibility = reps.Count(x => x.Hole.Eligible.Count == 1);
            var defaulted = reps.Count(x => x.Hole.Eligible.Count > 1 && !x.Hole.Steered);
            var tolerance = reps.Count(x => x.Hole.Eligible.Count > 1 && x.Hole.Steered && x.Result.Initial.Discouraged.Count > 0 && x.Hole.Eligible.Any(id => x.Result.Initial.Discouraged.Contains(id)));
            var hierarchy = reps.Count(x => x.Hole.Eligible.Count > 1 && x.Hole.Steered && x.Hole.BestTier == 1 && !(x.Result.Initial.Discouraged.Count > 0 && x.Hole.Eligible.Any(id => x.Result.Initial.Discouraged.Contains(id))));
            var choice = reps.Count(x => x.Hole.Eligible.Count > 1 && x.Hole.Steered && x.Hole.BestTier > 1 && !(x.Result.Initial.Discouraged.Count > 0 && x.Hole.Eligible.Any(id => x.Result.Initial.Discouraged.Contains(id))));
            Line($"{goal}: repetitions={reps.Count} | one eligible exercise={eligibility} ({Pct(eligibility, reps.Count)}) | single member of the best tier={hierarchy} ({Pct(hierarchy, reps.Count)}) | kept by choice inside a tier of several={choice} ({Pct(choice, reps.Count)}) | a discouraged exercise was eligible (history/tolerance)={tolerance} ({Pct(tolerance, reps.Count)}) | left to the generator (axis the rule cannot rank)={defaulted} ({Pct(defaulted, reps.Count)})");
            Line($"  by block: {string.Join(" ", reps.GroupBy(x => x.Block).OrderBy(g => g.Key).Select(g => $"b{g.Key}={g.Count()}"))}");
            Line($"  concentration by exercise (top 12): {string.Join(", ", reps.GroupBy(x => x.Hole.Selected!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(12).Select(g => $"{g.Key}={g.Count()}"))}");
            Line($"  concentration by primary group: {string.Join(", ", reps.Where(x => byId.ContainsKey(x.Hole.Selected!)).GroupBy(x => byId[x.Hole.Selected!].PrimaryMuscleGroups.Select(m => m.ToString()).OrderBy(m => m, StringComparer.Ordinal).FirstOrDefault() ?? "none").OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(8).Select(g => $"{g.Key}={g.Count()}"))}");
            Line($"  concentration by slot kind: {string.Join(", ", reps.GroupBy(x => x.Hole.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}"))}");
            Line($"  material of the scenario: {string.Join(", ", reps.GroupBy(x => MaterialOf(x.Result.Scenario)).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}={g.Count()}"))}");
        }
        foreach (var side in new[] { "A", "B" })
        {
            var transitions = new Dictionary<int, int>();
            foreach (var r in complete)
            {
                var walk = side == "A" ? r.A : r.B;
                foreach (var id in Ids(walk.Blocks[0], IsAccessory))
                {
                    var n = 0;
                    for (var b = 1; b < SeqRunner.Blocks; b++) if (Ids(walk.Blocks[b], IsAccessory).Contains(id) && Ids(walk.Blocks[b - 1], IsAccessory).Contains(id)) n++;
                    transitions[n] = transitions.GetValueOrDefault(n) + 1;
                }
            }
            Line($"stability {side}: accessories of block 1 by number of the 3 transitions in which they were kept {string.Join(" ", transitions.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"))} (0 = transient, 3 = accumulative)");
        }
        foreach (var goal in goals)
            foreach (var side in new[] { "A", "B" })
            {
                int n = 0, distinct = 0, families = 0, groups = 0;
                foreach (var r in complete.Where(r => Goal(r, goal))) { var (x, f, g) = Diversity(side == "A" ? r.A : r.B, d, byId); distinct += x; families += f; groups += g; n++; }
                Line($"diversity {goal} {side}: mean distinct exercises={Mean(distinct, n)} mean stimulus families (same or very close variants joined)={Mean(families, n)} mean muscle groups trained directly={Mean(groups, n)}");
            }

        // ------------------------------------------------------------------------------------------------ D. experimental alternatives
        Line();
        Line("== D. Hypotheses (NOT decisions): how the best tier might be widened for renewal. Strict = F5.7 as it is; the others never change an intrinsic classification and score nothing");
        var withVariants = complete.Where(r => r.Variants.Count > 0).ToList();
        Line($"scenarios with hypotheses={withVariants.Count}");
        foreach (var variant in new[] { RuleVariant.Strict, RuleVariant.RenewalAcrossAdjacentTiers, RuleVariant.RenewalByStimulusFamily })
        {
            int holes = 0, repeats = 0, applied = 0, noAlternative = 0, distinct = 0, families = 0, n = 0;
            var pairs = new Dictionary<StimulusRelation, int>();
            foreach (var r in withVariants)
            {
                var walk = variant == RuleVariant.Strict ? r.B : r.Variants[variant];
                holes += walk.Blocks.Skip(1).SelectMany(b => b.Holes.Where(IsAccessory)).Count();
                repeats += Repeats(r, walk).Count();
                applied += walk.Blocks.SelectMany(b => b.Holes).Count(h => h.Note == "hypothesis-applied");
                noAlternative += walk.Blocks.SelectMany(b => b.Holes).Count(h => h.Note == "hypothesis-no-alternative");
                var (x, f, _) = Diversity(walk, d, byId); distinct += x; families += f; n++;
                foreach (var kv in SessionPairs(walk, d)) pairs[kv.Key] = pairs.GetValueOrDefault(kv.Key) + kv.Value;
            }
            Line($"{variant}: accessory holes b2..b4={holes} repeating={repeats} ({Pct(repeats, holes)}) hypothesis-applied={applied} no-alternative-outside-the-tier={noAlternative} mean-distinct={Mean(distinct, n)} mean-families={Mean(families, n)} session pairs: {Tally(pairs)}");
        }
        Line("reading: a hypothesis that lowers repetition does so by taking an exercise from a lower tier of the rule's own classification; whether that is acceptable is a decision (D-27) and not a result.");

        // ------------------------------------------------------------------------------------------------ E. redundancy
        Line();
        Line("== E. Redundancy inside a session (catalog-stated data only)");
        foreach (var goal in goals)
            foreach (var side in new[] { "A", "B" })
            {
                var pairs = new Dictionary<StimulusRelation, int>();
                foreach (var r in complete.Where(r => Goal(r, goal))) foreach (var kv in SessionPairs(side == "A" ? r.A : r.B, d)) pairs[kv.Key] = pairs.GetValueOrDefault(kv.Key) + kv.Value;
                Line($"{goal} {side}: {Tally(pairs)}");
            }
        Line($"coverage: active-exercises={catalog.Count(i => i.IsActive)} with-contributions={catalog.Count(i => i.IsActive && i.MuscleContributions.Count > 0)} with-stated-functions={catalog.Count(i => i.IsActive && i.MuscleFunctions.Count > 0)} unreadable={string.Join("+", StimulusRedundancy.UnreadableDimensions)}; two exercises are never called equivalent for sharing a pattern, a name or a muscle group");

        // ------------------------------------------------------------------------------------------------ F. material
        Line();
        Line("== F. Material (INC-133): what an empty list, the token none and an explicit list each mean to the generator");
        Line("contract: [] = the person said nothing (no filter); [\"none\"] = the person has no material; a list = exactly those items; unknown/not evaluated has no representation and is the same as [] (no filter)");
        foreach (var family in new[] { "ref-unspecified-material", "material-none-explicit", "ref-bodyweight-token", "ref-grid" })
        {
            var rs = complete.Where(r => r.Scenario.Family == family).ToList();
            if (rs.Count == 0) continue;
            foreach (var side in new[] { "A", "B" })
            {
                int total = 0, needing = 0;
                foreach (var r in rs) foreach (var id in (side == "A" ? r.A : r.B).Blocks.SelectMany(b => b.Exercises).Distinct(StringComparer.Ordinal)) { total++; if (byId.TryGetValue(id, out var c) && c.RequiredEquipment.Count > 0) needing++; }
                Line($"{family} {side}: scenarios={rs.Count} distinct exercises that require material={needing}/{total} ({Pct(needing, total)})");
            }
        }
        var unspecified = complete.Where(r => r.Scenario.Family == "ref-unspecified-material").ToList();
        var none = complete.Where(r => r.Scenario.Family == "material-none-explicit").ToList();
        Line($"F5.8 scenarios affected by the mislabel: {unspecified.Count} of the 72 grid scenarios (the 94 of F5.8 include them) labelled none that were really unspecified; the corrected family has {none.Count} scenarios");
        foreach (var goal in goals)
        {
            double Diff(IEnumerable<SeqResult> rs, int block) { var x = rs.Where(r => Goal(r, goal)).ToList(); return x.Count == 0 ? double.NaN : x.Average(r => 1 - (double)r.A.Blocks[block].Set.Intersect(r.B.Blocks[block].Set).Count() / Math.Max(1, r.A.Blocks[block].Set.Union(r.B.Blocks[block].Set).Count())); }
            Line($"{goal} 1 - set similarity A~B: unspecified material b1={Diff(unspecified, 0).ToString("0.000", CultureInfo.InvariantCulture)} b4={Diff(unspecified, 3).ToString("0.000", CultureInfo.InvariantCulture)} | explicit none b1={Diff(none, 0).ToString("0.000", CultureInfo.InvariantCulture)} b4={Diff(none, 3).ToString("0.000", CultureInfo.InvariantCulture)}");
        }

        // ------------------------------------------------------------------------------------------------ G. history and tolerance
        Line();
        Line("== G. History and tolerance (synthetic profiles; no real person is described)");
        foreach (var r in complete.Where(r => r.Scenario.Family == "history" && r.Scenario.Seed == 1 && Goal(r, "Hypertrophy") || r.Scenario.Family == "history" && r.Scenario.Seed == 1 && Goal(r, "Strength")))
        {
            string Chosen(SeqWalk w) => string.Join("/", w.Blocks.SelectMany(b => b.Holes).Count(h => r.Initial.Discouraged.Contains(h.Selected ?? "")).ToString());
            var tolerant = r.B.Blocks.SelectMany(b => b.Holes).Count(h => h.Steered && h.Criterion == DecisiveCriterion.Tolerance);
            Line($"{r.Scenario.Name}: {r.Initial.Description}; discouraged chosen A={Chosen(r.A)} B={Chosen(r.B)}; B decisive tolerance={tolerant}; accessory repeats A={Repeats(r, r.A).Count()} B={Repeats(r, r.B).Count()}");
        }
        var declared = complete.Where(r => r.Scenario.Profile.PriorityLifts is { Count: > 0 }).ToList();
        int lead = 0, leadRef = 0, leadRefB = 0, leadDisc = 0, leadDiscB = 0;
        foreach (var r in declared)
            foreach (var (side, walk) in new[] { ("A", r.A), ("B", r.B) })
                foreach (var h in walk.Blocks.SelectMany(b => b.Holes).Where(h => h.Kind == GapKind.Main && h.Leads && h.Pattern is not null && r.Scenario.Profile.PriorityLifts!.Any(p => p.ToString() == h.Pattern)))
                {
                    var isRef = byId.TryGetValue(h.Selected!, out var c) && c.LiftSpecificity is not null;
                    var disc = r.Initial.Discouraged.Contains(h.Selected!);
                    if (side == "A") { lead++; if (isRef) leadRef++; if (disc) leadDisc++; } else { if (isRef) leadRefB++; if (disc) leadDiscB++; }
                }
        Line($"declared target lifts (scenarios={declared.Count}): leading slots on a declared family per walk={lead}; with a catalog-declared specific lift A={leadRef} B={leadRefB}; a discouraged exercise leading A={leadDisc} B={leadDiscB}");
        foreach (var r in complete.Where(r => r.Initial.Discouraged.Count > 0))
        {
            // tolerance stays a preference: a discouraged exercise is never absent from the eligible set, only ordered later
            foreach (var h in r.B.Blocks.SelectMany(b => b.Holes).Where(h => h.Steered)) if (r.Initial.Discouraged.Overlaps(h.Eligible) && h.Selected is null) Line("  VIOLATION: a hole with a discouraged candidate selected nothing");
        }
        Line($"scenarios with a discouraged set={complete.Count(r => r.Initial.Discouraged.Count > 0)}; holes with a discouraged exercise eligible={complete.Where(r => r.Initial.Discouraged.Count > 0).SelectMany(r => r.B.Blocks.SelectMany(b => b.Holes).Where(h => h.Steered && r.Initial.Discouraged.Overlaps(h.Eligible))).Count()}; of which B chose a discouraged one={complete.Where(r => r.Initial.Discouraged.Count > 0).SelectMany(r => r.B.Blocks.SelectMany(b => b.Holes).Where(h => h.Steered && r.Initial.Discouraged.Overlaps(h.Eligible) && r.Initial.Discouraged.Contains(h.Selected!))).Count()}");
        Line("horizon as built (INC-134): the plan service reads the last 40 workout logs and the tolerance step keeps those inside 84 days and the last 6 exposures per exercise; each limit is exercised alone and together in the tests");
        Line("limitation: every history here is built by the evaluation; none is evidence of what real people do, and adaptation, recent exposure and plain repetition cannot be told apart from it");

        // ------------------------------------------------------------------------------------------------ H. cases
        Line();
        Line("== H. Representative cases (chosen by a fixed rule, favourable and unfavourable alike)");
        var byRepeat = complete.Select(r => (r, Delta: Repeats(r, r.B).Count() - Repeats(r, r.A).Count())).OrderBy(x => x.Delta).ThenBy(x => x.r.Scenario.Name, StringComparer.Ordinal).ToList();
        foreach (var (label, picks) in new[] { ("B repeats fewer accessories than A", byRepeat.Take(3)), ("B repeats more accessories than A", byRepeat.AsEnumerable().Reverse().Take(3)) })
            foreach (var (r, delta) in picks)
                Line($"{label}: {r.Scenario.Name} delta={delta} A-repeats={Repeats(r, r.A).Count()} B-repeats={Repeats(r, r.B).Count()}");
        foreach (var r in complete.Where(r => r.Scenario.Name is "hypertrophy-intermediate-4d-gym-s1" or "strength-intermediate-4d-gym-s1").OrderBy(r => r.Scenario.Name, StringComparer.Ordinal))
            for (var b = 0; b < SeqRunner.Blocks; b++)
                Line($"  {r.Scenario.Name} b{b + 1}: A-only={string.Join(",", r.A.Blocks[b].Set.Except(r.B.Blocks[b].Set).Order(StringComparer.Ordinal).Take(8))} | B-only={string.Join(",", r.B.Blocks[b].Set.Except(r.A.Blocks[b].Set).Order(StringComparer.Ordinal).Take(8))}");

        // ------------------------------------------------------------------------------------------------ I. appendix
        Line();
        Line("== I. Full sequences (distinct sessions of each block, in order)");
        foreach (var r in results)
            foreach (var walk in new[] { r.A, r.B, r.RuleOnStateOfB }.Concat(r.Variants.OrderBy(v => v.Key).Select(v => v.Value)))
                foreach (var b in walk.Blocks)
                    Line($"{r.Scenario.Name} | {walk.Name} | b{b.Number} | {(b.Generated ? string.Join(" / ", b.Sessions.Select(s => string.Join(",", s)).Distinct(StringComparer.Ordinal)) : "not-generated")}");
        Line();
        Line("== J. Reproducibility");
        Line($"hash of the sequences section above is the hash of this report; run twice in independent processes it is identical");
        return text.ToString();
    }

    private static string MaterialOf(SeqScenario s) => s.EquipmentByBlock is not null ? "changing" : s.Profile.AvailableEquipment.Count == 0 ? "unspecified" : s.Profile.AvailableEquipment.Count == 1 ? "none-or-bodyweight" : s.Profile.AvailableEquipment.Count == 2 ? "dumbbells" : "gym";
}

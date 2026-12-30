using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.8: the evaluation of the F5.7 hierarchical rule on the REAL generator, in shadow. For every scenario the generator runs four chained blocks exactly as production
/// would (each block receives the previous block's exercises) with an observer that only records; the replay then asks what the candidate would have taken at each hole,
/// over the same eligible candidates and the same facts. Nothing here changes a generation: a test compares the generator's output with and without the observer.
/// </summary>
internal static class GeneratorReplayEvaluation
{
    public const int Blocks = 4;

    internal sealed class Recorder(string label) : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public SelectionRunContext? Context { get; } = new(label, null);
        public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
    }

    public sealed record Scenario(string Name, string Family, PlanProfile Profile, int Seed, IReadOnlySet<string> Discouraged);

    public sealed record BlockOutcome(int Number, bool Generated, IReadOnlyList<string> Exercises, IReadOnlyList<IReadOnlyList<string>> Sessions, ReplayResult? Replay);

    public sealed record ScenarioOutcome(Scenario Scenario, IReadOnlyList<BlockOutcome> Blocks);

    private static readonly string[] FullGym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    /// <summary>The standard grid of F5.4 (72) plus the families the F5.8 questions need: seeds, declared lifts, excluded exercises and a poorly tolerated set.</summary>
    public static IReadOnlyList<Scenario> Scenarios()
    {
        var list = ShadowGrid.Standard().Select(s => new Scenario(s.Name, "standard", s.Profile, s.Seed, new HashSet<string>(StringComparer.Ordinal))).ToList();
        var gymDays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        PlanProfile Base(TrainingGoal goal) => new(goal, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 12, gymDays, 75, FullGym, [], [], TrainingProgramSplit.UpperLower, true, 4);
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        {
            var g = goal.ToString().ToLowerInvariant();
            foreach (var seed in new[] { 3, 4, 5 })
                list.Add(new Scenario($"{g}-intermediate-4d-gym-s{seed}", "extra-seed", Base(goal), seed, new HashSet<string>(StringComparer.Ordinal)));
            foreach (var seed in new[] { 1, 2 })
            {
                list.Add(new Scenario($"{g}-bodyweight-only-s{seed}", "bodyweight-only", Base(goal) with { AvailableEquipment = ["mat"] }, seed, new HashSet<string>(StringComparer.Ordinal)));
                list.Add(new Scenario($"{g}-exclusions-s{seed}", "excluded-exercises", Base(goal) with { ExcludedExerciseIds = ["bench-press", "barbell-row", "leg-press"] }, seed, new HashSet<string>(StringComparer.Ordinal)));
                list.Add(new Scenario($"{g}-tolerance-s{seed}", "tolerance", Base(goal), seed, new HashSet<string>(["squat", "incline-db-press", "cable-curl", "lat-pulldown"], StringComparer.Ordinal)));
            }
        }
        foreach (var seed in new[] { 1, 2, 3 })
            list.Add(new Scenario($"strength-declared-lifts-s{seed}", "declared-lifts",
                Base(TrainingGoal.Strength) with { PriorityLifts = [TrainingMovementPattern.Squat, TrainingMovementPattern.HorizontalPush] }, seed, new HashSet<string>(StringComparer.Ordinal)));
        list.Add(new Scenario("strength-declared-lifts-tolerance-s1", "declared-lifts-tolerance",
            Base(TrainingGoal.Strength) with { PriorityLifts = [TrainingMovementPattern.Squat, TrainingMovementPattern.HorizontalPush] }, 1, new HashSet<string>(["squat", "bench-press"], StringComparer.Ordinal)));
        return list;
    }

    public static ScenarioOutcome Run(Scenario scenario, PriorityCandidateSet set, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        var candidates = scenario.Discouraged.Count == 0 ? catalog.ToList() : ExerciseTolerance.Deprioritise(catalog.ToList(), scenario.Discouraged).ToList();
        var blocks = new List<BlockOutcome>();
        IReadOnlyList<string>? previous = null;
        var chain = new HashSet<string>(StringComparer.Ordinal);
        for (var number = 1; number <= Blocks; number++)
        {
            var slot = new MesocycleSlot(number, number, "accumulation", 1 + 4 * (number - 1), 4);
            var recorder = new Recorder($"{scenario.Name}/b{number}");
            var generation = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, slot, candidates, previousBlockExerciseIds: previous, observer: recorder, rulesBeforeSpecificity: true);
            if (!generation.Succeeded) { blocks.Add(new BlockOutcome(number, false, [], [], null)); break; }
            var sessions = generation.Sessions.Select(s => (IReadOnlyList<string>)PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId).ToArray()).ToArray();
            var exercises = sessions.SelectMany(s => s).ToArray();
            var inputs = new ReplayInputs(scenario.Profile.Goal.ToString(), scenario.Profile.Experience.ToString(), string.Join("+", scenario.Profile.AvailableEquipment.Order(StringComparer.Ordinal)), scenario.Seed,
                $"{scenario.Name}/b{number}", (previous ?? []).ToHashSet(StringComparer.Ordinal), chain.ToHashSet(StringComparer.Ordinal), scenario.Discouraged);
            var replay = GeneratorReplay.Replay(recorder.Events, inputs, set, candidates);
            blocks.Add(new BlockOutcome(number, true, exercises, sessions, replay));
            chain = replay.Gaps.Select(g => g.Compared ? g.ChainCandidate ?? g.Candidate! : g.Legacy).Where(id => id is not null).Select(id => id!).ToHashSet(StringComparer.Ordinal);
            if (chain.Count == 0) chain = exercises.ToHashSet(StringComparer.Ordinal);
            previous = exercises.Distinct(StringComparer.Ordinal).ToArray();
        }
        return new ScenarioOutcome(scenario, blocks);
    }

    // ---------------------------------------------------------------------------------------------------------------------------------- report

    public static string Report(IReadOnlyList<ScenarioOutcome> outcomes, PriorityCandidateSet set, IReadOnlyList<ExerciseCatalogItem> catalog)
    {
        var text = new StringBuilder();
        void Line(string value = "") => text.Append(value).Append('\n');
        string Pct(int part, int whole) => whole == 0 ? "n/a" : (100m * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";
        var all = outcomes.SelectMany(o => o.Blocks.Where(b => b.Replay is not null).Select(b => (o.Scenario, Block: b))).ToList();
        var holes = all.SelectMany(x => x.Block.Replay!.Gaps.Select(g => (x.Scenario, x.Block, Gap: g))).ToList();

        Line($"f5.8 shadow evaluation | engine={Trazo.Application.EngineConfig.EngineConfigManifest.LegacyEngineVersion} candidate-set={PriorityCandidateSet.SetId} rule=f5.7-candidate-1 evidence={GeneratorReplay.Evidence}");
        Line("note: an empty equipment list means the generator applies NO equipment filter; the F5.4 grid labels it \"none\" and it is reported here as unspecified(no-filter). Material really restricted to bodyweight is the family bodyweight-only.");
        Line($"scenarios={outcomes.Count} blocks-generated={all.Count} blocks-failed={outcomes.Sum(o => o.Blocks.Count(b => !b.Generated))} holes={holes.Count}");
        foreach (var family in outcomes.GroupBy(o => o.Scenario.Family).OrderBy(g => g.Key, StringComparer.Ordinal))
            Line($"family {family.Key}: scenarios={family.Count()} goals={string.Join("+", family.Select(o => o.Scenario.Profile.Goal).Distinct().OrderBy(x => x).Select(x => x.ToString()))}");

        Line();
        Line("== A. Selection comparison (same eligible candidates, same facts)");
        var compared = holes.Where(h => h.Gap.Compared).ToList();
        Line($"holes-compared={compared.Count} not-comparable={holes.Count - compared.Count} unresolved={all.Sum(x => x.Block.Replay!.UnresolvedGaps)} incomplete-traces={all.Count(x => !x.Block.Replay!.TraceComplete)}");
        foreach (var reason in holes.Where(h => !h.Gap.Compared).GroupBy(h => h.Gap.Reason.Split(':')[0]).OrderBy(g => g.Key, StringComparer.Ordinal))
            Line($"  not-comparable {reason.Key}={reason.Count()}");
        foreach (var goal in new[] { "Hypertrophy", "Strength" })
        {
            var g = compared.Where(h => h.Scenario.Profile.Goal.ToString() == goal).ToList();
            Line($"goal {goal}: compared={g.Count} identical={g.Count(h => !h.Gap.Differs)} different={g.Count(h => h.Gap.Differs)} ({Pct(g.Count(h => h.Gap.Differs), g.Count)}) provisional-decisions={g.Count(h => h.Gap.Provisional)}");
            foreach (var kind in g.GroupBy(h => h.Gap.Kind).OrderBy(k => k.Key))
                Line($"  kind {kind.Key}: compared={kind.Count()} different={kind.Count(h => h.Gap.Differs)} ({Pct(kind.Count(h => h.Gap.Differs), kind.Count())})");
            foreach (var pattern in g.GroupBy(h => h.Gap.Pattern ?? "(accessory)").OrderBy(k => k.Key, StringComparer.Ordinal))
                Line($"  pattern {pattern.Key}: compared={pattern.Count()} different={pattern.Count(h => h.Gap.Differs)}");
            foreach (var crit in g.Where(h => h.Gap.Differs).GroupBy(h => h.Gap.CandidateCriterion).OrderBy(k => k.Key.ToString(), StringComparer.Ordinal))
                Line($"  differs decided-by-candidate {crit.Key}={crit.Count()}");
            foreach (var crit in g.Where(h => h.Gap.Differs).GroupBy(h => h.Gap.LegacyCriterion).OrderBy(k => k.Key.ToString(), StringComparer.Ordinal))
                Line($"  differs declared-by-legacy {crit.Key}={crit.Count()}");
            var size = g.Select(h => h.Gap.Eligible.Count).OrderBy(x => x).ToList();
            if (size.Count > 0) Line($"  eligible-set size: min={size[0]} median={size[size.Count / 2]} max={size[^1]} single={Pct(size.Count(x => x == 1), size.Count)}");
            var equivalence = g.Select(h => h.Gap.EquivalenceSet.Count).OrderBy(x => x).ToList();
            if (equivalence.Count > 0) Line($"  equivalence-set size: median={equivalence[equivalence.Count / 2]} single={Pct(equivalence.Count(x => x == 1), equivalence.Count)}");
        }
        foreach (var equipment in compared.GroupBy(h => h.Scenario.Profile.AvailableEquipment.Count == 0 ? "unspecified(no-filter)" : h.Scenario.Profile.AvailableEquipment.Count > 2 ? "gym" : h.Scenario.Profile.AvailableEquipment.Count == 2 ? "dumbbells" : "bodyweight-only").OrderBy(k => k.Key, StringComparer.Ordinal))
            Line($"material {equipment.Key}: compared={equipment.Count()} different={equipment.Count(h => h.Gap.Differs)} ({Pct(equipment.Count(h => h.Gap.Differs), equipment.Count())}) median-eligible={equipment.Select(h => h.Gap.Eligible.Count).OrderBy(x => x).ElementAt(equipment.Count() / 2)}");
        foreach (var level in compared.GroupBy(h => h.Scenario.Profile.Experience).OrderBy(k => k.Key))
            Line($"level {level.Key}: compared={level.Count()} different={level.Count(h => h.Gap.Differs)} ({Pct(level.Count(h => h.Gap.Differs), level.Count())})");

        // Role / tier changes
        Line("tier of the selected exercise under the F5.7 classification (legacy -> candidate), differing holes only:");
        foreach (var row in compared.Where(h => h.Gap.Differs).GroupBy(h => $"{Tier(set, h.Gap.Axis, h.Gap.Legacy!)} -> {Tier(set, h.Gap.Axis, h.Gap.Candidate!)}").OrderBy(k => k.Key, StringComparer.Ordinal))
            Line($"  {row.Key}={row.Count()}");

        // comparator report
        foreach (var goal in new[] { "Hypertrophy", "Strength" })
        {
            var run = GeneratorReplay.Compare("f5.8-" + goal, compared.Where(h => h.Scenario.Profile.Goal.ToString() == goal).Select(h => h.Gap));
            var s = run.Comparison.Summary;
            Line($"comparator {goal}: valid={run.Valid} gaps={s.Gaps} changed={s.Changed} unexplained={s.Unexplained} technical-errors={s.ByKind.GetValueOrDefault(DifferenceKind.TechnicalError)} hash={run.Hash()[..16]}");
        }
        Line("examples (every k-th difference, plus every tolerance move and every provisional decision up to 8 each):");
        var differing = compared.Where(h => h.Gap.Differs).ToList();
        var stride = Math.Max(1, differing.Count / 12);
        foreach (var h in differing.Where((_, i) => i % stride == 0).Take(12)) Line("  " + Example(h.Scenario.Name, h.Block.Number, h.Gap));
        foreach (var h in differing.Where(h => h.Gap.CandidateCriterion == DecisiveCriterion.Tolerance).Take(8)) Line("  [tolerance] " + Example(h.Scenario.Name, h.Block.Number, h.Gap));
        foreach (var h in differing.Where(h => h.Gap.Provisional).Take(8)) Line("  [provisional] " + Example(h.Scenario.Name, h.Block.Number, h.Gap));

        Line();
        Line("== B. Continuity and renewal between blocks (blocks 2..4; the candidate side is a counterfactual chain of its own selections)");
        foreach (var goal in new[] { "Hypertrophy", "Strength" })
        foreach (var category in new[] { ReplayKind.Main, ReplayKind.Accessory })
        {
            int legacyKept = 0, legacyTotal = 0, candidateKept = 0, candidateTotal = 0, rotationUnneeded = 0, rotationUnneededLegacy = 0, mainSlots = 0;
            foreach (var outcome in outcomes.Where(o => o.Scenario.Profile.Goal.ToString() == goal))
                for (var b = 1; b < outcome.Blocks.Count; b++)
                {
                    if (outcome.Blocks[b].Replay is null || outcome.Blocks[b - 1].Replay is null) continue;
                    var previousLegacy = Selected(outcome.Blocks[b - 1].Replay!, category, legacy: true);
                    var previousCandidate = Selected(outcome.Blocks[b - 1].Replay!, category, legacy: false);
                    foreach (var h in outcome.Blocks[b].Replay!.Gaps.Where(h => h.Compared && h.Kind == category))
                    {
                        legacyTotal++; candidateTotal++;
                        if (previousLegacy.Contains(h.Legacy!)) legacyKept++;
                        var chain = h.ChainCandidate ?? h.Candidate!;
                        if (previousCandidate.Contains(chain)) candidateKept++;
                        if (category == ReplayKind.Main)
                        {
                            mainSlots++;
                            // a principal slot that changed although the previous exercise is still in the best tier under the F5.7 classification
                            if (!previousLegacy.Contains(h.Legacy!) && previousLegacy.Any(p => h.EquivalenceSet.Contains(p))) rotationUnneededLegacy++;
                            if (!previousCandidate.Contains(chain) && previousCandidate.Any(p => h.EquivalenceSet.Contains(p))) rotationUnneeded++;
                        }
                    }
                }
            Line($"{goal} {category}: legacy-kept={legacyKept}/{legacyTotal} ({Pct(legacyKept, legacyTotal)}) candidate-kept={candidateKept}/{candidateTotal} ({Pct(candidateKept, candidateTotal)})"
                + (category == ReplayKind.Main ? $" principal-rotated-though-previous-in-best-tier legacy={rotationUnneededLegacy} candidate={rotationUnneeded} of {mainSlots}" : ""));
        }
        // Per pattern for principal slots
        foreach (var goal in new[] { "Hypertrophy", "Strength" })
        {
            foreach (var pattern in holes.Where(h => h.Gap.Compared && h.Gap.Kind == ReplayKind.Main && h.Scenario.Profile.Goal.ToString() == goal && h.Block.Number > 1).Select(h => h.Gap.Pattern ?? "").Distinct().OrderBy(p => p, StringComparer.Ordinal))
            {
                var slice = holes.Where(h => h.Gap.Compared && h.Gap.Kind == ReplayKind.Main && h.Scenario.Profile.Goal.ToString() == goal && h.Block.Number > 1 && h.Gap.Pattern == pattern).ToList();
                Line($"  {goal} principal pattern {pattern}: holes={slice.Count} legacy-continuity-decisive={slice.Count(h => h.Gap.LegacyCriterion == DecisiveCriterion.Continuity)} candidate-continuity-decisive={slice.Count(h => h.Gap.CandidateCriterion == DecisiveCriterion.Continuity)}");
            }
        }
        // Accessory permanence
        foreach (var side in new[] { "legacy", "candidate" })
        {
            var runs = new Dictionary<int, int>();
            var sustainedWithAlternatives = 0;
            foreach (var outcome in outcomes)
            {
                var lines = outcome.Blocks.Where(b => b.Replay is not null).Select(b => b.Replay!.Gaps.Where(g => g.Compared && g.Kind == ReplayKind.Accessory)
                    .Select(g => side == "legacy" ? g.Legacy! : g.ChainCandidate ?? g.Candidate!).ToHashSet(StringComparer.Ordinal)).ToList();
                foreach (var id in lines.SelectMany(l => l).Distinct(StringComparer.Ordinal))
                {
                    int best = 0, run = 0;
                    foreach (var l in lines) { run = l.Contains(id) ? run + 1 : 0; best = Math.Max(best, run); }
                    runs[best] = runs.GetValueOrDefault(best) + 1;
                    if (best >= Blocks && lines.Count == Blocks) sustainedWithAlternatives++;
                }
            }
            Line($"accessory permanence {side}: longest-run-in-blocks distribution {string.Join(" ", runs.OrderBy(r => r.Key).Select(r => $"{r.Key}:{r.Value}"))}; present-in-all-{Blocks}-blocks={sustainedWithAlternatives}");
        }
        // Why accessories repeat: the intrinsic tier decides before renewal can, so a best tier with one member cannot rotate whatever the renewal preference says.
        {
            var accessories = holes.Where(h => h.Gap.Compared && h.Gap.Kind == ReplayKind.Accessory && h.Block.Number > 1).ToList();
            var keptHoles = accessories.Where(h => Selected(outcomes.First(o => o.Scenario.Name == h.Scenario.Name).Blocks[h.Block.Number - 2].Replay!, ReplayKind.Accessory, legacy: false).Contains(h.Gap.ChainCandidate ?? h.Gap.Candidate!)).ToList();
            Line($"accessory holes in blocks 2..{Blocks}: {accessories.Count}; candidate-chain repeated an exercise of the previous block in {keptHoles.Count} ({Pct(keptHoles.Count, accessories.Count)})");
            Line($"  of those repetitions: best-tier-set-of-one (forced by the intrinsic tier)={keptHoles.Count(h => h.Gap.EquivalenceSet.Count == 1)}, with alternatives of equal tier (kept by choice)={keptHoles.Count(h => h.Gap.EquivalenceSet.Count >= 2)}, of which eligible>=3 and set-of-one={keptHoles.Count(h => h.Gap.EquivalenceSet.Count == 1 && h.Gap.Eligible.Count >= 3)}");
            var sets = accessories.Select(h => h.Gap.EquivalenceSet.Count).OrderBy(x => x).ToList();
            if (sets.Count > 0) Line($"  accessory best-tier-set size: single={Pct(sets.Count(x => x == 1), sets.Count)} median={sets[sets.Count / 2]} max={sets[^1]}");
            Line("categories (measured proxies, no verdict): principal continuity = principal slots whose exercise was in the previous block; sustained accessory repetition = present in all blocks; useful renewal and unnecessary rotation cannot be judged from selections alone and are reported only where the F5.7 classification can say the previous exercise was still in the best tier.");
            Line("changes caused by material or availability: none can arise between the two sides, because both receive the generator's own eligible set; the share of holes with a single eligible exercise is given in section A.");
        }
        // Seeds
        foreach (var goal in new[] { "Hypertrophy", "Strength" })
            foreach (var seed in outcomes.Where(o => o.Scenario.Family is "standard" or "extra-seed" && o.Scenario.Profile.Goal.ToString() == goal).Select(o => o.Scenario.Seed).Distinct().OrderBy(s => s))
            {
                var h = holes.Where(x => x.Gap.Compared && x.Scenario.Seed == seed && x.Scenario.Profile.Goal.ToString() == goal && x.Scenario.Family is "standard" or "extra-seed").ToList();
                Line($"seed {seed} {goal}: compared={h.Count} different={h.Count(x => x.Gap.Differs)} ({Pct(h.Count(x => x.Gap.Differs), h.Count)}) tie-break-decisive={h.Count(x => x.Gap.CandidateCriterion == DecisiveCriterion.TieBreak)}");
            }
        Line("limitation: no threshold of acceptance is applied: more continuity is not better and more renewal is not better; the numbers describe both extremes.");

        Line();
        Line("== C. Redundancy between exercises of the same session (catalog-stated data only)");
        var descriptors = catalog.ToDictionary(i => i.Id, StimulusDescriptor.Of, StringComparer.Ordinal);
        foreach (var goal in new[] { "Hypertrophy", "Strength" })
            foreach (var side in new[] { "legacy", "candidate-chain" })
            {
                var tally = new Dictionary<StimulusRelation, int>();
                var pairs = 0;
                foreach (var outcome in outcomes.Where(o => o.Scenario.Profile.Goal.ToString() == goal))
                    foreach (var block in outcome.Blocks.Where(b => b.Replay is not null))
                        foreach (var session in block.Replay!.Gaps.Where(g => g.Compared || g.Legacy is not null).GroupBy(g => g.Gap.Session))
                        {
                            var ids = session.Select(g => side == "legacy" || !g.Compared ? g.Legacy! : g.ChainCandidate ?? g.Candidate!).Where(descriptors.ContainsKey).ToArray();
                            for (var i = 0; i < ids.Length; i++)
                                for (var j = i + 1; j < ids.Length; j++)
                                {
                                    var judgement = StimulusRedundancy.Judge(descriptors[ids[i]], descriptors[ids[j]]);
                                    tally[judgement.Relation] = tally.GetValueOrDefault(judgement.Relation) + 1;
                                    pairs++;
                                }
                        }
                Line($"{goal} {side}: pairs={pairs} {string.Join(" ", tally.OrderBy(t => t.Key).Select(t => $"{t.Key}={t.Value}"))}");
            }
        Line("note: SameExercise pairs on the candidate-chain side are an artefact of the replay, not evidence about the rule: the generator never repeats an exercise inside a session, but the replay does not update eligibility from the candidate's own earlier choices.");
        var withContributions = catalog.Count(i => i.IsActive && i.MuscleContributions.Count > 0);
        var withFunctions = catalog.Count(i => i.IsActive && i.MuscleFunctions.Count > 0);
        Line($"data coverage: active-exercises={catalog.Count(i => i.IsActive)} with-contributions={withContributions} with-stated-functions={withFunctions} unreadable-dimensions={string.Join("+", StimulusRedundancy.UnreadableDimensions)}");
        // Substitutions: how related are the two selections at a differing hole
        foreach (var goal in new[] { "Hypertrophy", "Strength" })
        {
            var tally = new Dictionary<StimulusRelation, int>();
            foreach (var h in compared.Where(h => h.Gap.Differs && h.Scenario.Profile.Goal.ToString() == goal && descriptors.ContainsKey(h.Gap.Legacy!) && descriptors.ContainsKey(h.Gap.Candidate!)))
            {
                var r = StimulusRedundancy.Judge(descriptors[h.Gap.Legacy!], descriptors[h.Gap.Candidate!]).Relation;
                tally[r] = tally.GetValueOrDefault(r) + 1;
            }
            Line($"{goal} relation between the two selections at a differing hole: {string.Join(" ", tally.OrderBy(t => t.Key).Select(t => $"{t.Key}={t.Value}"))}");
        }

        Line();
        Line("== D. History and tolerance");
        Line($"tolerance as built today: memory-days={ExerciseTolerance.MemoryDays} recent-exposures={ExerciseTolerance.RecentExposures} complaints-needed={ExerciseTolerance.ComplaintsNeeded} priority-penalty={ExerciseTolerance.PriorityPenalty}; the plan service reads the last 40 workout logs and then keeps those inside the memory window; only reported discomfort or pain counts, never repetition or adaptation");
        foreach (var family in new[] { "tolerance", "declared-lifts-tolerance" })
        {
            var h = holes.Where(x => x.Scenario.Family == family && x.Gap.Compared).ToList();
            if (h.Count == 0) continue;
            var discouragedEligible = h.Count(x => x.Gap.Eligible.Any(id => x.Scenario.Discouraged.Contains(id)));
            Line($"{family}: compared={h.Count} holes-with-a-discouraged-eligible={discouragedEligible} legacy-took-discouraged={h.Count(x => x.Scenario.Discouraged.Contains(x.Gap.Legacy!))} candidate-took-discouraged={h.Count(x => x.Scenario.Discouraged.Contains(x.Gap.Candidate!))} candidate-decisive-tolerance={h.Count(x => x.Gap.CandidateCriterion == DecisiveCriterion.Tolerance)} candidate-moved-tier-for-tolerance={h.Count(x => x.Gap.CandidateCriterion == DecisiveCriterion.Tolerance && x.Gap.ToleranceMovedTier)}");
        }
        var liftHoles = holes.Where(x => x.Gap.Compared && x.Gap.Axis is not null && x.Gap.Axis.StartsWith("lift:", StringComparison.Ordinal) && x.Scenario.Family is "declared-lifts-tolerance").ToList();
        Line($"declared target lifts under tolerance: lift-holes={liftHoles.Count} where-a-discouraged-exercise-was-the-candidate's-choice={liftHoles.Count(x => x.Scenario.Discouraged.Contains(x.Gap.Candidate!))} where-the-candidate-avoided-a-discouraged-legacy-choice={liftHoles.Count(x => x.Scenario.Discouraged.Contains(x.Gap.Legacy!) && !x.Scenario.Discouraged.Contains(x.Gap.Candidate!))}");
        Line($"history coverage: block 1 has no previous block (continuity not decisive: {holes.Count(x => x.Block.Number == 1 && x.Gap.Compared && x.Gap.CandidateCriterion == DecisiveCriterion.Continuity)} holes); blocks 2..{Blocks} receive the previous block's exercises as the generator does");
        Line("limitation: history here is synthetic (four chained blocks and a fixed poorly-tolerated set); no real user history was read, so adaptation, recent exposure and plain repetition cannot be told apart.");
        Line();
        Line("== Open incidences, as bounded by this run");
        var legCurl = compared.Where(h => h.Gap.Eligible.Contains("leg-curl")).ToList();
        Line($"INC-130 leg-curl: holes-with-leg-curl-eligible={legCurl.Count} legacy-chose-leg-curl={legCurl.Count(h => h.Gap.Legacy == "leg-curl")} candidate-chose-leg-curl={legCurl.Count(h => h.Gap.Candidate == "leg-curl")} candidate-chose-seated-leg-curl={compared.Count(h => h.Gap.Candidate == "seated-leg-curl")}; tiers are kept apart (no equivalence between lying and seated is assumed): leg-curl={Tier(set, "group:Hamstrings", "leg-curl")} seated-leg-curl={Tier(set, "group:Hamstrings", "seated-leg-curl")}");
        Line($"INC-131 deltoid portions: holes-on-the-Deltoids-axis={compared.Count(h => h.Gap.Axis == "group:Deltoids")}; the candidate ranks the group, never a portion, and this run does not change that");
        Line("INC-132: the accessory continuity above is the effect to decide on; this run measures it and sets no threshold");
        Line();
        Line("== E. Reproducibility");
        Line($"scenario-order-hash={Sha(string.Join("|", outcomes.Select(o => o.Scenario.Name)))} hole-order-hash={Sha(string.Join("|", holes.Select(h => h.Gap.Gap.Key + ">" + h.Gap.Legacy + ">" + h.Gap.Candidate)))}");
        return text.ToString();
    }

    private static string Sha(string value) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..16].ToLowerInvariant();

    private static HashSet<string> Selected(ReplayResult replay, ReplayKind category, bool legacy) =>
        replay.Gaps.Where(g => g.Compared && g.Kind == category).Select(g => legacy ? g.Legacy! : g.ChainCandidate ?? g.Candidate!).ToHashSet(StringComparer.Ordinal);

    private static string Tier(PriorityCandidateSet set, string? axis, string id)
    {
        if (axis is null) return "?";
        var key = axis[(axis.IndexOf(':') + 1)..];
        return axis.StartsWith("group:", StringComparison.Ordinal) ? (set.HypertrophyOf(id, key)?.Tier.ToString() ?? "NoCell") : set.RoleOf(id, key).ToString();
    }

    private static string Example(string scenario, int block, ReplayGap g) =>
        $"{scenario} b{block} s{g.Gap.Session} {g.Kind} {g.Axis}: legacy={g.Legacy} ({g.LegacyCriterion}) -> candidate={g.Candidate} ({g.CandidateCriterion}); eligible={g.Eligible.Count}, best-tier-set={g.EquivalenceSet.Count}";
}

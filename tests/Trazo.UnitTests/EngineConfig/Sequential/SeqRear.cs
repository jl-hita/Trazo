using System.Text;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>
/// F5.12: why some plans lose all direct rear-deltoid work from one block to the next. Rebuilds the grid of <c>BlockVarietyTests</c> (108 pairs of consecutive blocks of the real
/// generator) with and without the pullover selectable (in a test copy), and for every pair that loses the work, prints what the generator did in the slots that could have carried it.
/// </summary>
internal sealed class CollectingObserver : ISelectionObserver
{
    public List<SelectionEvent> Events { get; } = [];
    public void Observe(SelectionEvent e) => Events.Add(e);
}

internal sealed record RearCase(string Key, bool Lost, string Detail, IReadOnlyList<string> Block1, IReadOnlyList<string> Block2, IReadOnlyDictionary<string, (int Direct, int Partial)> Functions2);

internal static class RearDiagnosis
{
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday];
    public static readonly string[] Home = ["dumbbell", "bench", "pull-up-bar", "resistance-band"];

    public static int RearDirect(MesocycleGeneration g) =>
        g.Quality!.FunctionCoverage!.Single(c => c.WeekNumber == 3).Coverage.Functions.Where(f => f.Function == TrainingMuscleFunction.PosteriorDeltoid).Sum(f => f.DirectSets);

    public static IReadOnlyList<RearCase> Cases(IReadOnlyCollection<TrainingExerciseCandidate> catalog, IReadOnlyDictionary<string, StimulusDescriptor> descriptors, bool detail,
        int mode = 0)
    {
        var cases = new List<RearCase>();
        foreach (var (material, tokens) in new[] { ("gym", Array.Empty<string>()), ("home", Home) })
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength, TrainingGoal.GeneralFitness })
        foreach (var level in Enum.GetValues<TrainingExperience>())
        foreach (var days in new[] { 3, 4, 5 })
        foreach (var seed in new[] { 3, 11, 29 })
        {
            var key = $"{material}|{goal}|{level}|{days}|{seed}";
            var profile = new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, Week.Take(days).ToList(), 60, tokens, [], [],
                TrainingProgramSplit.Automatic, true, 4, PlanSchedulingMode.Calendar, 0, null, TrainingReadiness.Regular, 0);
            var o1 = new CollectingObserver(); var o2 = new CollectingObserver();
            var first = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), catalog, observer: detail ? o1 : null, keepsDirectRearWork: mode >= 1);
            if (!first.Succeeded) continue;
            var previous = first.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId)).Distinct().ToArray();
            var second = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(2, 1, "accumulation", 5, 4), catalog, previous, continuesPreviousBlock: true, observer: detail ? o2 : null, keepsDirectRearWork: mode >= 1);
            if (!second.Succeeded) continue;
            var lost = RearDirect(first) > 0 && RearDirect(second) == 0;
            var sb = new StringBuilder();
            if (detail && lost)
            {
                string Sessions(MesocycleGeneration g, int w) => string.Join(" | ", g.Sessions.Where(s => s.WeekNumber == w).Select(s => string.Join(",", PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId))));
                bool Rear(string id) => descriptors.TryGetValue(id, out var d) && d.Functions.TryGetValue("PosteriorDeltoid", out var v) && v == "Direct";
                sb.AppendLine($"  block 1, week 3: {Sessions(first, 3)}");
                sb.AppendLine($"  block 2, week 7: {Sessions(second, 7)}");
                sb.AppendLine($"  direct rear work: block 1 = {RearDirect(first)} sets, block 2 = {RearDirect(second)} sets");
                foreach (var (name, obs) in new[] { ("block 1", o1), ("block 2", o2) })
                {
                    var final = obs.Events.OfType<ResultReturned>().LastOrDefault()?.Attempt ?? obs.Events.Max(e => e.Attempt);
                    sb.AppendLine($"  {name}: {obs.Events.Count} events, attempt {final}, slot kinds seen: {string.Join(",", obs.Events.OfType<AccessoryRanked>().Select(r => r.SlotKind + "@" + r.Attempt).Distinct())}");
                    var ranked = obs.Events.OfType<AccessoryRanked>().Where(r => r.Attempt == final).ToList();
                    var chosenList = obs.Events.OfType<AccessoryChosen>().Where(c => c.Attempt == final).ToList();
                    for (var i = 0; i < ranked.Count; i++)
                    {
                        var r = ranked[i];
                        var chosen = i < chosenList.Count ? chosenList[i].ExerciseId : null;
                        var rearInList = r.Candidates.Select((c, k) => (c.ExerciseId, k)).Where(t => Rear(t.ExerciseId)).Select(t => $"{t.ExerciseId}@{t.k + 1}").ToList();
                        if (!(r.SlotKind is "Rear" or "Lateral") && !(chosen is not null && (Rear(chosen) || chosen.Contains("raise") || chosen.Contains("y-raise")))) continue;
                        sb.AppendLine($"  {name}, session {r.Session}, {r.SlotKind} slot #{i + 1}: top [{string.Join(", ", r.Candidates.Take(5).Select(c => c.ExerciseId + (Rear(c.ExerciseId) ? "*" : "")))}] of {r.Candidates.Count}; rear-direct candidates: {(rearInList.Count == 0 ? "none" : string.Join(" ", rearInList))}; chosen={chosen ?? "-"}");
                    }
                    foreach (var c in obs.Events.OfType<AccessoryChosen>().Where(c => c.Attempt == final && c.SlotKind is "Rear" && c.ExerciseId is null))
                        sb.AppendLine($"  {name}, session {c.Session}, Rear slot: nothing chosen (ranked {c.RankedCount})");
                }
            }
            IReadOnlyList<string> Ids(MesocycleGeneration g) => g.Sessions.SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson).Select(e => e.ExerciseId)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            var fn2 = second.Quality!.FunctionCoverage!.Single(c => c.WeekNumber == 3).Coverage.Functions.ToDictionary(f => f.Function.ToString(), f => (f.DirectSets, f.PartialSets));
            cases.Add(new RearCase(key, lost, sb.ToString(), Ids(first), Ids(second), fn2));
        }
        return cases;
    }
}

public sealed class RearDiagnosisTests
{
    [Fact]
    public void TheRearDeltoidLossesAreReconstructedAndWritten()
    {
        var original = AuthorizedAdditions.Build("O", false, true);
        var withPullover = AuthorizedAdditions.Build("P", true, true);
        var o = RearDiagnosis.Cases(original.Candidates, original.Descriptors, true);
        var p = RearDiagnosis.Cases(withPullover.Candidates, withPullover.Descriptors, true);
        var sb = new StringBuilder();
        sb.AppendLine($"Pairs {o.Count}; lost with the original catalog: {o.Count(c => c.Lost)}; lost with the pullover selectable: {p.Count(c => c.Lost)}");
        sb.AppendLine().AppendLine("== Original catalog (the pairs counted by the ceiling)");
        foreach (var c in o.Where(c => c.Lost)) { sb.AppendLine(c.Key); sb.Append(c.Detail); }
        sb.AppendLine().AppendLine("== Additional pairs with the pullover selectable");
        var originalLost = o.Where(c => c.Lost).Select(c => c.Key).ToHashSet();
        foreach (var c in p.Where(c => c.Lost && !originalLost.Contains(c.Key))) { sb.AppendLine(c.Key); sb.Append(c.Detail); }
        sb.AppendLine().AppendLine("== Pairs lost with the original catalog that are not lost with the pullover");
        var pLost = p.Where(c => c.Lost).Select(c => c.Key).ToHashSet();
        foreach (var k in originalLost.Where(k => !pLost.Contains(k))) sb.AppendLine(k);
        var dir = Environment.GetEnvironmentVariable("TRAZO_F512_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "diagnostico-trasero.txt"), sb.ToString()); }
        var s1 = RearDiagnosis.Cases(original.Candidates, original.Descriptors, false, 1);
        var ps = RearDiagnosis.Cases(withPullover.Candidates, withPullover.Descriptors, false, 1);
        foreach (var c in s1.Where(c => c.Lost)) sb.AppendLine("  remaining (original): " + c.Key);
        foreach (var c in ps.Where(c => c.Lost)) sb.AppendLine("  remaining (pullover): " + c.Key);
        sb.AppendLine().AppendLine($"With the continuity rule: original {s1.Count(c => c.Lost)}, pullover {ps.Count(c => c.Lost)}");
        if (!string.IsNullOrEmpty(dir)) File.WriteAllText(Path.Combine(dir, "diagnostico-trasero.txt"), sb.ToString());
        Assert.Equal(8, o.Count(c => c.Lost));
        Assert.Equal(20, p.Count(c => c.Lost));
    }

    private static readonly string[] Parts = ["PosteriorDeltoid", "LateralDeltoid", "AnteriorDeltoid"];

    /// <summary>The four configurations of F5.12 measured on the same grid, with what each does to the rest of the plan.</summary>
    [Fact]
    public void TheFourConfigurationsAreMeasuredAndReproduce()
    {
        string Report()
        {
            var original = AuthorizedAdditions.Build("O", false, true);
            var withPullover = AuthorizedAdditions.Build("P", true, true);
            var configs = new (string Name, IReadOnlyList<RearCase> Cases)[]
            {
                ("1 original catalog", RearDiagnosis.Cases(original.Candidates, original.Descriptors, false)),
                ("2 pullover selectable, no correction", RearDiagnosis.Cases(withPullover.Candidates, withPullover.Descriptors, false)),
                ("3 continuity rule, no pullover", RearDiagnosis.Cases(original.Candidates, original.Descriptors, false, 1)),
                ("4 continuity rule, pullover selectable (experimental)", RearDiagnosis.Cases(withPullover.Candidates, withPullover.Descriptors, false, 1)),
            };
            var sb = new StringBuilder();
            sb.AppendLine("F5.12 - four configurations on the grid of 108 pairs of consecutive blocks (material x goal x level x days x seed)");
            var baseline = configs[0].Cases.ToDictionary(c => c.Key);
            foreach (var (name, cases) in configs)
            {
                sb.AppendLine().AppendLine($"== {name}");
                sb.AppendLine($"  pairs {cases.Count}; pairs that lose all direct rear work: {cases.Count(c => c.Lost)} (ceiling {FunctionContinuityRule.MaxDirectLosses})");
                foreach (var group in cases.GroupBy(c => string.Join('|', c.Key.Split('|')[..2])).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    var changed = group.Count(c => baseline.TryGetValue(c.Key, out var b) && !b.Block2.SequenceEqual(c.Block2));
                    var repeated = group.Average(c => c.Block2.Count == 0 ? 0 : 100.0 * c.Block2.Intersect(c.Block1).Count() / c.Block2.Count);
                    var rear = group.Average(c => c.Functions2.GetValueOrDefault("PosteriorDeltoid").Direct);
                    sb.AppendLine($"  {group.Key,-26} pairs {group.Count(),3}  lost {group.Count(c => c.Lost),2}  block 2 differs from config 1 in {changed,3}  exercises shared with block 1 {repeated:F1}%  direct rear sets/week {rear:F2}");
                }
                // Every function other than the three portions of the deltoid: direct and partial sets of block 2, summed over the grid, and cases where it changes against config 1.
                var functions = cases.SelectMany(c => c.Functions2.Keys).Distinct().Order(StringComparer.Ordinal).ToList();
                foreach (var f in functions)
                {
                    var diff = cases.Count(c => baseline.TryGetValue(c.Key, out var b) && b.Functions2.GetValueOrDefault(f) != c.Functions2.GetValueOrDefault(f));
                    var direct0 = cases.Count(c => baseline.TryGetValue(c.Key, out var b) && b.Functions2.GetValueOrDefault(f).Direct > 0 && c.Functions2.GetValueOrDefault(f).Direct == 0);
                    if ((f == "LateralDeltoid" || f == "PosteriorDeltoid") && direct0 > 0)
                        foreach (var c in cases.Where(c => baseline.TryGetValue(c.Key, out var b) && b.Functions2.GetValueOrDefault(f).Direct > 0 && c.Functions2.GetValueOrDefault(f).Direct == 0))
                            sb.AppendLine($"    {f} direct lost against config 1: {c.Key}; config 1 block 2 only: [{string.Join(",", baseline[c.Key].Block2.Except(c.Block2))}]; this config only: [{string.Join(",", c.Block2.Except(baseline[c.Key].Block2))}]");
                    if (diff > 0) sb.AppendLine($"  function {f,-18} changed in {diff,3} pairs; direct work lost against config 1 in {direct0}");
                }
            }
            return sb.ToString();
        }

        var first = Report();
        var second = Report();
        Assert.Equal(first, second);
        // What the report says, pinned: the ceiling holds only with the continuity rule, and even then the pullover replaces direct rear work with indirect work.
        Assert.Contains("== 1 original catalog\n  pairs 108; pairs that lose all direct rear work: 8 ", first.Replace("\r\n", "\n"));
        Assert.Contains("== 2 pullover selectable, no correction\n  pairs 108; pairs that lose all direct rear work: 20 ", first.Replace("\r\n", "\n"));
        Assert.Contains("== 3 continuity rule, no pullover\n  pairs 108; pairs that lose all direct rear work: 8 ", first.Replace("\r\n", "\n"));
        Assert.Contains("== 4 continuity rule, pullover selectable (experimental)\n  pairs 108; pairs that lose all direct rear work: 8 ", first.Replace("\r\n", "\n"));
        Assert.Contains("function PosteriorDeltoid   changed in", first);
        var dir = Environment.GetEnvironmentVariable("TRAZO_F512_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "evaluacion-cuatro-configuraciones.txt"), first);
            File.WriteAllText(Path.Combine(dir, "evaluacion-cuatro-configuraciones.sha256"), SeqReport.Sha(first));
        }
    }

    [Fact]
    public void TheContinuityRuleIsOffByDefaultAndTheSeedKeepsThePulloverInactive()
    {
        var original = AuthorizedAdditions.Build("O", false, true);
        var profile = new PlanProfile(TrainingGoal.Strength, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 12, [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 60,
            RearDiagnosis.Home, [], [], TrainingProgramSplit.Automatic, true, 4, PlanSchedulingMode.Calendar, 0, null, TrainingReadiness.Regular, 0);
        var slot = new MesocycleSlot(2, 1, "accumulation", 5, 4);
        var previous = new[] { "band-pull-apart", "db-fly" };
        string Run(bool? flag) => string.Join("|", (flag is null
            ? MesocycleGenerator.Generate(profile, 3, slot, original.Candidates, previous, continuesPreviousBlock: true)
            : MesocycleGenerator.Generate(profile, 3, slot, original.Candidates, previous, continuesPreviousBlock: true, keepsDirectRearWork: flag.Value)).Sessions.Select(x => x.PrescriptionJson));
        Assert.Equal(Run(null), Run(false));
        // The inactive pullover is never an option of the active catalog.
        Assert.DoesNotContain(RealCatalog.Items(), c => c.Id == "dumbbell-pullover");
        Assert.Contains(RealCatalog.AllItems(), c => c.Id == "dumbbell-pullover");
    }

    /// <summary>The four configurations on the 134 scenarios of the F5.9 battery, each walked through four chained blocks (every block is told what the one before it used).</summary>
    [Fact]
    public void TheBatteryIsWalkedThroughFourChainedBlocks()
    {
        string Report()
        {
            var original = AuthorizedAdditions.Build("O", false, true);
            var withPullover = AuthorizedAdditions.Build("P", true, true);
            var scenarios = SeqRunner.Battery();
            (int Direct, int Lateral, IReadOnlyList<string> Ids)? Block(SeqScenario sc, int n, IReadOnlyCollection<TrainingExerciseCandidate> catalog, IReadOnlyList<string>? previous, bool keep)
            {
                var profile = sc.EquipmentByBlock is { } byBlock ? sc.Profile with { AvailableEquipment = byBlock[Math.Min(n - 1, byBlock.Count - 1)] } : sc.Profile;
                var g = MesocycleGenerator.Generate(profile, sc.Seed, new MesocycleSlot(n, n, "accumulation", 1 + 4 * (n - 1), 4), catalog, previous, keepsDirectRearWork: keep);
                if (!g.Succeeded || g.Quality?.FunctionCoverage is null) return null;
                var week = g.Quality.FunctionCoverage.FirstOrDefault(c => c.WeekNumber == 3) ?? g.Quality.FunctionCoverage[0];
                int D(TrainingMuscleFunction f) => week.Coverage.Functions.Where(x => x.Function == f).Sum(x => x.DirectSets);
                return (D(TrainingMuscleFunction.PosteriorDeltoid), D(TrainingMuscleFunction.LateralDeltoid),
                    g.Sessions.SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson).Select(e => e.ExerciseId)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList());
            }
            var sb = new StringBuilder();
            sb.AppendLine("F5.12 - the 134 scenarios of the F5.9 battery (65 hypertrophy, 69 strength), four chained blocks each, three block-to-block steps per scenario");
            var configs = new (string Name, IReadOnlyCollection<TrainingExerciseCandidate> Catalog, bool Keep)[]
            {
                ("1 original catalog", original.Candidates, false), ("2 pullover selectable, no correction", withPullover.Candidates, false),
                ("3 continuity rule, no pullover", original.Candidates, true), ("4 continuity rule, pullover selectable (experimental)", withPullover.Candidates, true),
            };
            var baselineIds = new Dictionary<string, List<IReadOnlyList<string>?>>();
            foreach (var (name, catalog, keep) in configs)
            {
                sb.AppendLine().AppendLine($"== {name}");
                var rows = new List<(string Family, int Steps, int RearLost, int LateralLost, int RearDirectBlocks, int Blocks, int Changed, int Shared, int Total)>();
                foreach (var sc in scenarios)
                {
                    IReadOnlyList<string>? previous = null; (int Direct, int Lateral, IReadOnlyList<string> Ids)? before = null;
                    int steps = 0, rearLost = 0, lateralLost = 0, rearBlocks = 0, blocks = 0, changed = 0, shared = 0, total = 0;
                    var ids = new List<IReadOnlyList<string>?>();
                    for (var n = 1; n <= 4; n++)
                    {
                        var b = Block(sc, n, catalog, previous, keep);
                        ids.Add(b?.Ids);
                        if (b is null) { before = null; previous = null; continue; }
                        blocks++; if (b.Value.Direct > 0) rearBlocks++;
                        if (before is { } prev)
                        {
                            steps++;
                            if (prev.Direct > 0 && b.Value.Direct == 0) rearLost++;
                            if (prev.Lateral > 0 && b.Value.Lateral == 0) lateralLost++;
                            shared += b.Value.Ids.Intersect(prev.Ids).Count(); total += b.Value.Ids.Count;
                        }
                        before = b; previous = b.Value.Ids;
                    }
                    if (name.StartsWith("1 ")) baselineIds[sc.Name] = ids; else changed = ids.Select((x, i) => x is not null && baselineIds[sc.Name][i] is { } o && !o.SequenceEqual(x) ? 1 : 0).Sum();
                    rows.Add((sc.Family, steps, rearLost, lateralLost, rearBlocks, blocks, changed, shared, total));
                }
                sb.AppendLine($"  steps {rows.Sum(r => r.Steps)}; steps that lose all direct rear work {rows.Sum(r => r.RearLost)}; steps that lose all direct lateral work {rows.Sum(r => r.LateralLost)}; blocks that differ from config 1 {rows.Sum(r => r.Changed)}");
                foreach (var group in rows.GroupBy(r => r.Family).OrderBy(g => g.Key, StringComparer.Ordinal))
                    sb.AppendLine($"  {group.Key,-34} steps {group.Sum(r => r.Steps),3}  rear lost {group.Sum(r => r.RearLost),2}  lateral lost {group.Sum(r => r.LateralLost),2}  blocks with direct rear {group.Sum(r => r.RearDirectBlocks),3}/{group.Sum(r => r.Blocks),3}  differ from config 1 {group.Sum(r => r.Changed),3}  shared with previous block {(group.Sum(r => r.Total) == 0 ? 0 : 100.0 * group.Sum(r => r.Shared) / group.Sum(r => r.Total)):F1}%");
            }
            return sb.ToString();
        }
        var first = Report();
        var second = Report();
        Assert.Equal(first, second);
        var dir = Environment.GetEnvironmentVariable("TRAZO_F512_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "evaluacion-bateria-cuatro-bloques.txt"), first);
            File.WriteAllText(Path.Combine(dir, "evaluacion-bateria-cuatro-bloques.sha256"), SeqReport.Sha(first));
        }
    }
}

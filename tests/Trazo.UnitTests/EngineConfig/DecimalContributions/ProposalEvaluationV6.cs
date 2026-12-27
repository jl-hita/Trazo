using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Edition 6 of the decimal proposal (registry version 8) against editions 5 and 1 to 4 on the 134 scenarios. Variants: A the legacy set; P1 to P5 the values of editions 1 to 5 where the foundation is sufficient;
/// P6 the same for edition 6 (the updated proposal); P7 the rule's own proposal of edition 6 (the conservative alternative). Besides the totals the report breaks the effect down by muscle group, by exercise, by relation and by goal.
/// Nothing is approved; the variants are experiments, never candidates for activation. Earlier evaluations are not touched.
/// </summary>
internal static class ProposalEvaluationV6
{
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string D(decimal? v) => v is { } x ? x.ToString("0.0", CultureInfo.InvariantCulture) : "-";
    private static string? cached;
    public static string Report() => cached ??= Core();

    private static string Core()
    {
        var (r0, v0) = ProposalEvaluation.Load(3);
        var (r1, v1) = ProposalEvaluation.Load(4);
        var (r2, v2) = ProposalEvaluation.Load(5);
        var (r3, v3) = ProposalEvaluation.Load(6);
        var (r4, v4) = ProposalEvaluation.Load(7);
        var (r5, v5) = ProposalEvaluation.Load(8);
        var variants = new List<ProposalEvaluation.Variant>
        {
            v5[0] with { Name = "A legacy", Meaning = "set 1 as it is: the provisional values kept" },
            v0[3] with { Name = "P1 edition 1", Meaning = "edition 1, sufficient foundation only" },
            v1[3] with { Name = "P2 edition 2", Meaning = "edition 2 (registry version 4), sufficient foundation only" },
            v2[3] with { Name = "P3 edition 3", Meaning = "edition 3 (registry version 5), sufficient foundation only" },
            v3[3] with { Name = "P4 edition 4", Meaning = "edition 4 (registry version 6), sufficient foundation only" },
            v4[3] with { Name = "P5 edition 5", Meaning = "edition 5 (registry version 7), sufficient foundation only: the previous proposal" },
            v5[3] with { Name = "P6 edition 6", Meaning = "edition 6 (registry version 8), sufficient foundation only: the updated proposal" },
            v5[1] with { Name = "P7 conservative", Meaning = "edition 6, the rule's own proposal (a value moves only outside the plausible range): the conservative alternative" }
        };
        var scenarios = SeqRunner.Battery().ToList();
        var a = ProposalEvaluation.Build(variants[0]);
        var byId = a.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var baseline = scenarios.Select(s => ProposalEvaluation.Facts(s, a.Candidates, byId)).ToList();
        var baselineVolume = baseline.Select(f => f is null ? null : ProposalEvaluation.WeeklyVolume(f.Exercises, f.Weeks, a.Coefficients)).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("DECIMAL COEFFICIENT PROPOSAL, EDITION 6 (registry version 8) against EDITIONS 5, 4, 3, 2 and 1 (registry versions 7, 6, 5, 4 and 3): real generator, experimental values, nothing approved, published, sealed or activated");
        sb.AppendLine($"scenarios={scenarios.Count} relations={r5.Count} variants={variants.Count} baselineFailures={baseline.Count(f => f is null)}");
        sb.AppendLine();
        var editions = new[] { r0, r1, r2, r3, r4, r5 };
        sb.AppendLine("STATUS AND CONFIDENCE (relations)");
        sb.AppendLine($"{"",-26}{"edition 1",10}{"edition 2",10}{"edition 3",10}{"edition 4",10}{"edition 5",10}{"edition 6",10}");
        string Row(string label, Func<List<RelationRecord>, int> f) => $"{label,-26}" + string.Concat(editions.Select(e => f(e).ToString(CultureInfo.InvariantCulture).PadLeft(10)));
        foreach (var st in editions.SelectMany(e => e.Select(r => r.Status)).Distinct().OrderBy(x => x, StringComparer.Ordinal))
            sb.AppendLine(Row(st, e => e.Count(r => r.Status == st)));
        foreach (var c in new[] { "High", "Medium", "Low", "Very low" })
            sb.AppendLine(Row("confidence " + c, e => e.Count(r => r.Confidence == c)));
        sb.AppendLine(Row("foundation sufficient", e => e.Count(r => ProposalRules.EligibleFoundations.Contains(r.Foundation))));
        sb.AppendLine(Row("proposed value moves", e => e.Count(r => r.ProposedValue != r.LegacyValue)));
        sb.AppendLine(Row("D-variant value moves", e => e.Count(r => r.SufficientOnlyValue != r.LegacyValue)));
        sb.AppendLine();
        sb.AppendLine("RELATIONS WHOSE RECORD CHANGED BETWEEN EDITION 5 AND EDITION 6 (status / foundation / class / decision / proposed value / evidence type)");
        var by1 = r4.ToDictionary(r => (r.ExerciseId, r.Group)); var by2 = r5.ToDictionary(r => (r.ExerciseId, r.Group));
        var rows = 0; var valueMoves = 0;
        foreach (var k in by2.Keys.OrderBy(k => k.Item1, StringComparer.Ordinal).ThenBy(k => k.Item2, StringComparer.Ordinal))
        {
            var x = by1[k]; var y = by2[k];
            if (x.Status == y.Status && x.Foundation == y.Foundation && x.Class == y.Class && x.ProposedValue == y.ProposedValue && x.SufficientOnlyValue == y.SufficientOnlyValue && x.EvidenceType == y.EvidenceType) continue;
            rows++;
            if (x.ProposedValue != y.ProposedValue || x.SufficientOnlyValue != y.SufficientOnlyValue || x.LegacyValue != y.LegacyValue) valueMoves++;
            sb.AppendLine($"{k.Item1}/{k.Item2}: {x.Status}/{x.Foundation}/{x.Class}/{D(x.ProposedValue)} -> {y.Status}/{y.Foundation}/{y.Class}/{D(y.ProposedValue)}; D {D(x.SufficientOnlyValue)} -> {D(y.SufficientOnlyValue)}; evidence: {x.EvidenceType} -> {y.EvidenceType}");
        }
        sb.AppendLine($"relations changed: {rows}; of them with a different proposed, reference-sufficient or legacy value: {valueMoves}");
        sb.AppendLine();

        // 2. Effect on the plans.
        sb.AppendLine($"{"variant",-22}{"changed",8}{"dPlan",7}{"dSel",6}{"eff/wk",8}{"cover",7}{"hinge",7}{"hamPri",7}{"access",7}{"superset",9}{"dStats",8}{"unexpl",8}{"dVx",5}{"fail",6}");
        var keysByVariant = new Dictionary<string, List<string?>>();
        var hashes = new List<string>();
        var runs = new Dictionary<string, (ProposalEvaluation.Run Run, List<ProposalEvaluation.PlanFacts?> Facts, HashSet<string> Touched)>();
        foreach (var v in variants)
        {
            var run = ProposalEvaluation.Build(v);
            hashes.Add(DecimalContributionStudy.ContributionSetOf(run.Items).Hash());
            var changedPairs = v.Values.Where(p => a.Items.Any(i => i.Id == p.Key.Exercise && i.MuscleContributions.GetValueOrDefault(p.Key.Group, 0m) != p.Value)).ToList();
            var touched = changedPairs.Select(p => p.Key.Exercise).ToHashSet(StringComparer.Ordinal);
            var runById = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            var listed = ProposalEvaluation.Build(v, onlyListed: true); var listedById = listed.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            int dPlan = 0, dSel = 0, used = 0, unexplained = 0, dVx = 0, fail = 0; double eff = 0, cover = 0, hinge = 0, ham = 0, access = 0, sup = 0, dStats = 0;
            var keys = new List<string?>(); var allFacts = new List<ProposalEvaluation.PlanFacts?>();
            for (var i = 0; i < scenarios.Count; i++)
            {
                var facts = ProposalEvaluation.Facts(scenarios[i], run.Candidates, runById);
                keys.Add(facts?.Key); allFacts.Add(facts);
                if (facts is null) { fail++; continue; }
                var differs = baseline[i] is null || facts.Key != baseline[i]!.Key;
                if (differs) dPlan++;
                if (baseline[i] is null || facts.ExerciseKey != baseline[i]!.ExerciseKey) dSel++;
                if (differs && !(facts.Exercises.Any(e => touched.Contains(e.ExerciseId)) || (baseline[i]?.Exercises.Any(e => touched.Contains(e.ExerciseId)) ?? false))) unexplained++;
                var fl = ProposalEvaluation.Facts(scenarios[i], listed.Candidates, listedById);
                if (fl is null || fl.Key != facts.Key) dVx++;
                used++;
                var volume = ProposalEvaluation.WeeklyVolume(facts.Exercises, facts.Weeks, run.Coefficients);
                eff += (double)volume.Values.Sum(); cover += volume.Count(p => p.Value > 0m);
                hinge += facts.Hinges; ham += facts.HamstringPrimary; access += facts.Accessories; sup += facts.SupersetPairs;
                if (baseline[i] is { } basePlan) dStats += (double)(ProposalEvaluation.WeeklyVolume(basePlan.Exercises, basePlan.Weeks, run.Coefficients).Values.Sum() - baselineVolume[i]!.Values.Sum());
            }
            keysByVariant[v.Name] = keys; runs[v.Name] = (run, allFacts, touched);
            sb.AppendLine($"{v.Name,-22}{changedPairs.Count,8}{dPlan,7}{dSel,6}{F(eff / used),8}{F(cover / used),7}{F(hinge / used),7}{F(ham / used),7}{F(access / used),7}{F(sup / used),9}{F(dStats / used),8}{unexplained,8}{dVx,5}{fail,6}");
        }
        sb.AppendLine("columns: changed = relations whose value differs from A; dPlan/dSel = plans (of 134) that differ from A in sets or only in the selection of exercises (a plan is the first block of the scenario); eff/wk, cover, hinge, hamPri, access, superset = means per plan;");
        sb.AppendLine("dStats = change in effective sets per week when the plans of A are read with the variant (the same workouts, another set); unexpl = plans that differ from A although neither contains an exercise the variant touched;");
        sb.AppendLine("dVx = plans whose result differs when the relations no catalog list names are dropped (expected 0); fail = scenarios for which the generator produced no plan (technical errors).");
        sb.AppendLine();
        sb.AppendLine("PLANS THAT DIFFER BETWEEN THE VARIANTS (of 134)");
        var names = variants.Select(v => v.Name).ToList();
        for (var x = 1; x < names.Count; x++)
            for (var y = x + 1; y < names.Count; y++)
                sb.AppendLine($"   {names[x]} vs {names[y]}: {keysByVariant[names[x]].Zip(keysByVariant[names[y]]).Count(p => p.First != p.Second)}");
        sb.AppendLine();
        sb.AppendLine("RELATIONS THE VARIANTS CHANGE (value in A -> variant), with the foundation of the relation");
        var recordsOf = new Dictionary<string, List<RelationRecord>> { ["P1"] = r0, ["P2"] = r1, ["P3"] = r2, ["P4"] = r3, ["P5"] = r4, ["P6"] = r5, ["P7"] = r5 };
        foreach (var v in variants.Skip(1))
        {
            sb.AppendLine($"{v.Name}:");
            foreach (var r in recordsOf[v.Name[..2]].OrderBy(r => r.ExerciseId, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal))
                if (v.Values.TryGetValue((r.ExerciseId, r.Group), out var val) && r.LegacyValue is { } lv && val != lv) sb.AppendLine($"   {r.ExerciseId}/{r.Group}: {D(lv)} -> {D(val)} ({r.Foundation}, {r.Confidence})");
        }
        sb.AppendLine();

        // 3. Where the effect is: by muscle group, by exercise, by relation and by goal (the updated proposal P6 against the legacy set A; the conservative alternative moves nothing).
        var p6 = runs["P6 edition 6"];
        sb.AppendLine("EFFECT OF THE UPDATED PROPOSAL (P6) BY MUSCLE GROUP: mean effective sets per week per plan, A against P6 (each plan read with its own set), over the plans that exist in both");
        var groups = new SortedDictionary<string, (double A, double P, int N)>(StringComparer.Ordinal);
        for (var i = 0; i < scenarios.Count; i++)
        {
            if (baseline[i] is null || p6.Facts[i] is null) continue;
            var va = baselineVolume[i]!; var vp = ProposalEvaluation.WeeklyVolume(p6.Facts[i]!.Exercises, p6.Facts[i]!.Weeks, p6.Run.Coefficients);
            foreach (var g in va.Keys.Union(vp.Keys))
            {
                var cur = groups.GetValueOrDefault(g);
                groups[g] = (cur.A + (double)va.GetValueOrDefault(g), cur.P + (double)vp.GetValueOrDefault(g), cur.N + 1);
            }
        }
        sb.AppendLine($"{"group",-16}{"A",8}{"P6",8}{"delta",8}");
        foreach (var (g, t) in groups) sb.AppendLine($"{g,-16}{F(t.A / t.N),8}{F(t.P / t.N),8}{F((t.P - t.A) / t.N),8}");
        sb.AppendLine();
        sb.AppendLine("EFFECT OF P6 BY EXERCISE: plans (of 134) that contain the exercise under A and under P6; only exercises whose count differs");
        var exerciseRows = new List<string>();
        var counts = new Dictionary<string, (int A, int P)>(StringComparer.Ordinal);
        for (var i = 0; i < scenarios.Count; i++)
        {
            foreach (var e in (baseline[i]?.Exercises ?? []).Select(x => x.ExerciseId).Distinct()) counts[e] = (counts.GetValueOrDefault(e).A + 1, counts.GetValueOrDefault(e).P);
            foreach (var e in (p6.Facts[i]?.Exercises ?? []).Select(x => x.ExerciseId).Distinct()) counts[e] = (counts.GetValueOrDefault(e).A, counts.GetValueOrDefault(e).P + 1);
        }
        foreach (var (e, c) in counts.OrderBy(k => k.Key, StringComparer.Ordinal).Where(k => k.Value.A != k.Value.P)) exerciseRows.Add($"   {e}: {c.A} -> {c.P}");
        foreach (var l in exerciseRows) sb.AppendLine(l);
        sb.AppendLine($"exercises whose count of plans differs: {exerciseRows.Count}");
        sb.AppendLine();
        sb.AppendLine("EFFECT OF P6 BY RELATION: for every relation P6 changes, the plans that contain its exercise under A or P6 and how many of them differ");
        foreach (var pair in p6.Run.Items.SelectMany(i => i.MuscleContributions.Select(m => (i.Id, Group: m.Key, Value: m.Value))).Where(t => variants[6].Values.TryGetValue((t.Id, t.Group), out var val) && val != a.Items.First(x => x.Id == t.Id).MuscleContributions.GetValueOrDefault(t.Group, 0m)).OrderBy(t => t.Id, StringComparer.Ordinal).ThenBy(t => t.Group, StringComparer.Ordinal))
        {
            int contains = 0, differ = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var has = (baseline[i]?.Exercises.Any(e => e.ExerciseId == pair.Id) ?? false) || (p6.Facts[i]?.Exercises.Any(e => e.ExerciseId == pair.Id) ?? false);
                if (!has) continue;
                contains++; if (baseline[i]?.Key != p6.Facts[i]?.Key) differ++;
            }
            sb.AppendLine($"   {pair.Id}/{pair.Group}: {D(a.Items.First(x => x.Id == pair.Id).MuscleContributions.GetValueOrDefault(pair.Group, 0m))} -> {D(pair.Value)}; plans containing the exercise {contains}; plans that differ {differ}");
        }
        sb.AppendLine();
        sb.AppendLine("EFFECT OF P6 BY GOAL: plans that differ from A, per goal");
        foreach (var goal in scenarios.Select(s => s.Profile.Goal).Distinct().OrderBy(g => g.ToString(), StringComparer.Ordinal))
        {
            var idx = Enumerable.Range(0, scenarios.Count).Where(i => scenarios[i].Profile.Goal == goal).ToList();
            sb.AppendLine($"   {goal}: scenarios {idx.Count}; plans that differ from A: P6 {idx.Count(i => baseline[i]?.Key != p6.Facts[i]?.Key)}, P2 {idx.Count(i => baseline[i]?.Key != runs["P2 edition 2"].Facts[i]?.Key)}");
        }
        sb.AppendLine();
        sb.AppendLine("WHAT THE CORRECTIONS OF THE FIFTH ROUND CHANGED IN BEHAVIOUR: edition 6 against edition 5");
        sb.AppendLine($"   relations with another proposed, reference-sufficient or legacy value: {valueMoves}");
        sb.AppendLine($"   plans that differ between P5 and P6: {keysByVariant["P5 edition 5"].Zip(keysByVariant["P6 edition 6"]).Count(p => p.First != p.Second)} (of 134)");
        sb.AppendLine($"   set hashes equal: {hashes[5] == hashes[6]}");
        sb.AppendLine("   Every change of the fifth round is a change of foundation, evidence or label; none is a change of value, so none changes a plan.");
        sb.AppendLine();
        sb.AppendLine($"set hashes: A {hashes[0][..16]}, P1 {hashes[1][..16]}, P2 {hashes[2][..16]}, P3 {hashes[3][..16]}, P4 {hashes[4][..16]}, P5 {hashes[5][..16]}, P6 {hashes[6][..16]}, P7 {hashes[7][..16]}");
        sb.AppendLine("history: a workout is read with the configuration it was made under and a block keeps the coefficients it was planned with, so none of the variants changes a recorded workout; dStats is what a re-read would say.");
        sb.AppendLine("Limits: a simulation of the selector and of the counting on synthetic scenarios; more cover or volume is not demonstrated hypertrophy; the aggregate numbers say how much the generator moves, not whether a variant is better; no coefficient was chosen to make plans look better; the variants are experiments, none is a candidate for activation and none is approved.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class ProposalEvaluationV6Tests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "EVALUATION-V6.txt");

    [Fact]
    public void TheSixthEditionEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = ProposalEvaluationV6.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL6_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL6_WRITE") == "1") { File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-V6.txt is missing: run once with TRAZO_PROPOSALEVAL6_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void NoPlanDiffersForAReasonOutsideTheRelationsTheVariantsChangeNoScenarioFailsAndTheLegacyVariantMovesNothing()
    {
        var report = ProposalEvaluationV6.Report();
        Assert.Contains("baselineFailures=0", report);
        var lines = report.Split('\n').Where(l => !l.Contains('|') && l.Length > 70).ToList();
        foreach (var l in lines.Where(l => (l.StartsWith("P", StringComparison.Ordinal) && char.IsDigit(l[1])) || false))
        {
            var cells = l.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("0", cells[^3]);          // unexpl
            Assert.Equal("0", cells[^1]);          // fail
        }
        Assert.Equal("0", lines.First(l => l.StartsWith("A legacy", StringComparison.Ordinal)).Split(' ', StringSplitOptions.RemoveEmptyEntries)[3]);
        Assert.Contains("plans that differ between P5 and P6: 0 (of 134)", report);
        Assert.Contains("set hashes equal: True", report);
    }
}

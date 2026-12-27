using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Edition 4 of the decimal proposal (registry version 6) against editions 3, 2 and 1 on the 134 scenarios. Variants: A the legacy set; P1, P2, P3 the values of editions 1, 2 and 3 where the foundation is sufficient; P4 the same for edition 4; P5 the rule's own proposal of edition 4 (the conservative one); X1 an experiment of the owner's option
/// "weigh the seated calf raises by the ratio the trial measured" (both seated calf raises at 0.4), which is not a proposal. Nothing is approved; the variants are experiments, never candidates for activation. Earlier evaluations are not touched.
/// </summary>
internal static class ProposalEvaluationV4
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
        var x1 = new Dictionary<(string Exercise, string Group), decimal>(v3[0].Values) { [("seated-calf-raise", "Calves")] = 0.4m, [("seated-dumbbell-calf-raise", "Calves")] = 0.4m };
        var variants = new List<ProposalEvaluation.Variant>
        {
            v3[0] with { Name = "A legacy", Meaning = "set 1 as it is: the provisional values kept" },
            v0[3] with { Name = "P1 edition 1", Meaning = "edition 1, sufficient foundation only (the experimental values of 2026-12-24)" },
            v1[3] with { Name = "P2 edition 2", Meaning = "edition 2 (registry version 4), sufficient foundation only" },
            v2[3] with { Name = "P3 edition 3", Meaning = "edition 3 (registry version 5), sufficient foundation only" },
            v3[3] with { Name = "P4 edition 4", Meaning = "edition 4 (registry version 6), sufficient foundation only: the updated proposal" },
            v3[1] with { Name = "P5 conservative", Meaning = "edition 4, the rule's own proposal (a value moves only outside the plausible range)" },
            new ProposalEvaluation.Variant("X1 seated calves 0.4", "experiment, not a proposal: both seated calf raises at 0.4, the ratio of the whole triceps surae change measured by Kinoshita 2023", x1)
        };
        var scenarios = SeqRunner.Battery().ToList();
        var a = ProposalEvaluation.Build(variants[0]);
        var byId = a.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var baseline = scenarios.Select(s => ProposalEvaluation.Facts(s, a.Candidates, byId)).ToList();
        var baselineVolume = baseline.Select(f => f is null ? null : ProposalEvaluation.WeeklyVolume(f.Exercises, f.Weeks, a.Coefficients)).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("DECIMAL COEFFICIENT PROPOSAL, EDITION 4 (registry version 6) against EDITIONS 3, 2 and 1 (registry versions 5, 4 and 3): real generator, experimental values, nothing approved, published, sealed or activated");
        sb.AppendLine($"scenarios={scenarios.Count} relations={r3.Count} variants={variants.Count}");
        sb.AppendLine();
        // 1. What the new evidence did to the proposal.
        var by1 = r2.ToDictionary(r => (r.ExerciseId, r.Group)); var by2 = r3.ToDictionary(r => (r.ExerciseId, r.Group));
        sb.AppendLine("STATUS AND CONFIDENCE (relations)");
        sb.AppendLine($"{"",-26}{"edition 1",10}{"edition 2",10}{"edition 3",10}{"edition 4",10}");
        foreach (var s in r0.Select(r => r.Status).Union(r1.Select(r => r.Status)).Union(r2.Select(r => r.Status)).Union(r3.Select(r => r.Status)).OrderBy(x => x, StringComparer.Ordinal))
            sb.AppendLine($"{s,-26}{r0.Count(r => r.Status == s),10}{r1.Count(r => r.Status == s),10}{r2.Count(r => r.Status == s),10}{r3.Count(r => r.Status == s),10}");
        foreach (var c in new[] { "High", "Medium", "Low", "Very low" })
            sb.AppendLine($"confidence {c,-14}{r0.Count(r => r.Confidence == c),10}{r1.Count(r => r.Confidence == c),10}{r2.Count(r => r.Confidence == c),10}{r3.Count(r => r.Confidence == c),10}");
        sb.AppendLine($"{"foundation sufficient",-26}{r0.Count(r => ProposalRules.EligibleFoundations.Contains(r.Foundation)),10}{r1.Count(r => ProposalRules.EligibleFoundations.Contains(r.Foundation)),10}{r2.Count(r => ProposalRules.EligibleFoundations.Contains(r.Foundation)),10}{r3.Count(r => ProposalRules.EligibleFoundations.Contains(r.Foundation)),10}");
        sb.AppendLine($"{"proposed value moves",-26}{r0.Count(r => r.ProposedValue != r.LegacyValue),10}{r1.Count(r => r.ProposedValue != r.LegacyValue),10}{r2.Count(r => r.ProposedValue != r.LegacyValue),10}{r3.Count(r => r.ProposedValue != r.LegacyValue),10}");
        sb.AppendLine($"{"D-variant value moves",-26}{r0.Count(r => r.SufficientOnlyValue != r.LegacyValue),10}{r1.Count(r => r.SufficientOnlyValue != r.LegacyValue),10}{r2.Count(r => r.SufficientOnlyValue != r.LegacyValue),10}{r3.Count(r => r.SufficientOnlyValue != r.LegacyValue),10}");
        sb.AppendLine();
        sb.AppendLine("RELATIONS WHOSE RECORD CHANGED BETWEEN EDITION 3 AND EDITION 4 (status / foundation / class / decision / proposed value / evidence type)");
        var rows = 0;
        foreach (var k in by2.Keys.OrderBy(k => k.Item1, StringComparer.Ordinal).ThenBy(k => k.Item2, StringComparer.Ordinal))
        {
            var x = by1[k]; var y = by2[k];
            if (x.Status == y.Status && x.Foundation == y.Foundation && x.Class == y.Class && x.ProposedValue == y.ProposedValue && x.SufficientOnlyValue == y.SufficientOnlyValue && x.EvidenceType == y.EvidenceType) continue;
            rows++;
            sb.AppendLine($"{k.Item1}/{k.Item2}: {x.Status}/{x.Foundation}/{x.Class}/{D(x.ProposedValue)} -> {y.Status}/{y.Foundation}/{y.Class}/{D(y.ProposedValue)}; D {D(x.SufficientOnlyValue)} -> {D(y.SufficientOnlyValue)}; evidence: {x.EvidenceType} -> {y.EvidenceType}");
        }
        sb.AppendLine($"relations changed: {rows}");
        sb.AppendLine();

        // 2. Effect on the plans.
        sb.AppendLine($"{"variant",-22}{"changed",8}{"dPlan",7}{"dSel",6}{"eff/wk",8}{"cover",7}{"hinge",7}{"hamPri",7}{"access",7}{"superset",9}{"dStats",8}{"unexpl",8}{"dVx",5}");
        var keysByVariant = new Dictionary<string, List<string?>>();
        var hashes = new List<string>();
        foreach (var v in variants)
        {
            var run = ProposalEvaluation.Build(v);
            hashes.Add(DecimalContributionStudy.ContributionSetOf(run.Items).Hash());
            var changedPairs = v.Values.Where(p => a.Items.Any(i => i.Id == p.Key.Exercise && i.MuscleContributions.GetValueOrDefault(p.Key.Group, 0m) != p.Value)).ToList();
            var touched = changedPairs.Select(p => p.Key.Exercise).ToHashSet(StringComparer.Ordinal);
            var runById = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            var listed = ProposalEvaluation.Build(v, onlyListed: true); var listedById = listed.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            int dPlan = 0, dSel = 0, used = 0, unexplained = 0, dVx = 0; double eff = 0, cover = 0, hinge = 0, ham = 0, access = 0, sup = 0, dStats = 0;
            var keys = new List<string?>();
            for (var i = 0; i < scenarios.Count; i++)
            {
                var facts = ProposalEvaluation.Facts(scenarios[i], run.Candidates, runById);
                keys.Add(facts?.Key);
                if (facts is null) { continue; }
                var differs = baseline[i] is null || facts.Key != baseline[i]!.Key;
                if (differs) dPlan++;
                if (baseline[i] is null || facts.ExerciseKey != baseline[i]!.ExerciseKey) dSel++;
                // A plan may differ only because an exercise the variant changed is in it (or was in the plan of A): anything else is unexplained.
                if (differs && !(facts.Exercises.Any(e => touched.Contains(e.ExerciseId)) || (baseline[i]?.Exercises.Any(e => touched.Contains(e.ExerciseId)) ?? false))) unexplained++;
                var fl = ProposalEvaluation.Facts(scenarios[i], listed.Candidates, listedById);
                if (fl is null || fl.Key != facts.Key) dVx++;
                used++;
                var volume = ProposalEvaluation.WeeklyVolume(facts.Exercises, facts.Weeks, run.Coefficients);
                eff += (double)volume.Values.Sum(); cover += volume.Count(p => p.Value > 0m);
                hinge += facts.Hinges; ham += facts.HamstringPrimary; access += facts.Accessories; sup += facts.SupersetPairs;
                if (baseline[i] is { } basePlan) dStats += (double)(ProposalEvaluation.WeeklyVolume(basePlan.Exercises, basePlan.Weeks, run.Coefficients).Values.Sum() - baselineVolume[i]!.Values.Sum());
            }
            keysByVariant[v.Name] = keys;
            sb.AppendLine($"{v.Name,-22}{changedPairs.Count,8}{dPlan,7}{dSel,6}{F(eff / used),8}{F(cover / used),7}{F(hinge / used),7}{F(ham / used),7}{F(access / used),7}{F(sup / used),9}{F(dStats / used),8}{unexplained,8}{dVx,5}");
        }
        sb.AppendLine("columns: changed = relations whose value differs from A; dPlan/dSel = plans (of 134) that differ from A in sets or only in the selection of exercises; eff/wk, cover, hinge, hamPri, access, superset = means per plan;");
        sb.AppendLine("dStats = change in effective sets per week when the plans of A are read with the variant (the same workouts, another set); unexpl = plans that differ from A although neither contains an exercise the variant touched;");
        sb.AppendLine("dVx = plans whose result differs when the relations no catalog list names are dropped: the variants change values of relations the lists already name, so the V-X effect is expected to be 0.");
        sb.AppendLine();
        sb.AppendLine("PLANS THAT DIFFER BETWEEN THE VARIANTS (of 134)");
        var names = variants.Select(v => v.Name).ToList();
        for (var x = 1; x < names.Count; x++)
            for (var y = x + 1; y < names.Count; y++)
                sb.AppendLine($"   {names[x]} vs {names[y]}: {keysByVariant[names[x]].Zip(keysByVariant[names[y]]).Count(p => p.First != p.Second)}");
        sb.AppendLine();
        sb.AppendLine("RELATIONS THE VARIANTS CHANGE (value in A -> variant), with the foundation of the relation");
        foreach (var v in variants.Skip(1))
        {
            sb.AppendLine($"{v.Name}:");
            foreach (var r in (v.Name.StartsWith("P1", StringComparison.Ordinal) ? r0 : v.Name.StartsWith("P2", StringComparison.Ordinal) ? r1 : v.Name.StartsWith("P3", StringComparison.Ordinal) ? r2 : r3).OrderBy(r => r.ExerciseId, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal))
                if (v.Values.TryGetValue((r.ExerciseId, r.Group), out var val) && r.LegacyValue is { } lv && val != lv) sb.AppendLine($"   {r.ExerciseId}/{r.Group}: {D(lv)} -> {D(val)} ({r.Foundation}, {r.Confidence})");
        }
        sb.AppendLine();
        sb.AppendLine($"set hashes: A {hashes[0][..16]}, P1 {hashes[1][..16]}, P2 {hashes[2][..16]}, P3 {hashes[3][..16]}, P4 {hashes[4][..16]}, P5 {hashes[5][..16]}, X1 {hashes[6][..16]}");
        sb.AppendLine("history: a workout is read with the configuration it was made under and a block keeps the coefficients it was planned with, so none of the variants changes a recorded workout; dStats is what a re-read would say.");
        sb.AppendLine("Limits: a simulation of the selector and of the counting on synthetic scenarios; more cover or volume is not demonstrated hypertrophy; no coefficient was chosen to make plans look better; the variants are experiments, none is a candidate for activation and none is approved.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class ProposalEvaluationV4Tests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "EVALUATION-V4.txt");

    [Fact]
    public void TheFourthEditionEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = ProposalEvaluationV4.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL4_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL4_WRITE") == "1") { File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-V4.txt is missing: run once with TRAZO_PROPOSALEVAL4_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void NoPlanDiffersForAReasonOutsideTheRelationsTheVariantsChangeAndTheLegacyVariantMovesNothing()
    {
        var lines = ProposalEvaluationV4.Report().Split('\n').Where(l => !l.Contains('|') && l.Length > 70).ToList();
        foreach (var l in lines.Where(l => (l.StartsWith("P", StringComparison.Ordinal) && char.IsDigit(l[1])) || l.StartsWith("X1", StringComparison.Ordinal)))
            Assert.Equal("0", l.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^2]);          // unexpl
        Assert.Equal("0", lines.First(l => l.StartsWith("A legacy", StringComparison.Ordinal)).Split(' ', StringSplitOptions.RemoveEmptyEntries)[3]);
    }
}

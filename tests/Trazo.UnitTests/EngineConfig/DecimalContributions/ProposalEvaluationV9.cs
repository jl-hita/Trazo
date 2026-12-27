using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The eighth research round (F12.15): what the 42 relations of marginal participation with none assigned (34 of the deltoids, 8 of the upper back) would do to the generator and to the weekly accounting if
/// they were given a contribution. Variants: A the legacy set; P8 and P9 the formal variants of edition 8 (which move nothing for these relations). The W variants give ONE family of those relations a
/// tenth; they are experiments that measure consequences, never candidates: the evidence shows participation, not a magnitude. Nothing is approved. Earlier evaluations are not touched.
/// </summary>
internal static class ProposalEvaluationV9
{
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string D(decimal? v) => v is { } x ? x.ToString("0.0", CultureInfo.InvariantCulture) : "-";
    private static string? cached;
    public static string Report() => cached ??= Core();

    internal static readonly string[] Presses =
    [
        "bench-press", "chest-press-machine", "close-grip-bench-press", "db-bench-press", "incline-bench-press", "incline-db-press", "incline-push-ups", "knee-push-ups", "parallel-bar-dips",
        "paused-bench-press", "push-up", "smith-machine-bench-press", "smith-machine-incline-bench-press", "weighted-dip"
    ];
    internal static readonly string[] RowsToDeltoids =
    [
        "band-row", "barbell-row", "bent-knee-inverted-row", "chest-supported-db-row", "chest-supported-kettlebell-row", "chest-supported-machine-row", "chest-supported-t-bar-row",
        "dumbbell-bent-over-row", "inverted-row", "kneeling-cable-row", "one-arm-seated-cable-row", "seated-cable-row", "single-arm-db-row", "wide-grip-seated-cable-row"
    ];
    internal static readonly string[] VerticalDeltoids = ["assisted-pull-ups", "lat-pulldown", "negative-pull-up", "pull-up", "weighted-pull-up"];
    internal static readonly string[] VerticalUpperBack = ["assisted-pull-ups", "band-lat-pulldown", "chin-ups", "lat-pulldown", "negative-pull-up", "pull-up", "v-bar-lat-pulldown", "weighted-pull-up"];

    private sealed record Measured(ProposalEvaluation.Variant Variant, ProposalEvaluation.Run Run, List<ProposalEvaluation.PlanFacts?> Facts, List<string?> Keys, HashSet<string> Touched,
        int Changed, int DPlan, int DSel, double Eff, int Unexplained, int Fail, int Vx, string Hash);

    private static string Core()
    {
        var (r8, v8) = ProposalEvaluation.Load(10);
        var legacy = v8[0];
        ProposalEvaluation.Variant What(string name, string meaning, IEnumerable<(string Exercise, string Group)> pairs, decimal value)
        {
            var values = new Dictionary<(string Exercise, string Group), decimal>(legacy.Values);
            foreach (var p in pairs) if (values.ContainsKey(p)) values[p] = value;
            return new ProposalEvaluation.Variant(name, meaning, values);
        }
        var anterior = Presses.Select(e => (e, "Deltoids")).ToList();
        var posterior = RowsToDeltoids.Select(e => (e, "Deltoids")).ToList();
        var vertical = VerticalDeltoids.Select(e => (e, "Deltoids")).Concat(VerticalUpperBack.Select(e => (e, "UpperBack"))).ToList();
        var all42 = anterior.Concat(posterior).Concat(vertical).Concat(new[] { ("incline-bench-y-raise", "Deltoids") }).ToList();
        var variants = new List<ProposalEvaluation.Variant>
        {
            legacy with { Name = "A legacy", Meaning = "set 1 as it is: the provisional values kept" },
            v8[3] with { Name = "P8 edition 8", Meaning = "edition 8 (registry version 10), reference-sufficient variant" },
            v8[1] with { Name = "P9 conservative", Meaning = "edition 8, the rule's own proposal: the conservative alternative and the formal proposal" },
            What("W1 presses 0.2", "the 14 presses, push-ups and dips: anterior-deltoid relations at 0.2", anterior, 0.2m),
            What("W2 rows 0.2", "the 14 rows: posterior-deltoid relations at 0.2", posterior, 0.2m),
            What("W3 vertical 0.2", "the five vertical pulls' deltoid relations and the eight vertical pulls' upper-back relations at 0.2", vertical, 0.2m),
            What("W4 all 0.1", "the 42 marginal relations with none assigned at 0.1", all42, 0.1m),
            What("W5 all 0.2", "the 42 marginal relations at 0.2", all42, 0.2m),
            What("W6 all 0.3", "the 42 marginal relations at 0.3", all42, 0.3m),
            What("W7 presses 0.3", "the 14 anterior-deltoid relations at 0.3", anterior, 0.3m),
            What("W8 rows 0.3", "the 14 posterior-deltoid relations at 0.3", posterior, 0.3m)
        };
        var scenarios = SeqRunner.Battery().ToList();
        var a = ProposalEvaluation.Build(variants[0]);
        var byIdA = a.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var baseline = scenarios.Select(s => ProposalEvaluation.Facts(s, a.Candidates, byIdA)).ToList();
        var baselineVolume = baseline.Select(f => f is null ? null : ProposalEvaluation.WeeklyVolume(f.Exercises, f.Weeks, a.Coefficients)).ToList();

        Measured Measure(ProposalEvaluation.Variant v)
        {
            var run = ProposalEvaluation.Build(v);
            var changedPairs = v.Values.Where(p => a.Items.Any(i => i.Id == p.Key.Exercise && i.MuscleContributions.GetValueOrDefault(p.Key.Group, 0m) != p.Value)).ToList();
            var touched = changedPairs.Select(p => p.Key.Exercise).ToHashSet(StringComparer.Ordinal);
            var byId = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            var listed = ProposalEvaluation.Build(v, onlyListed: true); var listedById = listed.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            int dPlan = 0, dSel = 0, used = 0, unexplained = 0, fail = 0, vx = 0; double eff = 0;
            var keys = new List<string?>(); var all = new List<ProposalEvaluation.PlanFacts?>();
            for (var i = 0; i < scenarios.Count; i++)
            {
                var facts = ProposalEvaluation.Facts(scenarios[i], run.Candidates, byId);
                keys.Add(facts?.Key); all.Add(facts);
                if (facts is null) { fail++; continue; }
                var differs = baseline[i] is null || facts.Key != baseline[i]!.Key;
                if (differs) dPlan++;
                if (baseline[i] is null || facts.ExerciseKey != baseline[i]!.ExerciseKey) dSel++;
                if (differs && !(facts.Exercises.Any(e => touched.Contains(e.ExerciseId)) || (baseline[i]?.Exercises.Any(e => touched.Contains(e.ExerciseId)) ?? false))) unexplained++;
                var fl = ProposalEvaluation.Facts(scenarios[i], listed.Candidates, listedById);
                if (fl is null || fl.Key != facts.Key) vx++;
                used++;
                eff += (double)ProposalEvaluation.WeeklyVolume(facts.Exercises, facts.Weeks, run.Coefficients).Values.Sum();
            }
            return new Measured(v, run, all, keys, touched, changedPairs.Count, dPlan, dSel, eff / Math.Max(1, used), unexplained, fail, vx, DecimalContributionStudy.ContributionSetOf(run.Items).Hash());
        }
        var measured = variants.Select(Measure).ToList();
        var byName = measured.ToDictionary(m => m.Variant.Name, StringComparer.Ordinal);

        var sb = new StringBuilder();
        sb.AppendLine("MARGINAL-PARTICIPATION WHAT-IFS on edition 8 (registry version 10): real generator, experimental values, nothing approved, published, sealed or activated");
        sb.AppendLine($"scenarios={scenarios.Count} relations={r8.Count} variants={variants.Count} baselineFailures={baseline.Count(f => f is null)}");
        sb.AppendLine();
        sb.AppendLine($"{"variant",-20}{"changed",8}{"dPlan",7}{"dSel",6}{"eff/wk",8}{"unexpl",8}{"dVx",5}{"fail",6}");
        foreach (var m in measured) sb.AppendLine($"{m.Variant.Name,-20}{m.Changed,8}{m.DPlan,7}{m.DSel,6}{F(m.Eff),8}{m.Unexplained,8}{m.Vx,5}{m.Fail,6}");
        sb.AppendLine("columns: changed = relations whose value differs from A; dPlan/dSel = plans (of 134) that differ from A in sets or only in the selection of exercises (a plan is the first block of the scenario); eff/wk = mean effective sets per week per plan.");
        sb.AppendLine("unexpl = plans that differ from A although neither contains an exercise the variant touches (expected 0); dVx = plans whose result differs when the relations no catalog list names are dropped (expected 0); fail = scenarios for which the generator produced no plan (technical errors).");
        sb.AppendLine();
        sb.AppendLine($"   set hashes equal, A and P9: {byName["A legacy"].Hash == byName["P9 conservative"].Hash}");
        sb.AppendLine($"   set hashes equal, A and P8: {byName["A legacy"].Hash == byName["P8 edition 8"].Hash} (the reference-sufficient variant moves other relations, none of these 42)");
        sb.AppendLine();

        // Effect by muscle group: the generator's plans (each plan read with its own set) and the re-read of the legacy plans (the same workouts, another coefficient).
        var groupNames = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var v in baselineVolume.Where(v => v is not null)) foreach (var g in v!.Keys) groupNames.Add(g);
        var focus = measured.Skip(1).ToList();
        sb.AppendLine("EFFECT BY MUSCLE GROUP, PLANS OF THE GENERATOR: mean change in effective sets per week per plan against A (each plan read with its own set), over the plans that exist in both");
        sb.AppendLine($"{"group",-16}{"A",8}" + string.Concat(focus.Select(m => m.Variant.Name.Split(' ')[0].PadLeft(8))));
        foreach (var g in groupNames)
        {
            var line = new StringBuilder($"{g,-16}");
            double aSum = 0; var n = 0;
            for (var i = 0; i < scenarios.Count; i++) if (baseline[i] is not null) { aSum += (double)baselineVolume[i]!.GetValueOrDefault(g); n++; }
            line.Append(F(aSum / Math.Max(1, n)).PadLeft(8));
            foreach (var m in focus)
            {
                double s = 0; var k = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    if (baseline[i] is null || m.Facts[i] is null) continue;
                    s += (double)ProposalEvaluation.WeeklyVolume(m.Facts[i]!.Exercises, m.Facts[i]!.Weeks, m.Run.Coefficients).GetValueOrDefault(g) - (double)baselineVolume[i]!.GetValueOrDefault(g); k++;
                }
                line.Append(F(s / Math.Max(1, k)).PadLeft(8));
            }
            sb.AppendLine(line.ToString());
        }
        sb.AppendLine("columns: the variants in the order of the table above without A; P8 and P9 are the formal variants, W1 to W8 the one-family what-ifs.");
        sb.AppendLine();
        sb.AppendLine("EFFECT BY MUSCLE GROUP, RE-READ: the plans of A read with the coefficients of the variant (the same workouts, another accounting): mean change in effective sets per week");
        sb.AppendLine($"{"group",-16}" + string.Concat(focus.Select(m => m.Variant.Name.Split(' ')[0].PadLeft(8))));
        foreach (var g in groupNames)
        {
            var line = new StringBuilder($"{g,-16}");
            foreach (var m in focus)
            {
                double s = 0; var k = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    if (baseline[i] is null) continue;
                    s += (double)ProposalEvaluation.WeeklyVolume(baseline[i]!.Exercises, baseline[i]!.Weeks, m.Run.Coefficients).GetValueOrDefault(g) - (double)baselineVolume[i]!.GetValueOrDefault(g); k++;
                }
                line.Append(F(s / Math.Max(1, k)).PadLeft(8));
            }
            sb.AppendLine(line.ToString());
        }
        sb.AppendLine("A group moves in the re-read when its coefficients change, whatever the generator does; a group that moves in the plans and not in the re-read moved because the generator chose other exercises.");
        sb.AppendLine();

        // Effect by exercise and by goal.
        sb.AppendLine("EFFECT BY EXERCISE: plans (of 134) that contain the exercise under A and under the variant; only exercises whose count differs (up to 12 per variant, the largest changes first)");
        foreach (var m in focus)
        {
            var counts = new Dictionary<string, (int A, int P)>(StringComparer.Ordinal);
            for (var i = 0; i < scenarios.Count; i++)
            {
                foreach (var e in (baseline[i]?.Exercises ?? []).Select(x => x.ExerciseId).Distinct()) counts[e] = (counts.GetValueOrDefault(e).A + 1, counts.GetValueOrDefault(e).P);
                foreach (var e in (m.Facts[i]?.Exercises ?? []).Select(x => x.ExerciseId).Distinct()) counts[e] = (counts.GetValueOrDefault(e).A, counts.GetValueOrDefault(e).P + 1);
            }
            var lines = counts.Where(k => k.Value.A != k.Value.P).OrderByDescending(k => Math.Abs(k.Value.P - k.Value.A)).ThenBy(k => k.Key, StringComparer.Ordinal).ToList();
            sb.AppendLine($"{m.Variant.Name}: exercises whose count differs {lines.Count}" + (lines.Count == 0 ? "" : "; " + string.Join(", ", lines.Take(12).Select(k => $"{k.Key} {k.Value.A}->{k.Value.P}"))));
        }
        sb.AppendLine();
        sb.AppendLine("EFFECT BY GOAL: plans that differ from A, per goal (scenarios per goal in the first column)");
        var goals = scenarios.Select(s => s.Profile.Goal).Distinct().OrderBy(g => g.ToString(), StringComparer.Ordinal).ToList();
        sb.AppendLine($"{"variant",-20}" + string.Concat(goals.Select(g => $"{g}({scenarios.Count(s => s.Profile.Goal == g)})".PadLeft(16))));
        foreach (var m in focus)
            sb.AppendLine($"{m.Variant.Name,-20}" + string.Concat(goals.Select(g => Enumerable.Range(0, scenarios.Count).Count(i => scenarios[i].Profile.Goal == g && baseline[i]?.Key != m.Facts[i]?.Key).ToString(CultureInfo.InvariantCulture).PadLeft(16))));
        sb.AppendLine();

        // Decomposition by relation family.
        string Decompose(string title, string variantName, IReadOnlyCollection<string> exercises, string group, string focusGroup)
        {
            var m = byName[variantName]; var d = new StringBuilder();
            int contains = 0, differ = 0, left = 0, setsOnly = 0, selection = 0; double aFocus = 0, wFocus = 0;
            var entering = new Dictionary<string, int>(StringComparer.Ordinal); var leaving = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < scenarios.Count; i++)
            {
                var ba = baseline[i]; var wa = m.Facts[i];
                var has = (ba?.Exercises.Any(e => exercises.Contains(e.ExerciseId)) ?? false) || (wa?.Exercises.Any(e => exercises.Contains(e.ExerciseId)) ?? false);
                if (!has) continue;
                contains++;
                if (ba?.Key == wa?.Key) continue;
                differ++;
                var aIds = (ba?.Exercises ?? []).Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal); var wIds = (wa?.Exercises ?? []).Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
                if (aIds.SetEquals(wIds)) setsOnly++; else selection++;
                if (aIds.Intersect(exercises).Any() && !wIds.Intersect(exercises).Any()) left++;
                foreach (var e in wIds.Except(aIds)) entering[e] = entering.GetValueOrDefault(e) + 1;
                foreach (var e in aIds.Except(wIds)) leaving[e] = leaving.GetValueOrDefault(e) + 1;
                aFocus += (double)baselineVolume[i]!.GetValueOrDefault(focusGroup);
                wFocus += (double)ProposalEvaluation.WeeklyVolume(wa!.Exercises, wa.Weeks, m.Run.Coefficients).GetValueOrDefault(focusGroup);
            }
            d.AppendLine($"{title} ({variantName}, relations {string.Join(", ", exercises.OrderBy(x => x, StringComparer.Ordinal))} / {group}):");
            d.AppendLine($"   plans that contain one of the exercises under A or the variant: {contains}; plans that differ: {differ}; of them only in sets: {setsOnly}, in the selection of exercises: {selection}; plans where the family leaves the plan: {left}");
            d.AppendLine($"   in the plans that differ, mean effective sets per week of {focusGroup}: A {F(aFocus / Math.Max(1, differ))}, variant {F(wFocus / Math.Max(1, differ))}");
            d.AppendLine($"   exercises that enter the plans that differ: {(entering.Count == 0 ? "none" : string.Join(", ", entering.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Take(6).Select(p => $"{p.Key} {p.Value}")))}");
            d.AppendLine($"   exercises that leave them: {(leaving.Count == 0 ? "none" : string.Join(", ", leaving.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Take(6).Select(p => $"{p.Key} {p.Value}")))}");
            return d.ToString();
        }
        sb.AppendLine("DECOMPOSITION BY FAMILY: the plans that contain the family, how they differ and what enters and leaves them");
        sb.Append(Decompose("Anterior-deltoid relations of presses, push-ups and dips at 0.2", "W1 presses 0.2", Presses, "Deltoids", "Deltoids"));
        sb.Append(Decompose("Posterior-deltoid relations of the rows at 0.2", "W2 rows 0.2", RowsToDeltoids, "Deltoids", "Deltoids"));
        sb.Append(Decompose("Upper-back relations of the vertical pulls at 0.2", "W3 vertical 0.2", VerticalUpperBack, "UpperBack", "UpperBack"));
        sb.Append(Decompose("The 42 marginal relations at 0.2, read on the deltoids", "W5 all 0.2", Presses.Concat(RowsToDeltoids).Concat(VerticalDeltoids).Concat(VerticalUpperBack).Distinct().ToArray(), "Deltoids", "Deltoids"));
        sb.Append(Decompose("The 42 marginal relations at 0.2, read on the upper back", "W5 all 0.2", Presses.Concat(RowsToDeltoids).Concat(VerticalDeltoids).Concat(VerticalUpperBack).Distinct().ToArray(), "UpperBack", "UpperBack"));
        sb.Append(Decompose("The 42 marginal relations at 0.3, read on the deltoids", "W6 all 0.3", Presses.Concat(RowsToDeltoids).Concat(VerticalDeltoids).Concat(VerticalUpperBack).Distinct().ToArray(), "Deltoids", "Deltoids"));
        sb.AppendLine();
        sb.AppendLine("PLAN DIVERSITY (not a quality measure): mean number of distinct exercises per plan and mean number of exercises per plan that load the muscle with a contribution of at least 0.5");
        foreach (var m in measured)
        {
            double distinct = 0; var n = 0;
            foreach (var f in m.Facts.Where(f => f is not null)) { distinct += f!.Exercises.Select(e => e.ExerciseId).Distinct().Count(); n++; }
            sb.AppendLine($"   {m.Variant.Name,-20}{F(distinct / Math.Max(1, n)),8}");
        }
        sb.AppendLine("A larger number of different exercises is not presented as an improvement: the generator moves, and whether it moves toward a better representation of the stimulus is a question for the contribution estimates and their evidence, not for this count.");
        sb.AppendLine();
        sb.AppendLine("WHAT THE EIGHTH ROUND CHANGED IN BEHAVIOUR (the formal variants)");
        sb.AppendLine($"   plans that differ between A and P9: {byName["A legacy"].Keys.Zip(byName["P9 conservative"].Keys).Count(p => p.First != p.Second)} (of 134)");
        sb.AppendLine();
        sb.AppendLine("set hashes: " + string.Join(", ", measured.Select(m => $"{m.Variant.Name.Split(' ')[0]} {m.Hash[..16]}")));
        sb.AppendLine("history: a workout is read with the configuration it was made under and a block keeps the coefficients it was planned with, so none of the variants changes a recorded workout; the re-read table is what a re-accounting would say.");
        sb.AppendLine("Limits: a simulation of the selector and of the counting on synthetic scenarios; more cover or volume is not demonstrated hypertrophy; the aggregate numbers say how much the generator moves, not whether a variant is better; no variant is approved.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class ProposalEvaluationV9Tests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "EVALUATION-V9.txt");

    [Fact]
    public void TheNinthEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = ProposalEvaluationV9.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL9_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL9_WRITE") == "1") { File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-V9.txt is missing: run once with TRAZO_PROPOSALEVAL9_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void NoPlanDiffersForAReasonOutsideTheRelationsAVariantChangesNoScenarioFailsAndTheFormalProposalMovesNothing()
    {
        var report = ProposalEvaluationV9.Report();
        Assert.Contains("baselineFailures=0", report);
        var table = report.Split('\n').Where(l => (l.StartsWith("A ", StringComparison.Ordinal) || l.StartsWith("P", StringComparison.Ordinal) || l.StartsWith("W", StringComparison.Ordinal)) && !l.Contains(':') && !l.Contains('|') && l.Contains("  ")).ToList();
        var variantRows = table.Where(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^(A legacy|P\d [A-Za-z0-9 ]+|W\d+ [A-Za-z0-9 .]+)\s+\d+\s+\d+\s+\d+\s+[\d.]+\s+\d+\s+\d+\s+\d+$")).ToList();
        Assert.Equal(11, variantRows.Count);
        foreach (var l in variantRows)
        {
            var cells = l.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("0", cells[^3]);          // unexpl
            // The 42 relations are listed by no catalogue entry, so the run that applies only listed relations ignores them: for a W variant dVx equals dPlan (an experiment that no catalogue file can express yet).
            Assert.Equal(l.StartsWith("W", StringComparison.Ordinal) ? cells[^6] : "0", cells[^2]);
            Assert.Equal("0", cells[^1]);          // fail
        }
        var a = variantRows.First(l => l.StartsWith("A legacy", StringComparison.Ordinal)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("0", a[3]);
        var p9 = variantRows.First(l => l.StartsWith("P9", StringComparison.Ordinal)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("0", p9[2]);                  // changed
        Assert.Equal("0", p9[3]);                  // dPlan
        Assert.Contains("set hashes equal, A and P9: True", report);
        Assert.Contains("plans that differ between A and P9: 0 (of 134)", report);
    }
}

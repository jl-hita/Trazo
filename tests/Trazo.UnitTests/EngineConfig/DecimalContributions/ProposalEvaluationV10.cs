using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training;
using Trazo.Training.Calibration;
using Trazo.UnitTests.EngineConfig.Sequential;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The ninth research round (F12.16): the 134 scenarios of the sequential battery run with the real generator over four ways of reading the same relations. A is the legacy set. C1 is the legacy set carried through the
/// adapter into the new vocabulary and projected back (it must be A, byte for byte). C2 adds the 42 marginal relations as "participates, magnitude not estimated" (it must be A: a relation without a number is not a number).
/// C3 is the candidate layer in which the 11 relations whose magnitude is not estimable carry no number (a what-if of what honouring that state would cost if a consumer were connected). C4 counts only reasoned estimates
/// (a stress test of the policy that must never be the default). Nothing is approved, activated or connected; no selector reads the candidate priority.
/// </summary>
internal static class ProposalEvaluationV10
{
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string? cached;
    public static string Report() => cached ??= Core();

    internal static ProposalEvaluation.Variant FromProjection(ProposalEvaluation.Variant legacy, string name, string meaning, IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> projection, IReadOnlySet<string>? covered = null)
    {
        // An exercise the companion does not cover (the inactive ones) keeps its legacy values: not being covered is not having no number.
        var values = new Dictionary<(string Exercise, string Group), decimal>();
        foreach (var (key, value) in legacy.Values)
            values[key] = covered is not null && !covered.Contains(key.Exercise) ? value : projection.TryGetValue(key.Exercise, out var m) && m.TryGetValue(key.Group, out var v) ? v : 0m;
        return new(name, meaning, values);
    }

    private sealed record Measured(ProposalEvaluation.Variant Variant, ProposalEvaluation.Run Run, List<ProposalEvaluation.PlanFacts?> Facts, int DPlan, int DSel, double Eff, int Unexplained, int Fail, string Hash, double Unresolved, double Accessories, int Gaps);

    private static string Core()
    {
        var (_, v8) = ProposalEvaluation.Load(10);
        var legacy = v8[0];
        var built = IntegratedModel.Build();
        var scenarios = SeqRunner.Battery().ToList();

        // C1: legacy values -> adapter -> projection
        var roundTrip = legacy.Values.Select(p => LegacyContributionAdapter.FromLegacy(p.Key.Exercise, p.Key.Group, p.Value, p.Value >= 1m)!).ToList();
        var c1 = FromProjection(legacy, "C1 adapter round trip", "the legacy set read into the new vocabulary and projected back", new RelationEstimateSet(roundTrip, []).Projection());
        // C2: legacy + the 42 marginal as participates-not-estimated
        var withMarginal = roundTrip.Concat(built.Relations.Where(r => r.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable && r.Note!.StartsWith("none assigned", StringComparison.Ordinal))).ToList();
        var c2 = FromProjection(legacy, "C2 + 42 participation only", "C1 plus the 42 marginal relations as participation without a number", new RelationEstimateSet(withMarginal, []).Projection());
        // C3 / C4: the candidate layer
        var companion = IntegratedModel.Companion(built);
        var covered = built.Relations.Select(r => r.ExerciseId).ToHashSet(StringComparer.Ordinal);
        var c3 = FromProjection(legacy, "C3 not-estimable carry none", "the candidate layer: the 11 relations whose magnitude is not estimable carry no number", companion.Projection(), covered);
        var c4 = FromProjection(legacy, "C4 reasoned only", "stress test: only reasoned estimates count (a policy that must not be the default)", companion.Projection(WeightPolicy.ReasonedAndQuantifiedOnly), covered);
        var variants = new List<ProposalEvaluation.Variant> { legacy with { Name = "A legacy", Meaning = "set 1 as it is" }, c1, c2, c3, c4 };

        var a = ProposalEvaluation.Build(variants[0]);
        var byIdA = a.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var baseline = scenarios.Select(s => ProposalEvaluation.Facts(s, a.Candidates, byIdA)).ToList();
        var baselineVolume = baseline.Select(f => f is null ? null : ProposalEvaluation.WeeklyVolume(f.Exercises, f.Weeks, a.Coefficients)).ToList();
        var noNumber = built.Relations.Where(r => r.Magnitude is null && r.Participation is MuscleParticipation.Marginal or MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist).Select(r => (r.ExerciseId, r.Muscle)).ToHashSet();

        Measured Measure(ProposalEvaluation.Variant v)
        {
            var run = ProposalEvaluation.Build(v);
            var touched = v.Values.Where(p => a.Items.Any(i => i.Id == p.Key.Exercise && i.MuscleContributions.GetValueOrDefault(p.Key.Group, 0m) != p.Value)).Select(p => p.Key.Exercise).ToHashSet(StringComparer.Ordinal);
            var byId = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            int dPlan = 0, dSel = 0, used = 0, unexplained = 0, fail = 0, gaps = 0; double eff = 0, unresolved = 0, acc = 0;
            var all = new List<ProposalEvaluation.PlanFacts?>();
            for (var i = 0; i < scenarios.Count; i++)
            {
                var facts = ProposalEvaluation.Facts(scenarios[i], run.Candidates, byId);
                all.Add(facts);
                if (facts is null) { fail++; continue; }
                var differs = baseline[i] is null || facts.Key != baseline[i]!.Key;
                if (differs) dPlan++;
                if (baseline[i] is null || facts.ExerciseKey != baseline[i]!.ExerciseKey) dSel++;
                if (differs && !(facts.Exercises.Any(e => touched.Contains(e.ExerciseId)) || (baseline[i]?.Exercises.Any(e => touched.Contains(e.ExerciseId)) ?? false))) unexplained++;
                used++;
                eff += (double)ProposalEvaluation.WeeklyVolume(facts.Exercises, facts.Weeks, run.Coefficients).Values.Sum();
                acc += facts.Accessories;
                var unres = facts.Exercises.Sum(e => noNumber.Count(k => k.ExerciseId == e.ExerciseId) > 0 ? e.Sets : 0) / (double)Math.Max(1, facts.Weeks);
                unresolved += unres; if (unres > 0) gaps++;
            }
            return new Measured(v, run, all, dPlan, dSel, eff / Math.Max(1, used), unexplained, fail, DecimalContributionStudy.ContributionSetOf(run.Items).Hash(), unresolved / Math.Max(1, used), acc / Math.Max(1, used), gaps);
        }
        var measured = variants.Select(Measure).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("INTEGRATED MODEL EVALUATION (F12.16): real generator, 134 scenarios, candidate layer inert; nothing approved, published, sealed or activated");
        sb.AppendLine($"scenarios={scenarios.Count} variants={variants.Count} baselineFailures={baseline.Count(f => f is null)} relations of the companion={built.Relations.Count}");
        sb.AppendLine();
        sb.AppendLine($"{"variant",-30}{"dPlan",7}{"dSel",6}{"eff/wk",8}{"unexpl",8}{"fail",6}{"acc/pl",8}{"unres/wk",10}{"gaps",6}  set hash");
        foreach (var m in measured) sb.AppendLine($"{m.Variant.Name,-30}{m.DPlan,7}{m.DSel,6}{F(m.Eff),8}{m.Unexplained,8}{m.Fail,6}{F(m.Accessories),8}{F(m.Unresolved),10}{m.Gaps,6}  {m.Hash[..16]}");
        sb.AppendLine("columns: dPlan/dSel = plans (of 134) that differ from A in sets or only in the selection; eff/wk = mean effective sets per week; unexpl = plans that differ although neither contains an exercise the variant touches (expected 0); fail = scenarios the generator could not plan; acc/pl = mean accessory exercises per plan; unres/wk = mean weekly sets of exercises that load a muscle with participation shown and no number (candidate layer, A included, to show the size of the unresolved gap); gaps = plans with any.");
        sb.AppendLine();
        sb.AppendLine($"INVARIANTS: C1 hash equals A: {measured[1].Hash == measured[0].Hash} (the adapter reproduces the legacy set exactly); C2 hash equals A: {measured[2].Hash == measured[0].Hash} and dPlan {measured[2].DPlan} (unknown is not a number); C3 differs from A in {variants[3].Values.Count(p => p.Value != legacy.Values[p.Key])} relations: " + string.Join(", ", variants[3].Values.Where(p => p.Value != legacy.Values[p.Key]).Select(p => p.Key.Exercise + "/" + p.Key.Group).OrderBy(x => x, StringComparer.Ordinal)));
        sb.AppendLine();
        var groupNames = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var v in baselineVolume.Where(v => v is not null)) foreach (var g in v!.Keys) groupNames.Add(g);
        var focus = measured.Skip(3).ToList();
        sb.AppendLine("EFFECT BY MUSCLE GROUP (C3, C4): mean change in effective sets per week against A, plans of the generator and re-read of the plans of A");
        sb.AppendLine($"{"group",-16}{"A",8}" + string.Concat(focus.SelectMany(m => new[] { (m.Variant.Name.Split(' ')[0] + " plan").PadLeft(10), (m.Variant.Name.Split(' ')[0] + " re-read").PadLeft(12) })));
        foreach (var g in groupNames)
        {
            var line = new StringBuilder($"{g,-16}");
            double aSum = 0; var n = 0;
            for (var i = 0; i < scenarios.Count; i++) if (baseline[i] is not null) { aSum += (double)baselineVolume[i]!.GetValueOrDefault(g); n++; }
            line.Append(F(aSum / Math.Max(1, n)).PadLeft(8));
            foreach (var m in focus)
            {
                double s = 0, r = 0; var k = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    if (baseline[i] is null || m.Facts[i] is null) continue;
                    s += (double)ProposalEvaluation.WeeklyVolume(m.Facts[i]!.Exercises, m.Facts[i]!.Weeks, m.Run.Coefficients).GetValueOrDefault(g) - (double)baselineVolume[i]!.GetValueOrDefault(g);
                    r += (double)ProposalEvaluation.WeeklyVolume(baseline[i]!.Exercises, baseline[i]!.Weeks, m.Run.Coefficients).GetValueOrDefault(g) - (double)baselineVolume[i]!.GetValueOrDefault(g); k++;
                }
                line.Append(F(s / Math.Max(1, k)).PadLeft(10)).Append(F(r / Math.Max(1, k)).PadLeft(12));
            }
            sb.AppendLine(line.ToString());
        }
        sb.AppendLine();
        sb.AppendLine("EFFECT BY GOAL: plans that differ from A, per goal");
        var goals = scenarios.Select(s => s.Profile.Goal).Distinct().OrderBy(g => g.ToString(), StringComparer.Ordinal).ToList();
        sb.AppendLine($"{"variant",-30}" + string.Concat(goals.Select(g => $"{g}({scenarios.Count(s => s.Profile.Goal == g)})".PadLeft(16))));
        foreach (var m in measured.Skip(1))
            sb.AppendLine($"{m.Variant.Name,-30}" + string.Concat(goals.Select(g => Enumerable.Range(0, scenarios.Count).Count(i => scenarios[i].Profile.Goal == g && baseline[i]?.Key != m.Facts[i]?.Key).ToString(CultureInfo.InvariantCulture).PadLeft(16))));
        sb.AppendLine();
        sb.AppendLine("EFFECT BY EXERCISE (C3, C4): exercises whose number of plans differs, largest first (up to 14)");
        foreach (var m in focus)
        {
            var counts = new Dictionary<string, (int A, int P)>(StringComparer.Ordinal);
            for (var i = 0; i < scenarios.Count; i++)
            {
                foreach (var e in (baseline[i]?.Exercises ?? []).Select(x => x.ExerciseId).Distinct()) counts[e] = (counts.GetValueOrDefault(e).A + 1, counts.GetValueOrDefault(e).P);
                foreach (var e in (m.Facts[i]?.Exercises ?? []).Select(x => x.ExerciseId).Distinct()) counts[e] = (counts.GetValueOrDefault(e).A, counts.GetValueOrDefault(e).P + 1);
            }
            var lines = counts.Where(k => k.Value.A != k.Value.P).OrderByDescending(k => Math.Abs(k.Value.P - k.Value.A)).ThenBy(k => k.Key, StringComparer.Ordinal).ToList();
            sb.AppendLine($"{m.Variant.Name}: exercises whose count differs {lines.Count}" + (lines.Count == 0 ? "" : "; " + string.Join(", ", lines.Take(14).Select(k => $"{k.Key} {k.Value.A}->{k.Value.P}"))));
        }
        sb.AppendLine();
        sb.AppendLine("PRIORITY: the candidate potential changes " + built.Potential.Count(p => p.Target && p.ActiveTier != p.Candidate) + " tiers of targets and grades " + built.Potential.Count(p => !p.Target && p.Candidate == "Medium") + " synergists; it is read by no selector, so the plans above are the plans of the active rule under every variant. The potential never enters a contribution set: the set hashes above are those of the numbers alone.");
        sb.AppendLine();
        sb.AppendLine("A difference or its absence is a statement about the generator over these 134 scenarios and says nothing about the validity of any value.");
        sb.AppendLine("sha256 of this report without this line: " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString().ReplaceLineEndings("\n")))).ToLowerInvariant()[..16]);
        return sb.ToString().ReplaceLineEndings("\n");
    }
}

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training;
using Trazo.Training.Calibration;
using Trazo.UnitTests.EngineConfig.Sequential;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The 134 scenarios of the sequential battery, extended in F12.18: the real capture of configuration 1 (with its explicit zeros) as a variant, the policies for the relations without a magnitude, and the study of
/// the elbow flexors and extensors (biceps and triceps): how many sets are credited as direct and as secondary, how many are shared with another muscle, how much the weekly volume moves, how many plans and
/// exercises change, and what the generator does when the secondary credit is varied. The sensitivity variants are stress tests that say how much the plans depend on a credit; they are not proposals.
/// </summary>
internal static class ProposalEvaluationV12
{
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string? cached;
    public static string Report() => cached ??= Invariant(Core);

    private static string Invariant(Func<string> build)
    {
        var previous = CultureInfo.CurrentCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try { return build(); } finally { CultureInfo.CurrentCulture = previous; }
    }

    /// <summary>The pulldown family the trials speak for: the lat pulldown itself was compared directly; the rest is extrapolated from it in the registry.</summary>
    internal static readonly string[] PulldownDirect = ["lat-pulldown"];
    internal static readonly string[] PulldownFamily = ["lat-pulldown", "v-bar-lat-pulldown", "pull-up", "chin-ups", "weighted-pull-up", "assisted-pull-ups", "negative-pull-up", "band-lat-pulldown"];

    private sealed record Variant(string Name, string Meaning, ProposalEvaluation.Variant Set, ProposalEvaluation.Run Run, List<ProposalEvaluation.PlanFacts?> Plans);

    private sealed record Totals(
        double Eff, double Direct, double Secondary, double Shared, double Met, int ZeroDirect, double Isolation, double SecondaryShare, double Coverage, int Unmet);

    private static string Core()
    {
        var w = ManifestFixture.Get(); var fx = w.Shadow;
        var scenarios = SeqRunner.Battery().ToList();
        var legacy = fx.Legacy with { Name = "A legacy", Meaning = "set 1 as the study reads it" };
        var runA = ProposalEvaluation.Build(legacy); var byIdA = runA.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var coefA = runA.Coefficients;
        var covered = fx.Model.Relations.Select(r => r.ExerciseId).ToHashSet(StringComparer.Ordinal);
        var bSet = ProposalEvaluationV10.FromProjection(legacy, "B", "the 11 relations without a magnitude carry no number", fx.Input.Companion.Projection(), covered);
        var capture = new ProposalEvaluation.Variant("R real capture", "the legacy capture of the effective catalogue, explicit zeros included",
            w.Numeric.Values.SelectMany(p => p.Value.Select(q => ((p.Key, q.Key), q.Value))).ToDictionary(p => p.Item1, p => p.Value));

        ProposalEvaluation.Variant Modify(string name, string meaning, Func<string, string, decimal, decimal?> change)
        {
            var values = new Dictionary<(string Exercise, string Group), decimal>();
            foreach (var (key, value) in legacy.Values) values[key] = change(key.Exercise, key.Group, value) ?? value;
            return new(name, meaning, values);
        }
        bool Secondary(string exercise, string group) => byIdA.TryGetValue(exercise, out var c) && Enum.TryParse<TrainingMuscleGroup>(group, out var g) && !c.PrimaryMuscleGroups.Contains(g);
        bool Arm(string group) => group is "Biceps" or "Triceps";

        var specs = new List<(string Name, string Meaning, ProposalEvaluation.Variant Set)>
        {
            ("A current", "the legacy numbers read by the legacy accounting", legacy),
            ("R real capture", "the capture of configuration 1 with its explicit zeros: the same plans are expected", capture),
            ("B F12.17 destination", "the 11 relations without a magnitude carry no number", bSet),
            ("C transition", "A's numbers with the 11 marked as fallback: A's plans by construction", legacy),
            ("D pulldown at trial ratio", "A with the biceps credit of the lat pulldown at the ratio its direct trial found (1.0): a candidate under review, not adopted",
                Modify("D", "pulldown", (e, g, v) => g == "Biceps" && PulldownDirect.Contains(e) ? 1.0m : null)),
            ("S1 arm secondary x 0", "stress: the secondary credit of biceps and triceps removed", Modify("S1", "arm secondary zero", (e, g, v) => Arm(g) && Secondary(e, g) ? 0m : null)),
            ("S2 arm secondary x 0.5", "stress: the secondary credit of biceps and triceps halved", Modify("S2", "arm secondary half", (e, g, v) => Arm(g) && Secondary(e, g) ? v * 0.5m : null)),
            ("S3 pulldown family 1.0", "stress: the biceps credit of the whole pulldown family (extrapolated from the one trial) at 1.0", Modify("S3", "pulldown family", (e, g, v) => g == "Biceps" && PulldownFamily.Contains(e) ? 1.0m : null)),
        };

        var variants = new List<Variant>();
        foreach (var (name, meaning, set) in specs)
        {
            var run = ReferenceEquals(set, legacy) ? runA : ProposalEvaluation.Build(set); var byId = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            variants.Add(new(name, meaning, set, run, scenarios.Select(s => ProposalEvaluation.Facts(s, run.Candidates, byId)).ToList()));
        }
        var baseline = variants[0];
        string Hash(ProposalEvaluation.Variant v) => DecimalContributionStudy.ContributionSetOf(ProposalEvaluation.Build(v).Items).Hash()[..16];

        // ---- accounting of the weekly volume in the legacy units, for every plan of a variant
        var targetsOf = scenarios.Select(s => TrainingProgramVolumeAllocator.GetWeeklyTargets(s.Profile.Goal, s.Profile.Experience, null, Math.Max(1, s.Profile.TrainingDays.Count), s.Profile.MaxSessionMinutes)).ToList();
        var toleranceOf = scenarios.Select(s => TrainingProgramVolumeAllocator.DefaultTargetTolerance(s.Profile.Experience)).ToList();
        var configurable = TrainingMusclePriorityPlanner.Configurable;

        double Eff(ProposalEvaluation.PlanFacts f, TrainingMuscleGroup g, Func<string, decimal> credit) =>
            f.Exercises.Sum(e => e.Sets / (double)Math.Max(1, f.Weeks) * (double)credit(e.ExerciseId));
        decimal CoefOf(string exercise, TrainingMuscleGroup g) => coefA.TryGetValue(exercise, out var m) && m.TryGetValue(g, out var c) ? c : 0m;

        // The three readings of the arm volume over the same plans: the legacy one, direct sets only, and direct plus the secondary credit that is a reasoned estimate.
        var reasoned = fx.Model.Relations.Where(r => r.Resolution is MagnitudeResolution.ReasonedEstimate or MagnitudeResolution.Quantified).Select(r => (r.ExerciseId, r.Muscle)).ToHashSet();
        string Reading(string name) => name;

        Totals Measure(Variant v, string accounting, TrainingMuscleGroup? only = null)
        {
            double eff = 0, direct = 0, secondary = 0, shared = 0, met = 0, iso = 0, share = 0, cov = 0; var zero = 0; var unmet = 0; var n = 0; var armCells = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var f = v.Plans[i]; if (f is null) continue; n++;
                var perMuscle = new Dictionary<TrainingMuscleGroup, double>();
                foreach (var g in configurable) perMuscle[g] = Eff(f, g, e => CoefOf(e, g));
                cov += perMuscle.Count(p => p.Value >= 1.0);
                foreach (var (g, t) in targetsOf[i].Where(t => t.Value > 0m)) if (perMuscle.GetValueOrDefault(g) < (double)(t - toleranceOf[i])) unmet++;
                foreach (var g in new[] { TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps }.Where(x => only is null || x == only))
                {
                    armCells++;
                    double d = 0, dEff = 0, sEff = 0, sh = 0; var isolation = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var e in f.Exercises)
                    {
                        var wk = e.Sets / (double)Math.Max(1, f.Weeks); var c = CoefOf(e.ExerciseId, g); if (c <= 0m) continue;
                        if (!byIdA.TryGetValue(e.ExerciseId, out var cand)) continue;
                        if (cand.PrimaryMuscleGroups.Contains(g)) { d += wk; dEff += wk * (double)c; if (cand.PrimaryMuscleGroups.Count == 1) isolation.Add(e.ExerciseId); }
                        else
                        {
                            var counted = accounting == "direct only" ? 0m : accounting == "direct + reasoned" ? (reasoned.Contains((e.ExerciseId, g.ToString())) ? c : 0m) : c;
                            sEff += wk * (double)counted;
                            if (counted > 0m && cand.PrimaryMuscleGroups.Any(p => configurable.Contains(p) && p != g)) sh += wk;
                        }
                    }
                    var total = dEff + sEff; eff += total; direct += d; secondary += sEff; shared += sh; iso += isolation.Count; share += total == 0 ? 0 : sEff / total;
                    if (d == 0) zero++;
                    if (total >= (double)(targetsOf[i].GetValueOrDefault(g) - toleranceOf[i])) met++;
                }
                _ = armCells;
            }
            var m = Math.Max(1, n) * (only is null ? 2.0 : 1.0);
            return new Totals(eff / m, direct / m, secondary / m, shared / m, 100.0 * met / m, zero, iso / m, 100.0 * share / m, cov / Math.Max(1, n), unmet);
        }

        // ---- plan differences against A
        string Diff(Variant v, out int dPlan, out int dSel, out int added, out int removed, out int unexplained, out int fail, int? goalFilter = null)
        {
            dPlan = dSel = added = removed = unexplained = fail = 0;
            var touched = v.Set.Values.Where(p => baseline.Set.Values.TryGetValue(p.Key, out var b) && b != p.Value).Select(p => p.Key.Exercise).ToHashSet(StringComparer.Ordinal);
            for (var i = 0; i < scenarios.Count; i++)
            {
                if (goalFilter is { } g && (int)scenarios[i].Profile.Goal != g) continue;
                var f = v.Plans[i]; var b = baseline.Plans[i];
                if (f is null || b is null) { fail++; continue; }
                var idsF = f.Exercises.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal); var idsB = b.Exercises.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
                if (f.Key != b.Key) { dPlan++; if (!idsF.Overlaps(touched) && !idsB.Overlaps(touched)) unexplained++; }
                if (f.ExerciseKey != b.ExerciseKey) dSel++;
                added += idsF.Except(idsB).Count(); removed += idsB.Except(idsF).Count();
            }
            return "";
        }

        var sb = new StringBuilder();
        sb.AppendLine("INTEGRATED MODEL EVALUATION V12 (F12.18): real generator, 134 scenarios; the candidate layer is inert and nothing is approved, published, sealed or activated");
        sb.AppendLine($"scenarios={scenarios.Count}; numeric sets: A {Hash(legacy)}, real capture {w.NumericHash[..16]} (A plus {w.Numeric.Values.Sum(p => p.Value.Count(q => q.Value == 0m))} explicit zeros), B {Hash(bSet)}");
        sb.AppendLine();
        sb.AppendLine("PLANS AGAINST A. dPlan = plans that differ; dSel = plans whose exercise selection differs; unexpl = plans that differ with no exercise whose number changed in the plan before or after");
        sb.AppendLine($"{"variant",-28}{"dPlan",6}{"dSel",6}{"added",7}{"removed",9}{"unexpl",8}{"fail",6}   dPlan Hypertrophy/Strength");
        foreach (var v in variants)
        {
            Diff(v, out var p, out var s, out var a, out var r, out var u, out var f);
            Diff(v, out var ph, out _, out _, out _, out _, out _, (int)TrainingGoal.Hypertrophy); Diff(v, out var ps, out _, out _, out _, out _, out _, (int)TrainingGoal.Strength);
            sb.AppendLine($"{v.Name,-28}{p,6}{s,6}{a,7}{r,9}{u,8}{f,6}   {ph}/{ps}");
        }
        sb.AppendLine("A, R, C are one numeric set read three ways and must give A's plans; D is the pulldown credit; S1 to S3 are stress tests. B is the F12.17 destination.");
        sb.AppendLine();

        sb.AppendLine("WEEKLY VOLUME, ALL MUSCLES, IN THE LEGACY UNITS (what the plan gives under the accounting in force); cover = muscles with at least 1 effective set; unmet = muscle-plans below target minus tolerance, summed over 134");
        sb.AppendLine($"{"variant",-28}{"cover",8}{"unmet",8}");
        foreach (var v in variants) { var t = Measure(v, "legacy"); sb.AppendLine($"{v.Name,-28}{F(t.Coverage),8}{t.Unmet,8}"); }
        sb.AppendLine();

        sb.AppendLine("ELBOW FLEXORS AND EXTENSORS (biceps and triceps), per plan and per muscle, mean over the plans; sets per week. Volume read by the legacy accounting unless the column says otherwise");
        sb.AppendLine("eff = effective sets; direct = sets of exercises where the muscle is a primary; second = effective sets credited through a secondary role; shared = sets credited to the muscle that also count for another muscle's");
        sb.AppendLine("target; sec% = share of the effective volume that is secondary; met% = cells at or above target minus tolerance; zeroD = muscle-plans without a single direct set; iso = isolation exercises in the plan");
        sb.AppendLine($"{"variant",-28}{"eff",7}{"direct",8}{"second",8}{"shared",8}{"sec%",7}{"met%",7}{"zeroD",7}{"iso",6}");
        foreach (var v in variants) { var t = Measure(v, "legacy"); sb.AppendLine($"{v.Name,-28}{F(t.Eff),7}{F(t.Direct),8}{F(t.Secondary),8}{F(t.Shared),8}{F(t.SecondaryShare),7}{F(t.Met),7}{t.ZeroDirect,7}{F(t.Isolation),6}"); }
        sb.AppendLine();

        sb.AppendLine("BY MUSCLE (the same columns, set A and the two stress tests that move the secondary credit)");
        sb.AppendLine($"{"variant",-28}{"muscle",-9}{"eff",7}{"direct",8}{"second",8}{"sec%",7}{"met%",7}{"zeroD",7}");
        foreach (var v in variants.Where(v => v.Name.StartsWith("A ", StringComparison.Ordinal) || v.Name.StartsWith("S1", StringComparison.Ordinal) || v.Name.StartsWith("S2", StringComparison.Ordinal)))
            foreach (var g in new[] { TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps })
            { var t = Measure(v, "legacy", g); sb.AppendLine($"{v.Name,-28}{g,-9}{F(t.Eff),7}{F(t.Direct),8}{F(t.Secondary),8}{F(t.SecondaryShare),7}{F(t.Met),7}{t.ZeroDirect,7}"); }
        sb.AppendLine();

        sb.AppendLine("THREE READINGS OF THE SAME PLANS (set A): the legacy accounting, direct sets only, and direct plus the secondary credit that is a reasoned estimate. The ratio is what a target in the unit would have to be");
        sb.AppendLine("multiplied by to demand the same of the same plans: it is a continuity figure for the reporting unit, not a physiological target");
        sb.AppendLine($"{"reading",-22}{"eff",7}{"second",8}{"met%",7}{"ratio to legacy",17}");
        var legacyTotals = Measure(baseline, "legacy");
        foreach (var reading in new[] { "legacy", "direct + reasoned", "direct only" })
        {
            var t = Measure(baseline, reading);
            sb.AppendLine($"{Reading(reading),-22}{F(t.Eff),7}{F(t.Secondary),8}{F(t.Met),7}{F(legacyTotals.Eff == 0 ? 0 : t.Eff / legacyTotals.Eff),17}");
        }
        sb.AppendLine();

        // ---- the exercises that carry the secondary credit, with the evidence the registry has for each family
        sb.AppendLine("WHAT CARRIES THE SECONDARY CREDIT (set A; relations with a number, secondary role; the evidence the registry records for the relation)");
        sb.AppendLine($"{"muscle",-9}{"family",-22}{"relations",10}{"value min-max",15}{"reasoned",10}{"direct evidence",17}{"indirect",10}");
        foreach (var muscle in new[] { "Biceps", "Triceps" })
        {
            var rows = fx.Model.Relations.Where(r => r.Muscle == muscle && r.Magnitude is { Value: > 0m } && Secondary(r.ExerciseId, muscle)).ToList();
            string FamilyOf(string id) => id.Contains("pulldown", StringComparison.Ordinal) || id.Contains("pull-up", StringComparison.Ordinal) || id.Contains("chin", StringComparison.Ordinal) ? "pulldowns and pull-ups"
                : id.Contains("row", StringComparison.Ordinal) ? "rows" : id.Contains("dip", StringComparison.Ordinal) ? "dips" : id.Contains("press", StringComparison.Ordinal) || id.Contains("push-up", StringComparison.Ordinal) ? "presses and push-ups" : "other";
            foreach (var g in rows.GroupBy(r => FamilyOf(r.ExerciseId)).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var ev = g.Select(r => fx.Input.Evidence.GetValueOrDefault((r.ExerciseId, r.Muscle))).ToList();
                sb.AppendLine($"{muscle,-9}{g.Key,-22}{g.Count(),10}{g.Min(r => r.Magnitude!.Value).ToString("0.0", CultureInfo.InvariantCulture) + "-" + g.Max(r => r.Magnitude!.Value).ToString("0.0", CultureInfo.InvariantCulture),15}{g.Count(r => r.Resolution == MagnitudeResolution.ReasonedEstimate),10}{ev.Count(e => e?.Kind == EvidenceKind.DirectHypertrophy),17}{ev.Count(e => e?.Kind == EvidenceKind.Biomechanical),10}");
            }
        }
        sb.AppendLine("The families are the ones that carry the credit; inside a family the relations are not assumed equal: the table above says how many of them rest on a direct comparison, a reasoned estimate or an inherited number.");
        sb.AppendLine();

        sb.AppendLine("TRANSITION FROM C TO B (conditions that can be checked; the transition is complete only when every one is ready)");
        var facts = TransitionFacts(w);
        var criteria = TransitionAssessment.Evaluate(facts.Consumers, false, facts.Reproducible, false, facts.HistoricalCompatible, true, false);
        foreach (var c in criteria) sb.AppendLine($"{c.Id}  {c.State,-12}{c.Description}: {c.Evidence}");
        sb.AppendLine($"transition complete: {TransitionAssessment.Complete(criteria)}");
        sb.AppendLine($"{"consumer",-44}{"reads",-30}admits 'participates, not estimated'");
        foreach (var c in facts.Consumers) sb.AppendLine($"{c.Consumer,-44}{c.Reads,-30}{(c.AdmitsParticipatesNotEstimated ? "yes" : "no")}");
        sb.AppendLine();

        sb.AppendLine("sha256 of this report without this line: " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString().ReplaceLineEndings("\n")))).ToLowerInvariant()[..16]);
        return sb.ToString().ReplaceLineEndings("\n");
    }

    /// <summary>The files that read the stimulus of an exercise for a muscle. Each is checked for any use of the vocabulary of the candidate layer: none has it, so none admits the state.</summary>
    internal static readonly string[] ConsumerFiles =
    [
        "src/Trazo.Training/Engine/TrainingProgramGenerator.cs", "src/Trazo.Training/Engine/TrainingProgramGenerator.NeedSlots.cs", "src/Trazo.Training/Engine/TrainingProgramVolumeAllocator.cs",
        "src/Trazo.Training/Engine/TrainingMuscleFeedbackMapper.cs", "src/Trazo.Application/Planning/RecoveryAdvisor.cs", "src/Trazo.Application/Planning/LoadMetrics.cs",
        "src/Trazo.Application/Planning/ExerciseCandidateMapper.cs", "src/Trazo.Application/Catalog/ExerciseContributionKeeper.cs"
    ];

    private static readonly string[] Roles =
    [
        "generation (selection and series)", "generation (need slots)", "weekly targets and balancing", "adaptation and learning from feedback", "recovery", "statistics (load metrics)",
        "catalogue to candidate mapping", "contribution keeper"
    ];

    internal sealed record TransitionData(IReadOnlyList<ConsumerReadiness> Consumers, bool Reproducible, bool HistoricalCompatible);

    internal static TransitionData TransitionFacts(ManifestFixture.World w)
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var consumers = new List<ConsumerReadiness>();
        for (var i = 0; i < ConsumerFiles.Length; i++)
        {
            var text = File.ReadAllText(Path.Combine(root, ConsumerFiles[i]));
            var knows = text.Contains("MagnitudeResolution", StringComparison.Ordinal) || text.Contains("ParticipationOnly", StringComparison.Ordinal) || text.Contains("Trazo.Training.Calibration", StringComparison.Ordinal);
            consumers.Add(new ConsumerReadiness(Roles[i], "a number per muscle (decimal)", knows, false, ConsumerFiles[i]));
        }
        var legacyRelations = w.Shadow.Legacy.Values.Where(p => p.Value > 0m).Select(p => LegacyContributionAdapter.FromLegacy(p.Key.Exercise, p.Key.Group, p.Value, p.Value >= 1m)!).ToList();
        var back = new RelationEstimateSet(legacyRelations, []).Projection();
        var reproducible = w.Shadow.Legacy.Values.Where(p => p.Value > 0m).All(p => back.TryGetValue(p.Key.Exercise, out var m) && m.TryGetValue(p.Key.Group, out var v) && v == p.Value);
        var compatible = IntegratedConfigReader.Read(w.Legacy, w.Source()) is { Mode: ReadingMode.LegacyNumericOnly, Numeric: { } n } && n.Hash == w.NumericHash;
        return new TransitionData(consumers, reproducible, compatible);
    }
}

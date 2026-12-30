using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The decimal coefficient proposal (docs/decimal-contributions/proposal) measured with the real generator on the 134 scenarios of the study. Five variants, built from the proposal records and nothing else:
/// A the legacy set, B the rule's own proposal (the conservative one), C every reference value of 2026-12-20 (the complete one, which the foundation does not allow), D the reference value only where the foundation
/// is sufficient, E the same values as D with the inherited relations marked provisional (it is D plus provenance). Nothing is approved; the variants are experiments, never candidates for activation.
/// </summary>
internal static class ProposalEvaluation
{
    internal sealed record Variant(string Name, string Meaning, IReadOnlyDictionary<(string Exercise, string Group), decimal> Values);

    internal sealed record Run(IReadOnlyList<ExerciseCatalogItem> Items, IReadOnlyCollection<TrainingExerciseCandidate> Candidates, IReadOnlyDictionary<string, IReadOnlyDictionary<TrainingMuscleGroup, decimal>> Coefficients);

    internal sealed record PlanFacts(string Key, string ExerciseKey, int Hinges, int HamstringPrimary, int Accessories, int SupersetPairs, IReadOnlyList<TrainingExercisePrescription> Exercises, int Weeks);

    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string F1(decimal v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    internal static (List<RelationRecord> Records, List<Variant> Variants) Load(int registryVersion = 3)
    {
        // Edition 1 of the evaluation was built on registry version 3 and stays reproducible from the copy kept in the repository.
        var reg = EvidenceRegistryData.LoadVersion(registryVersion);
        var set = ProposalSet.Derive(reg);
        var records = DecimalCoefficientProposal.Build(reg, set);
        var legacy = records.Where(r => r.LegacyValue is not null).ToDictionary(r => (r.ExerciseId, r.Group), r => r.LegacyValue!.Value);
        IReadOnlyDictionary<(string, string), decimal> Make(Func<RelationRecord, decimal?> pick)
        {
            var values = new Dictionary<(string, string), decimal>(legacy);
            foreach (var r in records)
                if (pick(r) is { } v && r.Status != nameof(RelationStatus.NotEvaluable)) values[(r.ExerciseId, r.Group)] = v;
            return values;
        }
        var variants = new List<Variant>
        {
            new("A legacy", "set 1 as it is (0, 0.5, 1)", Make(_ => null)),
            new("B conservative", "the rule's own proposal (foundation Solid or Reasonable and legacy outside the plausible range)", Make(r => r.Status == nameof(RelationStatus.ProposedNew) ? r.ProposedValue : null)),
            new("C complete", "every reference value of 2026-12-20, including relations the foundation does not allow and new relations", Make(r => r.ReferenceValue)),
            new("D sufficient only", "the reference value only where the foundation is Solid or Reasonable (and keeps the class)", Make(r => r.SufficientOnlyValue != r.LegacyValue ? r.SufficientOnlyValue : null)),
            new("E D with provenance", "the values of D; every inherited relation without sufficient evidence is marked provisional in the provenance", Make(r => r.SufficientOnlyValue != r.LegacyValue ? r.SufficientOnlyValue : null))
        };
        return (records, variants);
    }

    /// <summary>The variant read as the engine reads a set: rows of the variant on a copy of the catalog (the set is the source of truth).</summary>
    internal static Run Build(Variant variant, bool onlyListed = false)
    {
        var items = DecimalContributionStudy.Copy();
        foreach (var item in items)
        {
            foreach (var group in item.MuscleContributions.Keys.ToList())
                if (variant.Values.TryGetValue((item.Id, group), out var v)) item.MuscleContributions[group] = v;
            // A relation the catalog does not have yet: a row of the set (read by V-X). With onlyListed it is dropped, which is what the code before V-X would read.
            foreach (var ((exercise, group), value) in variant.Values)
                if (exercise == item.Id && !item.MuscleContributions.ContainsKey(group) && value > 0m
                    && (!onlyListed || item.PrimaryMuscles.Contains(group) || item.EffectiveSecondaryMuscles.Contains(group)))
                    item.MuscleContributions[group] = value;
            if (onlyListed)
                foreach (var group in item.MuscleContributions.Keys.ToList())
                    if (!item.PrimaryMuscles.Contains(group) && !item.EffectiveSecondaryMuscles.Contains(group) && item.MuscleContributions[group] > 0m)
                        item.MuscleContributions[group] = 0m;
        }
        var world = DecimalContributionStudy.Make(variant.Name, variant.Meaning, items);
        return new Run(items, world.Candidates, DecimalContributionStudy.Coefficients(world));
    }

    internal static PlanFacts? Facts(SeqScenario scenario, IReadOnlyCollection<TrainingExerciseCandidate> candidates, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId)
    {
        var generation = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), candidates, rulesBeforeSpecificity: true);
        if (!generation.Succeeded) return null;
        var sessions = generation.Sessions.Select(s => (s.WeekNumber, Exercises: PrescriptionJson.Read(s.PrescriptionJson), Supersets: PrescriptionJson.Supersets(s.PrescriptionJson).Count)).ToList();
        var key = string.Join("|", sessions.Select(s => s.WeekNumber + ":" + string.Join(",", s.Exercises.Select(e => e.ExerciseId + "x" + e.Sets))));
        var exerciseKey = string.Join("|", sessions.Select(s => string.Join(",", s.Exercises.Select(e => e.ExerciseId))));
        var all = sessions.SelectMany(s => s.Exercises).ToList();
        return new PlanFacts(key, exerciseKey,
            all.Count(e => byId.TryGetValue(e.ExerciseId, out var c) && c.MovementPattern == TrainingMovementPattern.Hinge),
            all.Count(e => e.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings)),
            all.Count(e => byId.TryGetValue(e.ExerciseId, out var c2) && c2.MovementPattern == TrainingMovementPattern.Accessory),
            sessions.Sum(s => s.Supersets), all, Math.Max(1, sessions.Select(s => s.WeekNumber).Distinct().Count()));
    }

    internal static Dictionary<string, decimal> WeeklyVolume(IReadOnlyList<TrainingExercisePrescription> exercises, int weeks, IReadOnlyDictionary<string, IReadOnlyDictionary<TrainingMuscleGroup, decimal>> coefficients)
    {
        var total = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var e in exercises)
            foreach (var (muscle, c) in coefficients[e.ExerciseId])
                total[muscle.ToString()] = total.GetValueOrDefault(muscle.ToString()) + e.Sets * c;
        return total.ToDictionary(p => p.Key, p => p.Value / Math.Max(1, weeks), StringComparer.Ordinal);
    }

    private static string? cached;
    public static string Report() => cached ??= ReportCore();

    private static string ReportCore()
    {
        var (records, variants) = Load();
        var scenarios = SeqRunner.Battery().ToList();
        var a = Build(variants[0]);
        var byId = a.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var sb = new StringBuilder();
        sb.AppendLine("DECIMAL COEFFICIENT PROPOSAL: evaluation with the real generator (experimental values; nothing approved, published, sealed or activated)");
        sb.AppendLine($"scenarios={scenarios.Count} relations={records.Count} variants={variants.Count}");
        sb.AppendLine("A legacy set 1 | B the rule's proposal | C every 2026-12-20 reference value | D reference value only where the foundation is sufficient | E the values of D with provenance (inherited relations marked provisional)");
        sb.AppendLine();
        sb.AppendLine($"{"variant",-22}{"changed",8}{"dPlan",7}{"dSel",6}{"fail",6}{"eff/wk",8}{"cover",7}{"hinge",7}{"hamPri",7}{"access",7}{"superset",9}{"dStats",8}");
        var baseline = scenarios.Select(s => Facts(s, a.Candidates, byId)).ToList();
        var baselineVolume = baseline.Select(f => f is null ? null : WeeklyVolume(f.Exercises, f.Weeks, a.Coefficients)).ToList();
        var baselineMean = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var v in baselineVolume.Where(v => v is not null))
            foreach (var (m, x) in v!) baselineMean[m] = baselineMean.GetValueOrDefault(m) + x / baselineVolume.Count(z => z is not null);
        var detail = new StringBuilder();
        var setHashes = new List<string>();
        string? lastRow = null, lastDetail = null;
        foreach (var v in variants)
        {
            // E has the values of D (its set hash is compared below): its row and its detail are D's, not a second run of the same plans.
            if (v.Name.StartsWith("E ", StringComparison.Ordinal)) { setHashes.Add(DecimalContributionStudy.ContributionSetOf(Build(v).Items).Hash()); sb.AppendLine($"{v.Name,-22}" + lastRow![22..]); detail.Append($"{v.Name}:" + lastDetail![lastDetail.IndexOf(':')..]); continue; }
            var run = Build(v);
            var changed = v.Values.Count(p => a.Items.Any(i => i.Id == p.Key.Exercise && i.MuscleContributions.GetValueOrDefault(p.Key.Group, 0m) != p.Value));
            setHashes.Add(DecimalContributionStudy.ContributionSetOf(run.Items).Hash());
            var runById = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            int dPlan = 0, dSel = 0, fail = 0, used = 0; double eff = 0, cover = 0, hinge = 0, ham = 0, access = 0, sup = 0, dStats = 0;
            var perMuscle = new Dictionary<string, decimal>(StringComparer.Ordinal);
            for (var i = 0; i < scenarios.Count; i++)
            {
                var facts = Facts(scenarios[i], run.Candidates, runById);
                if (facts is null) { fail++; if (baseline[i] is not null) dPlan++; continue; }
                if (baseline[i] is null || facts.Key != baseline[i]!.Key) dPlan++;
                if (baseline[i] is null || facts.ExerciseKey != baseline[i]!.ExerciseKey) dSel++;
                used++;
                var volume = WeeklyVolume(facts.Exercises, facts.Weeks, run.Coefficients);
                eff += (double)volume.Values.Sum(); cover += volume.Count(p => p.Value > 0m);
                foreach (var (m, x) in volume) perMuscle[m] = perMuscle.GetValueOrDefault(m) + x;
                hinge += facts.Hinges; ham += facts.HamstringPrimary; access += facts.Accessories; sup += facts.SupersetPairs;
                // The statistics: the plan of A re-read with the variant's coefficients (the same workouts, another set).
                if (baseline[i] is { } basePlan)
                {
                    var read = WeeklyVolume(basePlan.Exercises, basePlan.Weeks, run.Coefficients);
                    dStats += (double)(read.Values.Sum() - baselineVolume[i]!.Values.Sum());
                }
            }
            sb.AppendLine($"{v.Name,-22}{changed,8}{dPlan,7}{dSel,6}{fail,6}{F(eff / used),8}{F(cover / used),7}{F(hinge / used),7}{F(ham / used),7}{F(access / used),7}{F(sup / used),9}{F(dStats / used),8}");
            lastRow = $"{v.Name,-22}{changed,8}{dPlan,7}{dSel,6}{fail,6}{F(eff / used),8}{F(cover / used),7}{F(hinge / used),7}{F(ham / used),7}{F(access / used),7}{F(sup / used),9}{F(dStats / used),8}";
            var detailStart = detail.Length;
            detail.AppendLine($"{v.Name}: per-muscle mean effective sets per week (variant, plan generated with it) against A:");
            foreach (var m in perMuscle.Keys.Union(baselineMean.Keys).OrderBy(k => k, StringComparer.Ordinal))
            {
                var fromBase = baselineMean.GetValueOrDefault(m);
                var here = perMuscle.GetValueOrDefault(m) / used;
                if (Math.Abs((double)here - (double)fromBase) >= 0.005) detail.AppendLine($"   {m,-14}{F((double)fromBase),8} -> {F((double)here),8}");
            }
            lastDetail = detail.ToString(detailStart, detail.Length - detailStart);
        }
        sb.AppendLine();
        sb.AppendLine("candidate level (what the selector can choose from, independent of the scenarios):");
        sb.AppendLine($"{"variant",-22}{"superset pairs",15}{"hinge ham>=1",14}{"hinge ham>=.5",15}{"counted/ex",12}");
        foreach (var v in variants.Take(4))
        {
            var run = Build(v);
            var cands = run.Candidates.ToList();
            var pairs = 0;
            for (var x = 0; x < cands.Count; x++)
                for (var y = x + 1; y < cands.Count; y++)
                    if (TrainingSupersetPairing.Rank(cands[x], cands[y]) is not null) pairs++;
            var hinges = cands.Where(c => c.MovementPattern == TrainingMovementPattern.Hinge).ToList();
            sb.AppendLine($"{v.Name,-22}{pairs,15}{hinges.Count(c => c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= 1m),14}{hinges.Count(c => c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= TrainingStimulus.Indirect),15}{F(cands.Average(c => c.Contributions().Count)),12}");
        }
        sb.AppendLine("columns: changed = relations whose value differs from A; dPlan/dSel = plans (of 134) that differ from A in sets or only in the selection of exercises; fail = scenarios that no longer generate;");
        sb.AppendLine("eff/wk, cover, hinge, hamPri, access, superset = means per plan (effective sets per week, muscles with work, hinge exercises, exercises with the hamstrings as primary, accessory-pattern exercises, superset pairs);");
        sb.AppendLine("dStats = the change in effective sets per week when the plans of A are READ with the variant's coefficients (the same workouts, another set): what the statistics would say if the variant were in force for them.");
        sb.AppendLine();
        sb.AppendLine("EXPOSURE: scenarios (of 134) whose plan of A contains an exercise the variant changes a relation of");
        foreach (var v in variants.Skip(1).Take(3))
        {
            var touched = v.Values.Where(p => a.Items.Any(i => i.Id == p.Key.Exercise && i.MuscleContributions.GetValueOrDefault(p.Key.Group, 0m) != p.Value)).Select(p => p.Key.Exercise).ToHashSet(StringComparer.Ordinal);
            sb.AppendLine($"   {v.Name,-22}exercises touched={touched.Count,4} scenarios exposed={baseline.Count(f => f is not null && f.Exercises.Any(e => touched.Contains(e.ExerciseId))),4}");
        }
        sb.AppendLine();
        sb.Append(detail);
        sb.AppendLine();

        // Coefficient effect against V-X effect: the same variants with the relations no list names dropped (what the code before V-X would read).
        sb.AppendLine("COEFFICIENT EFFECT AND V-X EFFECT (plans of 134 that differ)");
        sb.AppendLine($"{"variant",-22}{"vs A",6}{"listed only vs A",18}{"V-X effect",12}");
        foreach (var v in variants.Skip(1))
        {
            var full = Build(v); var listed = Build(v, onlyListed: true);
            var fullById = full.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal); var listedById = listed.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            int dFull = 0, dListed = 0, dVx = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var k1 = Facts(scenarios[i], full.Candidates, fullById)?.Key ?? "none";
                var k2 = Facts(scenarios[i], listed.Candidates, listedById)?.Key ?? "none";
                var k0 = baseline[i]?.Key ?? "none";
                if (k1 != k0) dFull++; if (k2 != k0) dListed++; if (k1 != k2) dVx++;
            }
            sb.AppendLine($"{v.Name,-22}{dFull,6}{dListed,18}{dVx,12}");
        }
        sb.AppendLine("reading: 'listed only' is the same variant with every relation no catalog list names dropped, which is what the code before V-X would have read; V-X effect = plans that differ between the two readings of the same values.");
        sb.AppendLine();

        // Where the plans changed, which relations changed.
        sb.AppendLine("RELATIONS THAT CHANGE (value in A -> B/C/D)");
        var bands = records.Where(r => r.Status != nameof(RelationStatus.NotEvaluable)).GroupBy(r => (From: BandOf(r.LegacyValue), To: BandOf(r.ReferenceValue))).Where(g => g.Key.From != g.Key.To).OrderBy(g => g.Key.From + g.Key.To, StringComparer.Ordinal);
        sb.AppendLine("band crossings of the complete variant C (relations whose reading band changes; hypertrophy is not claimed):");
        foreach (var g in bands) sb.AppendLine($"   {g.Key.From,-10} -> {g.Key.To,-10}{g.Count(),5}");
        sb.AppendLine($"relations of C that start or stop counting (participation): starts={records.Count(r => (r.LegacyValue ?? 0m) == 0m && (r.ReferenceValue ?? 0m) > 0m && r.Status != nameof(RelationStatus.NotEvaluable))} stops={records.Count(r => (r.LegacyValue ?? 0m) > 0m && (r.ReferenceValue ?? 0m) == 0m && r.Status != nameof(RelationStatus.NotEvaluable))}");
        sb.AppendLine();
        var same = setHashes[3] == setHashes[4];
        sb.AppendLine($"E equals D in content: {same} (set hash {setHashes[3][..16]}); A hash {setHashes[0][..16]}, B {setHashes[1][..16]}, C {setHashes[2][..16]}");
        sb.AppendLine("history: a workout is read with the configuration it was made under (F10) and a block keeps the coefficients it was planned with, so none of the variants changes a recorded workout or a stored prescription; the dStats column is what a RECALCULATION would say, never what a stored record says.");
        sb.AppendLine("Limits: a simulation of the selector and of the counting on synthetic scenarios; a larger cover or volume is not a demonstrated hypertrophy benefit; the variants are experiments, none is a candidate for activation and none is approved.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }

    private static string BandOf(decimal? v) => v is null ? "(none)" : v == 0m ? "zero" : v < 0.5m ? "small" : v < 0.7m ? "relevant" : "principal";
}

public sealed class ProposalEvaluationTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "EVALUATION-ABCDE.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = ProposalEvaluation.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_PROPOSALEVAL_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-ABCDE.txt is missing: run once with TRAZO_PROPOSALEVAL_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void ETakesTheValuesOfDAndTheLegacyVariantMovesNothing()
    {
        var text = ProposalEvaluation.Report();
        Assert.Contains("E equals D in content: True", text);
        var line = text.Split('\n').First(l => l.StartsWith("A legacy", StringComparison.Ordinal) && !l.Contains('|'));
        Assert.Equal("0", line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[3]);       // A against A changes no plan
    }
}

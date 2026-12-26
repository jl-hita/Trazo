using System.Globalization;
using System.Text;
using Trazo.Training.Calibration;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Builds the input of the shadow consumer from the data that already exists (registry version 10, edition 8, the legacy numeric set, the catalogue seed, the candidate cells) and writes the reports of the tenth round
/// (F12.17): the catalogue-wide shadow table, the comparison of the synergist rules, the audits of the references, of the 14 inherited values and of the 11 relations without a magnitude. The evaluator itself lives in
/// the candidate layer of the product project; this file only feeds it.
/// </summary>
internal static class ShadowFixture
{
    internal sealed record Fixture(
        IntegratedModel.Built Model, ShadowInput Input, ShadowReport Report, ProposalEvaluation.Variant Legacy, string NumericHash, StimulusEstimates.SeedExercise[] Catalog);

    private static Fixture? cached;
    internal static Fixture Get() => cached ??= Build();

    internal static EvidenceKind KindOf(string evidenceType) =>
        evidenceType.StartsWith("Direct hypertrophy", StringComparison.Ordinal) ? EvidenceKind.DirectHypertrophy
        : evidenceType.StartsWith("Direct on a non-hypertrophy", StringComparison.Ordinal) ? EvidenceKind.Emg
        : evidenceType.StartsWith("Indirect", StringComparison.Ordinal) ? EvidenceKind.Biomechanical
        : evidenceType.StartsWith("Reasoned", StringComparison.Ordinal) ? EvidenceKind.AnatomicalInference
        : evidenceType.StartsWith("Linked", StringComparison.Ordinal) ? EvidenceKind.ProvisionalJudgement
        : EvidenceKind.Insufficient;

    private static Fixture Build()
    {
        var model = IntegratedModel.Build();
        var (_, variants) = ProposalEvaluation.Load(10);
        var legacy = variants[0];
        var numeric = legacy.Values.Where(p => p.Value > 0m).GroupBy(p => p.Key.Exercise, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyDictionary<string, decimal>)g.ToDictionary(p => p.Key.Group, p => p.Value, StringComparer.Ordinal), StringComparer.Ordinal);
        var hash = DecimalContributionStudy.ContributionSetOf(ProposalEvaluation.Build(legacy).Items).Hash();
        var audit = model.Audit;
        var evidence = new Dictionary<(string, string), ShadowEvidence>();
        foreach (var r in audit.Rows)
            evidence[(r.ExerciseId, r.Group)] = new ShadowEvidence(KindOf(r.EvidenceType), r.Foundation, r.Confidence, r.State, r.EvidenceType);
        foreach (var z in audit.V2.Zeros)
            evidence[(z.ExerciseId, z.Group)] = z.Category switch
            {
                "MarginalIndicatedNoneAssigned" => new ShadowEvidence(EvidenceKind.ProvisionalJudgement, z.Foundation, "-", "-", "registry class Marginal, inference " + z.InferenceId),
                "NoContribution" => new ShadowEvidence(EvidenceKind.AnatomicalInference, z.Foundation, "-", "-", "reasoned no participation, inference " + z.InferenceId),
                _ => new ShadowEvidence(EvidenceKind.Insufficient, z.Foundation, "-", "-", "not evaluated")
            };
        var companion = new RelationEstimateSet(model.Relations, model.References, hash);
        var catalogue = audit.V2.Catalog.OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
        var input = new ShadowInput("catalogue-seed-155", RelationEstimateSet.SchemaId, catalogue.Select(c => new ShadowCatalogEntry(c.Id, c.Active)).ToList(), numeric, hash, companion, evidence, model.Inputs);
        return new Fixture(model, input, ShadowEvaluator.Evaluate(input), legacy, hash, catalogue);
    }

    // ---- the reports
    private static string Pct(int a, int b) => b == 0 ? "-" : (100.0 * a / b).ToString("0.0", CultureInfo.InvariantCulture) + " %";

    internal static string CatalogTsv(Fixture f) => ShadowEvaluator.ToTsv(f.Report.Rows).ToString().ReplaceLineEndings("\n");

    // The 15 reference families against the ten criteria. Anatomical definition, homogeneity and limitations are judgements written here; the evidence criteria are read from the registry.
    private static readonly Dictionary<string, (CriterionState Definition, CriterionState Homogeneity, string DefinitionBasis)> Judgements = new(StringComparer.Ordinal)
    {
        ["REF-Chest-1"] = (CriterionState.Met, CriterionState.Partial, "pectoralis major as one muscle; clavicular and sternal portions not separated"),
        ["REF-Lats-1"] = (CriterionState.Met, CriterionState.Partial, "latissimus dorsi as one muscle; no regional split in the catalogue"),
        ["REF-UpperBack-0"] = (CriterionState.NotMet, CriterionState.NotMet, "aggregates upper, middle and lower trapezius and rhomboid major and minor"),
        ["REF-Deltoids-0"] = (CriterionState.NotMet, CriterionState.NotMet, "aggregates anterior, lateral and posterior portions"),
        ["REF-Deltoids-LAT"] = (CriterionState.Met, CriterionState.Met, "lateral portion of the deltoid"),
        ["REF-Biceps-1"] = (CriterionState.Met, CriterionState.Partial, "elbow flexors; heads and brachialis not separated"),
        ["REF-Triceps-1"] = (CriterionState.Met, CriterionState.Partial, "triceps brachii; long head not separated"),
        ["REF-Quadriceps-1"] = (CriterionState.Met, CriterionState.Partial, "vasti and rectus femoris not separated"),
        ["REF-Hamstrings-1"] = (CriterionState.Met, CriterionState.Partial, "hamstrings; muscle-length dependence of hinge and curl work not separated"),
        ["REF-Glutes-1"] = (CriterionState.Met, CriterionState.Partial, "gluteus maximus; medius and minimus not separated"),
        ["REF-Calves-0"] = (CriterionState.NotMet, CriterionState.NotMet, "aggregates gastrocnemius and soleus"),
        ["REF-Abdominals-0"] = (CriterionState.Partial, CriterionState.Partial, "rectus abdominis with the hip flexors in leg-raise work"),
        ["REF-Obliques-0"] = (CriterionState.Partial, CriterionState.Partial, "internal and external obliques not separated"),
        ["REF-Adductors-0"] = (CriterionState.NotMet, CriterionState.NotMet, "five muscles with different functions"),
        ["REF-Forearms-0"] = (CriterionState.NotMet, CriterionState.NotMet, "flexors and extensors not separated")
    };

    internal static List<(StimulusReference Ref, List<CriterionAssessment> Assessments, ReferenceStatus Supported, string Missing)> ReferenceAudit(Fixture f)
    {
        var rows = f.Model.Audit.Rows;
        var result = new List<(StimulusReference, List<CriterionAssessment>, ReferenceStatus, string)>();
        foreach (var r in f.Model.References)
        {
            var group = rows.Where(x => x.Group == r.Muscle).ToList();
            var direct = group.Count(x => x.Directness == "DirectHypertrophy");
            var ratio = group.Count(x => x.State == "A");
            var (def, homog, defBasis) = Judgements[r.Id];
            var provisional = r.Status != ReferenceStatus.NotEstablished;
            var a = new List<CriterionAssessment>
            {
                new(ReferenceCriterion.AnatomicalDefinition, def, defBasis),
                new(ReferenceCriterion.Homogeneity, homog, def == CriterionState.Met && homog == CriterionState.Met ? "single portion" : "the family covers parts that are not interchangeable or not separated"),
                new(ReferenceCriterion.ReferenceExercises, provisional ? CriterionState.Met : CriterionState.NotMet, provisional ? string.Join(", ", r.ReferenceExercises) : "no exercise defines the family"),
                new(ReferenceCriterion.LongitudinalEvidence, direct > 0 ? CriterionState.Partial : CriterionState.NotMet,
                    $"{direct} relations of the group have direct hypertrophy evidence; none compares the reference with another exercise in equivalent sets with variance" + (ratio > 0 ? $"; {ratio} have a measured ratio" : "")),
                new(ReferenceCriterion.QualityAndConsistency, direct > 0 ? CriterionState.Partial : CriterionState.NotAssessable, direct > 0 ? "single studies of small samples; consistency across protocols not assessed" : "nothing to assess"),
                new(ReferenceCriterion.ProtocolComparability, direct > 0 ? CriterionState.Partial : CriterionState.NotAssessable, direct > 0 ? "protocols differ in load, proximity to failure and weekly volume" : "nothing to compare"),
                new(ReferenceCriterion.UncertaintyEstimation, CriterionState.NotMet, "no interval is computed from data; only judgement ranges exist"),
                new(ReferenceCriterion.CatalogueApplicability, provisional ? CriterionState.Partial : CriterionState.NotAssessable, provisional ? "the reference exercises are in the catalogue; their equivalence with the rest of the family is a convention" : "no family"),
                new(ReferenceCriterion.Reproducibility, direct > 1 ? CriterionState.Partial : CriterionState.NotAssessable, direct > 1 ? "more than one relation with direct evidence, no replication of the same comparison" : "no replication to assess"),
                new(ReferenceCriterion.Limitations, CriterionState.Met, r.Limitations)
            };
            var supported = ReferenceCriteria.StatusOf(a);
            var target = r.Status == ReferenceStatus.NotEstablished ? ReferenceStatus.Provisional : ReferenceStatus.Established;
            var missing = string.Join(", ", ReferenceCriteria.Missing(a, target).Select(c => c.ToString()));
            result.Add((r, a, supported, missing));
        }
        return result;
    }

    private static string RuleOf(PotentialInput i) => i.RuleCode;

    internal static string Report(Fixture f) => InvariantCulture(() => ReportCore(f));

    private static string InvariantCulture(Func<string> build)
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try { return build(); } finally { System.Globalization.CultureInfo.CurrentCulture = previous; }
    }

    private static string ReportCore(Fixture f)
    {
        var sb = new StringBuilder(); var rows = f.Report.Rows;
        sb.AppendLine("SHADOW EVALUATOR REPORT (F12.17): the candidate layer read in parallel to the legacy numeric set; nothing is written, connected, approved, published, sealed or activated");
        sb.AppendLine($"evaluator {ShadowEvaluator.Version}; catalogue {f.Input.CatalogId}; numeric set hash {f.NumericHash[..16]}; schema {f.Input.ExpectedSchema}; companion hash {f.Input.Companion.Hash()[..16]}; table fingerprint {f.Report.Fingerprint[..16]}");
        sb.AppendLine($"active exercises {f.Input.Catalog.Count(c => c.Active)} of {f.Input.Catalog.Count}; relations evaluated {rows.Count} (of the companion's {f.Input.Companion.Relations.Count}, the rest belong to inactive exercises); valid {f.Report.Valid}");
        sb.AppendLine();
        sb.AppendLine("VALIDATION FINDINGS");
        foreach (var x in f.Report.Findings) sb.AppendLine($"{x.Severity,-8}{x.Code} {x.Subject}: {x.Message}");
        sb.AppendLine();
        string Count(Func<ShadowRow, string> k) => string.Join(", ", rows.GroupBy(k).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Count()}"));
        sb.AppendLine("PARTICIPATION: " + Count(r => r.Participation));
        sb.AppendLine("KNOWLEDGE: " + Count(r => r.Knowledge));
        sb.AppendLine("RESOLUTION: " + Count(r => r.Resolution));
        sb.AppendLine("EVIDENCE KIND (the evidence behind the relation, not the magnitude): " + Count(r => r.EvidenceKind));
        sb.AppendLine("EVALUATION STATE (auxiliary A to E, positive relations only): " + Count(r => r.EvaluationState));
        sb.AppendLine("DIFFERENCE AGAINST THE LEGACY NUMBER: " + Count(r => r.DifferenceReason));
        sb.AppendLine("The absence of a study is reported as 'Insufficient' evidence and never as no participation; a relation with participation shown and no number keeps that state.");
        sb.AppendLine();
        sb.AppendLine("EVIDENCE KIND BY RESOLUTION (rows) -- how well the relations of each kind of evidence are resolved");
        var kinds = rows.Select(r => r.EvidenceKind).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        sb.AppendLine($"{"resolution",-44}" + string.Concat(kinds.Select(k => k.PadLeft(22))));
        foreach (var res in rows.Select(r => r.Resolution).Distinct().OrderBy(x => x, StringComparer.Ordinal))
            sb.AppendLine($"{res,-44}" + string.Concat(kinds.Select(k => rows.Count(r => r.Resolution == res && r.EvidenceKind == k).ToString(CultureInfo.InvariantCulture).PadLeft(22))));
        sb.AppendLine();

        // potential
        var graded = rows.Where(r => r.PotentialP2 != "NotEvaluated" || r.PotentialActive != "NotGraded").ToList();
        var levels = new[] { "High", "Medium", "Low", "NotEvaluated" };
        sb.AppendLine("HYPERTROPHIC POTENTIAL, P2-candidate-1 against the active rule, over the evaluated relations that the active rule grades or P2 grades");
        sb.AppendLine($"{"active \\ P2",-20}" + string.Concat(levels.Select(l => l.PadLeft(14))));
        foreach (var t in new[] { "High", "Medium", "Low", "NotEvaluated", "NotGraded" })
            sb.AppendLine($"{t,-20}" + string.Concat(levels.Select(l => rows.Count(r => r.PotentialActive == t && r.PotentialP2 == l && (r.PotentialActive != "NotGraded" || l != "NotEvaluated")).ToString(CultureInfo.InvariantCulture).PadLeft(14))));
        sb.AppendLine("(a NotGraded relation that stays NotEvaluated is not counted: it has no potential in either rule)");
        sb.AppendLine();
        sb.AppendLine("SYNERGIST RULE: P2 (a synergist is Medium at most) against the alternative (a synergist may be High with direct growth evidence, Solid or Reasonable foundation and a reasoned magnitude)");
        var diff = rows.Where(r => r.PotentialP2 != r.PotentialAlternative).ToList();
        sb.AppendLine($"relations where the two differ: {diff.Count}");
        sb.AppendLine($"{"exercise",-34}{"muscle",-12}{"P2",-14}{"alternative",-14}{"evidence",-22}{"foundation",-12}{"resolution"}");
        foreach (var r in diff) sb.AppendLine($"{r.ExerciseId,-34}{r.Muscle,-12}{r.PotentialP2,-14}{r.PotentialAlternative,-14}{r.EvidenceKind,-22}{r.Foundation,-12}{r.Resolution}");
        var synergistsMedium = rows.Where(r => r.PotentialP2 == "Medium" && r.PotentialActive == "NotGraded").ToList();
        sb.AppendLine($"synergists graded Medium by P2: {synergistsMedium.Count}; of them High under the alternative: {synergistsMedium.Count(r => r.PotentialAlternative == "High")}");
        sb.AppendLine("Reading: the alternative lifts only relations that already carry direct growth evidence, a sufficient foundation and a reasoned magnitude; where none qualifies the ceiling of P2 is not what keeps a well-founded synergist from High.");
        sb.AppendLine();

        // named review
        string[] named = ["lateral-raise", "curl", "tricep", "leg-extension", "leg-curl", "calf", "fly", "ohp", "bench-press", "incline", "row", "pulldown", "pull-up", "squat", "leg-press", "deadlift"];
        sb.AppendLine("NAMED REVIEW: the exercises of the round (targets and graded synergists)");
        sb.AppendLine($"{"exercise",-36}{"muscle",-12}{"role",-10}{"active",-10}{"P2",-14}{"alt",-14}{"evidence",-20}{"confidence",-11}{"resolution"}");
        foreach (var r in rows.Where(r => r.PotentialP2 != "NotEvaluated" && named.Any(n => r.ExerciseId.Contains(n, StringComparison.Ordinal))))
            sb.AppendLine($"{r.ExerciseId,-36}{r.Muscle,-12}{(r.PotentialActive == "NotGraded" ? "synergist" : "target"),-10}{r.PotentialActive,-10}{r.PotentialP2,-14}{r.PotentialAlternative,-14}{r.EvidenceKind,-20}{r.Confidence,-11}{r.Resolution}");
        sb.AppendLine();
        sb.AppendLine("QUALITY OF EVIDENCE BY GROUP (positive relations; share with direct hypertrophy evidence, share with a reasoned magnitude)");
        foreach (var g in rows.Where(r => r.LegacyValue is > 0m).GroupBy(r => r.Muscle).OrderBy(g => g.Key, StringComparer.Ordinal))
            sb.AppendLine($"{g.Key,-16}{g.Count(),4} relations; direct hypertrophy {Pct(g.Count(r => r.EvidenceKind == "DirectHypertrophy"), g.Count()),8}; reasoned magnitude {Pct(g.Count(r => r.Resolution == "ReasonedEstimate"), g.Count()),8}; potential High {g.Count(r => r.PotentialP2 == "High")}");
        sb.AppendLine();

        // 11
        sb.AppendLine("THE 11 RELATIONS WITHOUT AN ESTIMABLE MAGNITUDE: state, source of the historical number and what each policy does");
        foreach (var x in f.Model.Outside.Where(x => x.Proposal == IntegratedModel.PendingNotEstimable))
        {
            var row = rows.Single(r => r.ExerciseId == x.ExerciseId && r.Muscle == x.Group);
            sb.AppendLine($"{x.ExerciseId}/{x.Group}: participation {row.Participation}, resolution {row.Resolution}, legacy {row.LegacyValue:0.0}, candidate {(row.CandidateValue is null ? "no number" : row.CandidateValue.Value.ToString("0.0", CultureInfo.InvariantCulture))}; policy A: generator keeps {row.LegacyValue:0.0}, new model reports none; policy B: none anywhere; policy C: {row.LegacyValue:0.0} marked as fallback. Decision trace: {x.Resolves}");
        }
        sb.AppendLine();
        sb.AppendLine("THE 14 INHERITED VALUES: the semantic state is kept and the historical number, the participation and the trace of the decision are held at the same time");
        foreach (var x in f.Model.Outside)
        {
            var row = rows.Single(r => r.ExerciseId == x.ExerciseId && r.Muscle == x.Group);
            sb.AppendLine($"{x.ExerciseId}/{x.Group}: state {row.Resolution}; participation {row.Participation}; legacy {row.LegacyValue:0.0}; candidate {(row.CandidateValue is null ? "no number" : row.CandidateValue.Value.ToString("0.0", CultureInfo.InvariantCulture))}; range {x.Low}-{x.High} %; evidence {row.EvidenceKind}; proposal: {x.Proposal}");
        }
        sb.AppendLine("The two seated calf raises keep 1.0 as a provisional working value by the owner decision of F12.14; the state ProvisionalLowConfidence says it is not a claim of demonstrated hypertrophic equivalence.");
        sb.AppendLine();

        // references
        sb.AppendLine("AUDIT OF THE 15 REFERENCE FAMILIES against the ten criteria (Met M, Partial P, NotMet N, NotAssessable -)");
        sb.AppendLine("Criteria: Def anatomical definition, Hom homogeneity, Ex reference exercises, Long longitudinal evidence, Qual quality and consistency, Prot protocol comparability, Unc uncertainty estimation, App catalogue applicability, Rep reproducibility, Lim limitations");
        sb.AppendLine($"{"family",-18}{"declared",-15}{"supported",-15}{"Def Hom Ex  Long Qual Prot Unc  App  Rep  Lim",-52}missing to move up");
        char C(CriterionState s) => s switch { CriterionState.Met => 'M', CriterionState.Partial => 'P', CriterionState.NotMet => 'N', _ => '-' };
        foreach (var (rf, a, supported, missing) in ReferenceAudit(f))
            sb.AppendLine($"{rf.Id,-18}{rf.Status,-15}{supported,-15}{string.Join("", a.Select(x => C(x.State).ToString().PadRight(x.Criterion switch { ReferenceCriterion.LongitudinalEvidence => 5, ReferenceCriterion.QualityAndConsistency => 5, ReferenceCriterion.ProtocolComparability => 5, ReferenceCriterion.UncertaintyEstimation => 5, ReferenceCriterion.CatalogueApplicability => 5, ReferenceCriterion.Reproducibility => 5, ReferenceCriterion.ReferenceExercises => 4, _ => 4 }))),-52}{missing}");
        sb.AppendLine("A reference may be established while some of its relations stay without an estimable magnitude: the status depends on the criteria above and not on how many relations can be quantified.");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}

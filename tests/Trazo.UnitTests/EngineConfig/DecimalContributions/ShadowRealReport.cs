using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training.Calibration;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The F12.18 shadow evaluation over the verified snapshot of the real configuration: the manifest of configuration 1 (schema 1, legacy) against the integrated candidate (schema 2) read through the real
/// reader, compared under the three policies for the relations without a magnitude, with the candidate potential of rule P2-candidate-2 and the three synergist cases. Read-only by construction:
/// the source is an immutable snapshot and nothing here opens a connection, a file for writing or a transaction (a test scans the layer for it).
/// </summary>
internal static class ShadowRealReport
{
    internal sealed record Trial(ComparativeOutcome Outcome, string Source, string Result, string Limits);

    // The three cases the previous round could not close. The outcomes are what the registry records for each trial; a test checks the quoted figures against the registry file.
    internal static readonly IReadOnlyDictionary<(string Exercise, string Muscle), Trial> Trials = new Dictionary<(string, string), Trial>
    {
        [("lat-pulldown", "Biceps")] = new(ComparativeOutcome.NoDifference, "RX-0029 (partial text) and RX-0005 (abstract)",
            "wide-grip lat pulldown +6.10 % against barbell curl +5.83 % in elbow flexor thickness, 29 untrained men, 10 weeks, 3 sets of 8 to 12 to failure; no difference",
            "one trial of untrained men; the endpoint is the whole elbow flexor group, not the biceps alone; no confidence interval in the registry"),
        [("single-arm-db-row", "Biceps")] = new(ComparativeOutcome.LowerThanReference, "RX-0028 (abstract)",
            "one-arm dumbbell row +5.16 % against curl +11.06 % in elbow flexor thickness, 10 untrained men, 8 weeks",
            "ten untrained men; abstract only; endpoint is the elbow flexor group"),
        [("bench-press", "Triceps")] = new(ComparativeOutcome.NoComparison, "REF-0009 (abstract)",
            "the bench press grew the triceps in a 10-week randomised trial (MRI); no isolation arm to compare with",
            "it shows the bench press grows the triceps, not by how much against an extension; abstract only"),
    };

    // Judgements written for the protocol; the evidence criteria come from the registry through the audit.
    internal static readonly IReadOnlyDictionary<string, (CriterionState Coherence, CriterionState Scope)> ProtocolJudgements = new Dictionary<string, (CriterionState, CriterionState)>(StringComparer.Ordinal)
    {
        ["REF-Chest-1"] = (CriterionState.Partial, CriterionState.Partial), ["REF-Lats-1"] = (CriterionState.Partial, CriterionState.Partial), ["REF-Deltoids-LAT"] = (CriterionState.Partial, CriterionState.Partial),
        ["REF-Biceps-1"] = (CriterionState.Partial, CriterionState.Partial), ["REF-Triceps-1"] = (CriterionState.Partial, CriterionState.Partial), ["REF-Quadriceps-1"] = (CriterionState.Partial, CriterionState.Partial),
        ["REF-Hamstrings-1"] = (CriterionState.Partial, CriterionState.Partial), ["REF-Glutes-1"] = (CriterionState.Partial, CriterionState.Partial),
    };

    private static string F(decimal? v) => v is { } x ? x.ToString("0.0", CultureInfo.InvariantCulture) : "-";

    internal static (ComparisonResult A, ComparisonResult B, ComparisonResult C, IReadOnlyDictionary<(string, string), PotentialTrace> Potential) Compare(ManifestFixture.World w)
    {
        var current = IntegratedConfigReader.Read(w.Legacy, w.Source()).RequireValid();
        var candidate = IntegratedConfigReader.Read(w.Candidate, w.Source()).RequireValid();
        var traces = w.Shadow.Model.Inputs.OrderBy(p => p.Key.Exercise, StringComparer.Ordinal).ThenBy(p => p.Key.Muscle, StringComparer.Ordinal)
            .ToDictionary(p => p.Key, p => HypertrophicPotentialCandidate2.Decide(p.Value, w.Shadow.Input.Evidence.GetValueOrDefault(p.Key)));
        return (ConfigComparer.Compare(current, candidate, NonEstimablePolicy.HistoricalProjectionOnly, traces),
            ConfigComparer.Compare(current, candidate, NonEstimablePolicy.ExcludeFromVolume, traces),
            ConfigComparer.Compare(current, candidate, NonEstimablePolicy.ExplicitFallback, traces), traces);
    }

    internal static string Tsv(ManifestFixture.World w)
    {
        var (a, b, c, _) = Compare(w);
        var byA = a.Rows.ToDictionary(r => (r.ExerciseId, r.Muscle)); var byC = c.Rows.ToDictionary(r => (r.ExerciseId, r.Muscle));
        var sb = new StringBuilder();
        sb.Append("exercise\tmuscle\tcurrent\tpolicy_A\tpolicy_B\tpolicy_C\tkind_B\tcauses_B\tassessment_B\tassessment_C\tpotential_active\tpotential_candidate\tstate_current\tstate_candidate\treason_B\n");
        foreach (var r in b.Rows)
        {
            var ra = byA[(r.ExerciseId, r.Muscle)]; var rc = byC[(r.ExerciseId, r.Muscle)];
            sb.Append(string.Join("\t", r.ExerciseId, r.Muscle, F(r.CurrentValue), F(ra.CandidateValue), F(r.CandidateValue), F(rc.CandidateValue), r.Kind, string.Join(",", r.Causes), r.Assessment, rc.Assessment,
                r.PotentialActive, r.PotentialCandidate, r.CurrentState, r.CandidateState, r.Reason)).Append('\n');
        }
        return sb.ToString();
    }

    private static string Count(IEnumerable<ComparisonRow> rows) => string.Join(", ", rows.GroupBy(r => r.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));

    internal static string Report(ManifestFixture.World w) => Invariant(() => Core(w));

    private static string Invariant(Func<string> build)
    {
        var previous = CultureInfo.CurrentCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try { return build(); } finally { CultureInfo.CurrentCulture = previous; }
    }

    private static string Core(ManifestFixture.World w)
    {
        var sb = new StringBuilder();
        var (a, b, c, traces) = Compare(w);
        var current = IntegratedConfigReader.Read(w.Legacy, w.Source()); var candidate = IntegratedConfigReader.Read(w.Candidate, w.Source());
        sb.AppendLine("SHADOW EVALUATION OVER THE SNAPSHOT OF THE REAL CONFIGURATION (F12.18): read only, nothing written, published, sealed, activated or connected");
        sb.AppendLine($"reader {IntegratedConfigReader.Version}; comparison {ConfigComparer.Version}; potential rule {HypertrophicPotentialCandidate2.RuleVersion}");
        sb.AppendLine("SOURCE: the legacy capture of the effective catalogue (the function the product uses to seal configuration 1) over the 155 rows of the seed, 153 of them active. The database was not read: it is not");
        sb.AppendLine("reachable from the evaluation environment and no credential was used or requested. The snapshot is checked against the seed by hash; what it cannot show is any change made in the database after the seed.");
        sb.AppendLine($"numeric set (configuration 1) {w.NumericHash[..16]}: {w.Numeric.Values.Count} exercises, {w.Numeric.Values.Sum(p => p.Value.Count(q => q.Value > 0m))} positive values, {w.Numeric.Values.Sum(p => p.Value.Count(q => q.Value == 0m))} explicit zeros");
        sb.AppendLine($"priority model 0 {w.PriorityModelHash[..16]}; selection rule 0 {w.SelectionRuleHash[..16]}; companion {w.Stored.StoredHash[..16]} ({w.Shadow.Model.Relations.Count} relations, {w.Shadow.Model.References.Count} references)");
        sb.AppendLine($"manifest schema 1 (current) {w.Legacy.Hash()[..16]}: {current.Mode}; manifest schema 2 (candidate) {w.Candidate.Hash()[..16]}: {candidate.Mode}");
        foreach (var f in current.Findings.Concat(candidate.Findings).Where(f => f.Severity != "error")) sb.AppendLine($"  {f.Severity} {f.Code} {f.Subject}: {f.Message}");
        sb.AppendLine("The two manifests name the same numeric set, the same priority model and the same selection rule: the candidate adds the companion and nothing else. Priority model and selection rule therefore");
        sb.AppendLine("cannot be a cause of any difference below, and the evaluation says so instead of reporting an empty column.");
        sb.AppendLine();

        foreach (var (name, result) in new[] { ("POLICY A (historical number for the old consumers; no number reported by the new model)", a), ("POLICY B (the relations without a magnitude carry no number in volume)", b), ("POLICY C (transition: the historical number stays as a marked fallback)", c) })
        {
            sb.AppendLine(name);
            sb.AppendLine($"rows {result.Rows.Count}; fingerprint {result.Fingerprint[..16]}");
            sb.AppendLine("  by kind: " + Count(result.Rows));
            sb.AppendLine("  by assessment: " + string.Join(", ", result.Rows.GroupBy(r => r.Assessment).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            sb.AppendLine("  by cause (a row can have several): " + string.Join(", ", result.Rows.SelectMany(r => r.Causes).GroupBy(x => x).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            var numeric = result.Rows.Where(r => r.Kind is DifferenceKind.Numeric or DifferenceKind.NumericAndSemantic).ToList();
            sb.AppendLine($"  differences in the number the consumers see: {numeric.Count}");
            foreach (var r in numeric) sb.AppendLine($"    {r.ExerciseId}/{r.Muscle}: {F(r.CurrentValue)} to {F(r.CandidateValue)}; {r.Assessment}; causes {string.Join(",", r.Causes)}; {r.Reason}");
            sb.AppendLine();
        }

        sb.AppendLine("SEMANTIC DIFFERENCES BY MUSCLE GROUP (policy C; rows where the candidate says something the current reading cannot)");
        sb.AppendLine($"{"group",-14}{"semantic",9}{"notEvaluable",14}{"annotation",12}");
        foreach (var g in c.Rows.GroupBy(r => r.Muscle).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var sem = g.Count(r => r.Kind == DifferenceKind.Semantic); var ne = g.Count(r => r.Assessment == DifferenceAssessment.NotEvaluable); var an = g.Count(r => r.Kind == DifferenceKind.Annotation);
            if (sem + ne + an > 0) sb.AppendLine($"{g.Key,-14}{sem,9}{ne,14}{an,12}");
        }
        sb.AppendLine();

        var capped = traces.Values.Where(t => t.CappedByEvidence).OrderBy(t => t.ExerciseId, StringComparer.Ordinal).ThenBy(t => t.Muscle, StringComparer.Ordinal).ToList();
        sb.AppendLine("POTENTIAL, P2-candidate-2 AGAINST P2-candidate-1 AND THE ACTIVE TIER");
        var p2High = traces.Values.Count(t => t.P2Level == PotentialLevel.High); var c2High = traces.Values.Count(t => t.Candidate == PotentialLevel.High);
        sb.AppendLine($"High under P2-candidate-1 {p2High}; High under P2-candidate-2 {c2High}; capped at Medium for lack of registry evidence {capped.Count}");
        sb.AppendLine("The cap changes no number and no relation of the product; it changes only what the candidate says about how much is known.");
        sb.AppendLine($"{"exercise",-34}{"muscle",-12}{"active",-14}{"P2-1",-8}{"P2-2",-8}{"evidence",-20}{"confidence",-11}{"foundation",-14}rule");
        foreach (var t in capped) sb.AppendLine($"{t.ExerciseId,-34}{t.Muscle,-12}{t.ActiveTier,-14}{t.P2Level,-8}{t.Candidate,-8}{t.Evidence,-20}{t.Confidence,-11}{t.Foundation,-14}{t.Rule}: {t.Reason}");
        sb.AppendLine($"Potential levels under P2-candidate-2: " + string.Join(", ", traces.Values.GroupBy(t => t.Candidate).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
        sb.AppendLine();

        sb.AppendLine("THE THREE SYNERGIST CASES (what the registry records; EMG is not translated into a coefficient)");
        foreach (var ((exercise, muscle), trial) in Trials.OrderBy(p => p.Key.Exercise, StringComparer.Ordinal))
        {
            var input = w.Shadow.Model.Inputs[(exercise, muscle)]; var ev = w.Shadow.Input.Evidence[(exercise, muscle)]; var rel = w.Shadow.Model.Relations.Single(r => r.ExerciseId == exercise && r.Muscle == muscle);
            var p2 = HypertrophicPotentialRules.Decide(input).Level; var alt1 = HypertrophicPotentialAlternative.Decide(input, ev.Foundation, rel.Resolution).Level;
            var alt2 = HypertrophicPotentialAlternative2.Decide(input, ev.Foundation, rel.Resolution, trial.Outcome).Level;
            sb.AppendLine($"{exercise}/{muscle}: P2 {p2}; alternative 1 {alt1}; alternative 2 {alt2}; candidate magnitude {F(rel.Magnitude?.Value)} [{F(rel.Magnitude?.Low)} to {F(rel.Magnitude?.High)}] ({rel.Magnitude?.IntervalKind})");
            sb.AppendLine($"  trial {trial.Source}: {trial.Result}; comparison with the reference exercise: {trial.Outcome}");
            sb.AppendLine($"  limits: {trial.Limits}");
        }
        sb.AppendLine("Reading: the row is Medium because the only direct comparison found it clearly below the curl; the pulldown has the evidence that would justify High (a direct comparison that found no difference) but from one");
        sb.AppendLine("trial of untrained men measured on the whole elbow flexor group; the bench press and the triceps have a direct trial that shows growth and no comparison. Neither alternative is adopted: both stay as variants.");
        sb.AppendLine("A consequence for the candidate magnitude: the pulldown trial's ratio (6.10 / 5.83 = 1.05) lies outside the judgement range [0.3 to 0.9] the companion records for the pulldown, and the row trial's ratio");
        sb.AppendLine("(5.16 / 11.06 = 0.47) lies inside the range of the row. The pulldown range is flagged for review; no value is changed.");
        sb.AppendLine();
        sb.AppendLine("REFERENCE PROTOCOL (the ten criteria, the coherence with biomechanics, the scope of the extrapolation and the owner's approval; the approvals register is read, never written)");
        var approvals = ReferenceProtocol.ParseRegister(File.ReadAllText(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "REFERENCE-APPROVALS.tsv")));
        sb.AppendLine($"approvals on record: {approvals.Count}");
        sb.AppendLine($"{"family",-18}{"declared",-16}{"technical",-16}{"final",-16}{"approval",-14}{"coherence",-15}{"scope",-15}missing");
        foreach (var (reference, assessments, _, _) in ShadowFixture.ReferenceAudit(w.Shadow))
        {
            var (coherence, scope) = ProtocolJudgements.GetValueOrDefault(reference.Id, (CriterionState.NotAssessable, CriterionState.NotAssessable));
            var result = ReferenceProtocol.Evaluate(reference.Id, reference.Version, assessments, coherence, scope, approvals.FirstOrDefault(a => a.ReferenceId == reference.Id && a.ReferenceVersion == reference.Version));
            sb.AppendLine($"{reference.Id,-18}{reference.Status,-16}{result.Technical,-16}{result.Final,-16}{result.Approval,-14}{coherence,-15}{scope,-15}{string.Join(", ", result.Missing)}");
        }
        sb.AppendLine("Coherence with the biomechanics and the function of the muscle is judged Partial where the reference exercises load the muscle in the way the family is used and the heads or portions are not separated; the scope of");
        sb.AppendLine("the extrapolation is Partial where the limitations of the family state what it does not cover. Neither is Met for any family: nothing here is established and nothing is approved.");
        sb.AppendLine("sha256 of this report without this line: " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString().ReplaceLineEndings("\n")))).ToLowerInvariant()[..16]);
        return sb.ToString().ReplaceLineEndings("\n");
    }
}

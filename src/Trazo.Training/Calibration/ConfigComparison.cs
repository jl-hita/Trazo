using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Trazo.Training.Calibration;

// The comparison of two readings of the configuration, read-only (F12.18): the current one and the integrated candidate. It answers, relation by relation, what differs, whether it differs in a number or in
// what the number means, which dimension is the cause, and whether the difference is expected, potentially problematic or cannot be evaluated. It compares; it does not choose, and a candidate reading
// that failed is refused instead of being replaced by the current one.

public enum DifferenceKind
{
    /// <summary>Same number and nothing newer to say.</summary>
    Identical,
    /// <summary>Same number; the candidate adds what is known about it (resolution, evidence, reference, potential).</summary>
    Annotation,
    /// <summary>The number is the same or absent in both, but the candidate says something the current reading cannot: participation unknown, participation without a magnitude, not involved.</summary>
    Semantic,
    /// <summary>The number the consumers see differs.</summary>
    Numeric,
    NumericAndSemantic
}

public enum DifferenceCause { Contribution, Participation, MagnitudeResolution, Potential, VolumePolicy }

public enum DifferenceAssessment
{
    /// <summary>What the candidate is designed to do.</summary>
    Expected,
    /// <summary>A consumer that reads the absence of a number as zero, or a number that appears or disappears, would behave differently.</summary>
    PotentiallyProblematic,
    /// <summary>The candidate does not know enough to say; the difference is an unknown, not a finding.</summary>
    NotEvaluable
}

public sealed record ComparisonRow(
    string ExerciseId, string Muscle, decimal? CurrentValue, decimal? CandidateValue, string CurrentState, string CandidateState, DifferenceKind Kind,
    IReadOnlyList<DifferenceCause> Causes, DifferenceAssessment Assessment, string PotentialActive, string PotentialCandidate, string Reason);

public sealed record ComparisonResult(bool Refused, IReadOnlyList<ReadingFinding> Findings, IReadOnlyList<ComparisonRow> Rows, string Fingerprint)
{
    public static ComparisonResult RefusedWith(IEnumerable<ReadingFinding> findings) => new(true, findings.ToList(), [], "");
}

/// <summary>One trace of the potential of a relation under the candidate rule, with what it needs to be audited.</summary>
public sealed record PotentialTrace(
    string ExerciseId, string Muscle, PotentialLevel ActiveTier, PotentialLevel P2Level, PotentialLevel Candidate, string Reason, EvidenceKind Evidence, string Confidence, string Foundation, string Rule)
{
    public bool CappedByEvidence => P2Level == PotentialLevel.High && Candidate == PotentialLevel.Medium;
}

/// <summary>
/// P2-candidate-2 (F12.18): P2-candidate-1 plus the cap decided in D-112. A High that no registry evidence supports at all (the evidence behind the relation is insufficient and growth evidence is not direct)
/// is graded Medium: the reasoning behind it is neither supported nor contradicted by the registry, so the grade does not claim more than is known. It changes nothing in the active rule or in any number.
/// The potential stays the intrinsic potential of the exercise for the muscle; the programme need is another dimension and is not read here.
/// </summary>
public static class HypertrophicPotentialCandidate2
{
    public const string RuleVersion = "P2-candidate-2";

    public static PotentialTrace Decide(PotentialInput input, ShadowEvidence? evidence)
    {
        var p2 = HypertrophicPotentialRules.Decide(input);
        var kind = evidence?.Kind ?? EvidenceKind.Insufficient;
        var capped = p2.Level == PotentialLevel.High && kind == EvidenceKind.Insufficient && input.Evidence != GrowthEvidence.Direct;
        var level = capped ? PotentialLevel.Medium : p2.Level;
        var reason = capped ? "High rested on a reasoning that no registry evidence supports or contradicts: capped at Medium (D-112)." : p2.Reason;
        return new(input.ExerciseId, input.Muscle, input.ActiveTier, p2.Level, level, reason, kind, evidence?.Confidence ?? "-", evidence?.Foundation ?? "-", RuleVersion);
    }
}

public static class ConfigComparer
{
    public const string Version = "comparison-1";

    private static string N(decimal? v) => v is { } x ? x.ToString("0.0", CultureInfo.InvariantCulture) : "-";

    private static string StateOf(RelationEstimate? r) => r is null ? "no relation"
        : r.Participation == MuscleParticipation.NotInvolved ? "reasoned not involved"
        : r.Magnitude is null && r.Participation == MuscleParticipation.Unknown ? "participation unknown, no number"
        : r.Magnitude is null ? $"{r.Participation}, magnitude not estimated"
        : $"{r.Participation}, {r.Resolution}";

    /// <summary>
    /// Compares the current reading with the candidate reading under a policy for the relations that participate without a magnitude. The potential traces are those of the candidate rule over the same
    /// relations; the active tier travels inside each trace. A reading that did not read is refused with its own findings: the comparer never falls back to the other side.
    /// </summary>
    public static ComparisonResult Compare(IntegratedConfigReading current, IntegratedConfigReading candidate, NonEstimablePolicy policy, IReadOnlyDictionary<(string Exercise, string Muscle), PotentialTrace> potential)
    {
        var refusals = new List<ReadingFinding>();
        if (!current.Valid) refusals.AddRange(current.Findings.Where(f => f.Severity == "error").Select(f => f with { Subject = "current: " + f.Subject }));
        if (!candidate.Valid) refusals.AddRange(candidate.Findings.Where(f => f.Severity == "error").Select(f => f with { Subject = "candidate: " + f.Subject }));
        if (candidate.Valid && candidate.Mode != ReadingMode.Integrated) refusals.Add(new("error", "C01", "candidate", "the candidate has no companion: there is nothing to compare"));
        if (refusals.Count > 0) return ComparisonResult.RefusedWith(refusals);

        var companion = candidate.Companion!;
        var relations = companion.Relations.Where(r => r.Portion is null).ToDictionary(r => (r.ExerciseId, r.Muscle));
        var keys = new SortedSet<(string, string)>(Comparer<(string, string)>.Create((a, b) => { var c = string.CompareOrdinal(a.Item1, b.Item1); return c != 0 ? c : string.CompareOrdinal(a.Item2, b.Item2); }));
        foreach (var k in relations.Keys) keys.Add(k);
        foreach (var (e, ms) in current.Numeric!.Values) foreach (var m in ms.Keys) keys.Add((e, m));

        var rows = new List<ComparisonRow>();
        foreach (var (exercise, muscle) in keys)
        {
            decimal? currentValue = current.Numeric.Values.TryGetValue(exercise, out var cm) && cm.TryGetValue(muscle, out var cv) && cv > 0m ? cv : null;
            relations.TryGetValue((exercise, muscle), out var relation);
            // What the consumers of the candidate would see. The accounting of the policy decides it; a relation the companion does not cover keeps what it has.
            decimal? candidateValue;
            if (relation is null) candidateValue = currentValue;
            else
            {
                var w = VolumeAccounting.Of(relation, currentValue, policy, forGenerator: true);
                candidateValue = w.Counts && w.Value > 0m ? w.Value : null;
            }
            potential.TryGetValue((exercise, muscle), out var trace);
            var active = trace is null ? "-" : trace.ActiveTier.ToString(); var cand = trace is null ? "-" : trace.Candidate.ToString();
            var causes = new List<DifferenceCause>();
            var numeric = currentValue != candidateValue;
            var participatesWithoutNumber = relation is { Magnitude: null, Resolution: MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable };
            var semantic = relation is not null && (relation.Participation is MuscleParticipation.Unknown or MuscleParticipation.NotInvolved || participatesWithoutNumber) && currentValue is null
                || participatesWithoutNumber && currentValue is not null;
            var annotation = !numeric && !semantic && relation is not null;
            if (numeric) causes.Add(policy == NonEstimablePolicy.ExcludeFromVolume && relation is { Magnitude: null } ? DifferenceCause.VolumePolicy : DifferenceCause.Contribution);
            if (relation is not null && relation.Participation is MuscleParticipation.Unknown or MuscleParticipation.NotInvolved) causes.Add(DifferenceCause.Participation);
            if (participatesWithoutNumber || relation is { Resolution: MagnitudeResolution.NotEvaluated }) causes.Add(DifferenceCause.MagnitudeResolution);
            if (policy != NonEstimablePolicy.ExcludeFromVolume && participatesWithoutNumber && currentValue is not null && !causes.Contains(DifferenceCause.VolumePolicy)) causes.Add(DifferenceCause.VolumePolicy);
            var potentialDiffers = trace is not null && trace.ActiveTier != trace.Candidate;
            if (potentialDiffers) causes.Add(DifferenceCause.Potential);

            var kind = numeric && semantic ? DifferenceKind.NumericAndSemantic : numeric ? DifferenceKind.Numeric : semantic ? DifferenceKind.Semantic
                : annotation || potentialDiffers ? DifferenceKind.Annotation : DifferenceKind.Identical;

            DifferenceAssessment assessment; string reason;
            if (numeric && currentValue is not null && candidateValue is null)
            { assessment = DifferenceAssessment.PotentiallyProblematic; reason = "a number that existed is gone: a consumer that reads the absence as zero changes behaviour"; }
            else if (numeric && currentValue is null)
            { assessment = DifferenceAssessment.PotentiallyProblematic; reason = "a number appears where the current reading has none"; }
            else if (numeric)
            { assessment = DifferenceAssessment.PotentiallyProblematic; reason = "the number differs"; }
            else if (participatesWithoutNumber && currentValue is not null)
            { assessment = DifferenceAssessment.Expected; reason = "participates without an estimable magnitude; the historical number is kept as an explicit, marked fallback"; }
            else if (relation is { Participation: MuscleParticipation.Unknown, Magnitude: null })
            { assessment = DifferenceAssessment.NotEvaluable; reason = "participation unknown: reported, never read as zero"; }
            else if (relation is { Participation: MuscleParticipation.Marginal, Magnitude: null })
            { assessment = DifferenceAssessment.NotEvaluable; reason = "participates marginally and the magnitude is not estimated"; }
            else if (relation is { Participation: MuscleParticipation.NotInvolved })
            { assessment = DifferenceAssessment.Expected; reason = "reasoned as not involved"; }
            else if (potentialDiffers && trace!.Candidate == PotentialLevel.NotEvaluated)
            { assessment = DifferenceAssessment.NotEvaluable; reason = "the candidate potential cannot be evaluated"; }
            else if (potentialDiffers)
            { assessment = DifferenceAssessment.Expected; reason = trace!.CappedByEvidence ? "potential capped at Medium for lack of registry evidence (D-112)" : "potential graded by the candidate rule where the active rule does not grade the muscle"; }
            else { assessment = DifferenceAssessment.Expected; reason = relation is null ? "not covered by the companion: unchanged" : "same number; the candidate states its resolution and evidence"; }

            rows.Add(new(exercise, muscle, currentValue, candidateValue, currentValue is null ? "absent (not stated)" : "valued (legacy)", StateOf(relation), kind, causes, assessment, active, cand, reason));
        }

        var sb = new StringBuilder();
        foreach (var r in rows)
            sb.Append(r.ExerciseId).Append('\t').Append(r.Muscle).Append('\t').Append(N(r.CurrentValue)).Append('\t').Append(N(r.CandidateValue)).Append('\t').Append(r.Kind).Append('\t')
              .Append(string.Join(",", r.Causes)).Append('\t').Append(r.Assessment).Append('\t').Append(r.PotentialActive).Append('\t').Append(r.PotentialCandidate).Append('\n');
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
        return new ComparisonResult(false, candidate.Findings, rows, fingerprint);
    }
}

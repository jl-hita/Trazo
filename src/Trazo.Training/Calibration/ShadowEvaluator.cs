using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Trazo.Training.Calibration;

// The shadow consumer of the candidate layer (F12.17). It reads the historical numeric set, the companion set, the catalogue, the evidence and the candidate potential inputs, validates that they belong together,
// computes participation, magnitude, resolution and potential for every relation of every active exercise, and records what it used, which rule it applied, what it did not know and why the result differs from the
// legacy reading. It is a pure function of its input: it reads nothing from a database, writes nothing, and no generator, selector or configuration refers to it.

public enum EvidenceKind { DirectHypertrophy, IndirectHypertrophy, Biomechanical, Emg, AnatomicalInference, ProvisionalJudgement, Insufficient }

public sealed record ShadowCatalogEntry(string ExerciseId, bool Active);

public sealed record ShadowEvidence(EvidenceKind Kind, string Foundation, string Confidence, string EvaluationState, string Source);

public sealed record ShadowInput(
    string CatalogId, string ExpectedSchema, IReadOnlyList<ShadowCatalogEntry> Catalog,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> NumericSet, string NumericSetHash, RelationEstimateSet Companion,
    IReadOnlyDictionary<(string Exercise, string Muscle), ShadowEvidence> Evidence,
    IReadOnlyDictionary<(string Exercise, string Muscle), PotentialInput> PotentialInputs);

public sealed record ShadowFinding(string Severity, string Code, string Subject, string Message);

public sealed record ShadowRow(
    string ExerciseId, string Muscle, string? Portion, string Participation, string Knowledge, string Resolution, int? MagnitudePercent, int? RangeLow, int? RangeHigh, string RangeKind,
    string EvidenceKind, string Foundation, string Confidence, string EvaluationState, string ReferenceId, string ReferenceStatus,
    string PotentialActive, string PotentialP2, string PotentialAlternative, string IntrinsicPriority, decimal? LegacyValue, decimal? CandidateValue, decimal? Difference,
    string DataUsed, string Rule, string Unknown, string Undecided, string DifferenceReason);

public sealed record ShadowReport(IReadOnlyList<ShadowRow> Rows, IReadOnlyList<ShadowFinding> Findings, string Fingerprint)
{
    public bool Valid => Findings.All(f => f.Severity != "error");
}

public static class ShadowEvaluator
{
    public const string Version = "shadow-1";

    private static string P(int? v) => v?.ToString(CultureInfo.InvariantCulture) ?? "-";
    private static string D(decimal? v) => v is { } x ? x.ToString("0.0", CultureInfo.InvariantCulture) : "-";

    public static IReadOnlyList<ShadowFinding> Validate(ShadowInput input)
    {
        var f = new List<ShadowFinding>();
        var set = input.Companion;
        if (string.IsNullOrEmpty(input.NumericSetHash)) f.Add(new("error", "S01", "numeric set", "the numeric set has no hash"));
        if (set.ProjectedContributionSetHash is null) f.Add(new("warning", "S01", "companion", "the companion is not bound to a numeric set"));
        else if (!string.Equals(set.ProjectedContributionSetHash, input.NumericSetHash, StringComparison.Ordinal)) f.Add(new("error", "S01", "companion", $"the companion is bound to {set.ProjectedContributionSetHash} and the numeric set is {input.NumericSetHash}"));
        if (!set.ToCanonicalText().StartsWith(input.ExpectedSchema + "\n", StringComparison.Ordinal)) f.Add(new("error", "S02", "companion", $"the schema of the companion is not {input.ExpectedSchema}"));
        foreach (var problem in set.Validate()) f.Add(new("error", "S03", "companion", problem));
        var active = input.Catalog.Where(c => c.Active).Select(c => c.ExerciseId).ToHashSet(StringComparer.Ordinal);
        var known = input.Catalog.Select(c => c.ExerciseId).ToHashSet(StringComparer.Ordinal);
        foreach (var e in set.Relations.Select(r => r.ExerciseId).Distinct(StringComparer.Ordinal))
            if (!known.Contains(e)) f.Add(new("error", "S04", e, "the companion names an exercise the catalogue does not have"));
            else if (!active.Contains(e)) f.Add(new("warning", "S04", e, "the companion names an inactive exercise; it is not evaluated"));
        var declared = set.Relations.Select(r => (r.ExerciseId, r.Muscle)).ToHashSet();
        foreach (var (exercise, muscles) in input.NumericSet.OrderBy(x => x.Key, StringComparer.Ordinal))
            foreach (var (muscle, value) in muscles.OrderBy(x => x.Key, StringComparer.Ordinal))
                if (value > 0m && active.Contains(exercise) && !declared.Contains((exercise, muscle))) f.Add(new("warning", "S05", $"{exercise}/{muscle}", "the numeric set holds a value the companion does not declare"));
        foreach (var r in set.Relations)
            if (r.Magnitude is { } m && input.NumericSet.TryGetValue(r.ExerciseId, out var numeric) && numeric.TryGetValue(r.Muscle, out var legacy) && legacy != m.Value)
                f.Add(new("error", "S05", $"{r.ExerciseId}/{r.Muscle}", $"the companion says {D(m.Value)} and the numeric set {D(legacy)}"));
        foreach (var r in set.Relations)
            if (r.Magnitude is { Value: > 0m } m2 && m2.ReferenceId is { } id && set.References.FirstOrDefault(x => x.Id == id) is { Status: ReferenceStatus.NotEstablished }) f.Add(new("error", "S07", $"{r.ExerciseId}/{r.Muscle}", "the relation is measured against a reference that is not established"));
        foreach (var (key, pi) in input.PotentialInputs.OrderBy(x => x.Key.Exercise, StringComparer.Ordinal).ThenBy(x => x.Key.Muscle, StringComparer.Ordinal))
            foreach (var problem in HypertrophicPotentialRules.Validate(pi, HypertrophicPotentialRules.Decide(pi))) f.Add(new("error", "S08", $"{key.Exercise}/{key.Muscle}", problem));
        var unknownAny = set.Relations.Count(r => r.Participation == MuscleParticipation.Unknown);
        var unknownNoNumber = set.Relations.Count(r => EquivalentSetWeight.Classify(r) == RelationKnowledge.ParticipationUnknown);
        f.Add(new("info", "S06", "companion", $"{unknownAny} relations have an unknown participation ({unknownNoNumber} without a number, {unknownAny - unknownNoNumber} with an inherited working value); they are reported, never read as zero"));
        return f.OrderBy(x => x.Severity == "error" ? 0 : x.Severity == "warning" ? 1 : 2).ThenBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Subject, StringComparer.Ordinal).ThenBy(x => x.Message, StringComparer.Ordinal).ToList();
    }

    public static ShadowReport Evaluate(ShadowInput input)
    {
        var findings = Validate(input);
        var active = input.Catalog.Where(c => c.Active).Select(c => c.ExerciseId).ToHashSet(StringComparer.Ordinal);
        var refs = input.Companion.References.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var rows = new List<ShadowRow>();
        foreach (var r in input.Companion.Relations.Where(r => active.Contains(r.ExerciseId)))
        {
            var key = (r.ExerciseId, r.Muscle);
            input.Evidence.TryGetValue(key, out var ev);
            decimal? legacy = input.NumericSet.TryGetValue(r.ExerciseId, out var m) && m.TryGetValue(r.Muscle, out var lv) ? lv : null;
            var candidate = EquivalentSetWeight.Of(r, WeightPolicy.IncludeProvisional).Value;
            var knowledge = EquivalentSetWeight.Classify(r);
            string active2 = "NotGraded", p2 = "NotEvaluated", alt = "NotEvaluated", potentialRule = "no candidate cell and not a graded synergist";
            if (input.PotentialInputs.TryGetValue(key, out var pi))
            {
                active2 = pi.TargetMuscle ? pi.ActiveTier.ToString() : "NotGraded";
                var d = HypertrophicPotentialRules.Decide(pi); p2 = d.Level.ToString(); potentialRule = d.Reason;
                alt = HypertrophicPotentialAlternative.Decide(pi, ev?.Foundation ?? "-", r.Resolution).Level.ToString();
            }
            var reference = r.Magnitude?.ReferenceId;
            var refStatus = reference is not null && refs.TryGetValue(reference, out var rf) ? rf.Status.ToString() : "-";
            decimal? diff = candidate is null && legacy is null ? null : (candidate ?? 0m) - (legacy ?? 0m);
            var unknown = new List<string>();
            if (r.Participation == MuscleParticipation.Unknown) unknown.Add("participation unknown");
            if (r.Magnitude is null) unknown.Add("magnitude not estimated");
            if (r.Magnitude is { ReferenceId: null }) unknown.Add("no reference family");
            if (ev?.Kind == EvidenceKind.Insufficient) unknown.Add("no evidence");
            var undecided = new List<string>();
            if (r.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable) undecided.Add("magnitude cannot be estimated defensibly");
            if (r.Magnitude is not null && r.Resolution == MagnitudeResolution.ProvisionalLowConfidence) undecided.Add("the inherited value is neither demonstrated nor excluded");
            if (refStatus is "-" && r.Magnitude is { Value: > 0m }) undecided.Add("equivalence to a reference family cannot be stated");
            string reason = diff switch
            {
                null => "none: neither reading holds a number",
                0m => "none: the candidate carries the legacy number unchanged",
                _ when candidate is null => "the candidate carries participation without a number; the legacy number is available only as an explicit fallback",
                _ => "the candidate number differs from the legacy number"
            };
            var data = $"companion {r.Resolution}; numeric {D(legacy)}; evidence {(ev is null ? "none recorded" : ev.Kind + " (" + ev.Source + ")")}; reference {reference ?? "-"}";
            rows.Add(new(r.ExerciseId, r.Muscle, r.Portion, r.Participation.ToString(), knowledge.ToString(), r.Resolution.ToString(), r.Magnitude is { } mg ? (int)(mg.Value * 100m) : null,
                r.Magnitude?.Low is { } lo ? (int)(lo * 100m) : null, r.Magnitude?.High is { } hi ? (int)(hi * 100m) : null, r.Magnitude?.IntervalKind?.ToString() ?? "-",
                ev?.Kind.ToString() ?? "-", ev?.Foundation ?? "-", ev?.Confidence ?? "-", ev?.EvaluationState ?? "-", reference ?? "-", refStatus,
                active2, p2, alt, p2 == "NotEvaluated" ? "NotEvaluated" : $"{p2} ({ev?.Confidence ?? "-"}; {r.Resolution})", legacy, candidate, diff,
                data, potentialRule, string.Join("; ", unknown), string.Join("; ", undecided), reason));
        }
        rows = rows.OrderBy(x => x.ExerciseId, StringComparer.Ordinal).ThenBy(x => x.Muscle, StringComparer.Ordinal).ThenBy(x => x.Portion ?? "", StringComparer.Ordinal).ToList();
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ToTsv(rows).ToString()))).ToLowerInvariant();
        return new ShadowReport(rows, findings, fingerprint);
    }

    public static string Header => string.Join("\t", "exercise", "muscle", "participation", "knowledge", "resolution", "magnitude%", "range", "range_kind", "evidence_kind", "foundation", "confidence", "eval_state", "reference", "reference_status",
        "potential_active", "potential_p2", "potential_alt", "intrinsic_priority", "legacy", "candidate", "difference", "data_used", "rule", "unknown", "undecided", "difference_reason");

    public static StringBuilder ToTsv(IEnumerable<ShadowRow> rows)
    {
        var sb = new StringBuilder(); sb.Append(Header).Append('\n');
        foreach (var r in rows)
            sb.Append(string.Join("\t", r.ExerciseId, r.Muscle, r.Participation, r.Knowledge, r.Resolution, P(r.MagnitudePercent), r.RangeLow is null ? "-" : FormattableString.Invariant($"{r.RangeLow}-{r.RangeHigh}"), r.RangeKind, r.EvidenceKind, r.Foundation, r.Confidence, r.EvaluationState,
                r.ReferenceId, r.ReferenceStatus, r.PotentialActive, r.PotentialP2, r.PotentialAlternative, r.IntrinsicPriority, D(r.LegacyValue), D(r.CandidateValue), D(r.Difference), r.DataUsed, r.Rule, r.Unknown, r.Undecided, r.DifferenceReason)).Append('\n');
        return sb;
    }
}

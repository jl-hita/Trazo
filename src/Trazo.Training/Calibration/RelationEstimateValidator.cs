namespace Trazo.Training.Calibration;

/// <summary>
/// The semantic rules that keep participation, magnitude, resolution and reference apart. It reports every problem and repairs nothing. A relation that passes can be read without guessing;
/// a combination that would force an unknown into a number is refused here.
/// </summary>
public static class RelationEstimateValidator
{
    /// <summary>The widest a range may be and still let a resolution of Quantified stand: a range wider than four tenths does not carry a tenth of its own.</summary>
    public const decimal QuantifiedMaximumWidth = 0.4m;

    public static IReadOnlyList<string> Validate(RelationEstimate e, Func<string, StimulusReference?> references)
    {
        var p = new List<string>();
        var id = $"{e.ExerciseId}/{e.Muscle}{(e.Portion is null ? "" : "(" + e.Portion + ")")}";
        if (string.IsNullOrWhiteSpace(e.ExerciseId) || string.IsNullOrWhiteSpace(e.Muscle)) p.Add($"{id}: exercise and muscle are required");
        var m = e.Magnitude;
        var present = e.Participation is MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist or MuscleParticipation.Marginal;

        if (m is not null)
        {
            if (MuscleContribution.Refusal(m.Value) is { } why) p.Add($"{id}: value {why}");
            if (m.Value == 0m && (e.Participation != MuscleParticipation.NotInvolved || m.ZeroMeaning is null)) p.Add($"{id}: a zero exists only for a muscle that is NotInvolved and carries its meaning");
            if (m.Value > 0m && e.Participation is MuscleParticipation.NotInvolved) p.Add($"{id}: a muscle that is NotInvolved cannot carry a value above zero");
            if (m.Value > 0m && m.ZeroMeaning is not null) p.Add($"{id}: a zero meaning on a value above zero");
            if ((m.Low is null) != (m.High is null) || (m.Low is null) != (m.IntervalKind is null)) p.Add($"{id}: the range needs a low, a high and a kind, or none of them");
            if (m.Low is { } lo && m.High is { } hi)
            {
                if (!(0m <= lo && lo <= m.Value && m.Value <= hi && hi <= 1m)) p.Add($"{id}: the range {lo}-{hi} does not contain the value {m.Value} inside 0..1");
                if (m.IntervalKind is Calibration.IntervalKind.Statistical && !m.Method.Contains("statistic", StringComparison.OrdinalIgnoreCase)) p.Add($"{id}: a statistical interval must say how it was computed");
            }
            if (string.IsNullOrWhiteSpace(m.Method)) p.Add($"{id}: the method of the estimate is required");
        }

        switch (e.Resolution)
        {
            case MagnitudeResolution.NotEvaluated:
                if (m is not null) p.Add($"{id}: NotEvaluated carries no magnitude");
                break;
            case MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable:
                if (m is not null) p.Add($"{id}: a magnitude that cannot be estimated carries no number (not even a zero)");
                if (!present) p.Add($"{id}: participation-only needs a participation that is shown (Principal, RelevantSynergist or Marginal)");
                break;
            case MagnitudeResolution.ProvisionalLowConfidence:
                if (m is null) p.Add($"{id}: a provisional estimate carries its value");
                else if (m.Value > 0m && m.Provenance is EstimateProvenance.MeasuredRatio) p.Add($"{id}: a provisional estimate is not a measured ratio");
                break;
            case MagnitudeResolution.ReasonedEstimate:
            case MagnitudeResolution.Quantified:
                if (m is null) { p.Add($"{id}: {e.Resolution} carries its value"); break; }
                if (e.EvidenceIds.Count == 0) p.Add($"{id}: {e.Resolution} needs at least one evidence link");
                if (m.Provenance is EstimateProvenance.Inherited) p.Add($"{id}: an inherited value that nobody checked cannot be {e.Resolution}");
                if (m.Value > 0m)
                {
                    var reference = m.ReferenceId is null ? null : references(m.ReferenceId);
                    if (reference is null) p.Add($"{id}: {e.Resolution} needs a reference family");
                    else if (reference.Status == ReferenceStatus.NotEstablished) p.Add($"{id}: nothing can be {e.Resolution} against a reference that is not established");
                    else if (!string.Equals(reference.Muscle, e.Muscle, StringComparison.Ordinal) || !string.Equals(reference.Portion, e.Portion, StringComparison.Ordinal)) p.Add($"{id}: the reference {reference.Id} belongs to another muscle or portion");
                }
                if (e.Resolution == MagnitudeResolution.Quantified)
                {
                    if (m.Value > 0m && m.ReferenceId is { } qr && references(qr) is { Status: not ReferenceStatus.Established }) p.Add($"{id}: Quantified needs an established reference");
                    if (m.IntervalKind is not (Calibration.IntervalKind.Statistical or Calibration.IntervalKind.Observed)) p.Add($"{id}: Quantified needs a statistical or observed interval, not a judgement");
                    else if (m.High - m.Low > QuantifiedMaximumWidth) p.Add($"{id}: Quantified needs an interval no wider than {QuantifiedMaximumWidth}");
                }
                else if (m.Value > 0m && m.IntervalKind is Calibration.IntervalKind.Statistical) p.Add($"{id}: a reasoned estimate has a judgement or extrapolation range, not a statistical one");
                break;
        }

        // Participation against resolution: an unknown participation is never quantified or reasoned; it may only carry an inherited working value.
        if (e.Participation == MuscleParticipation.Unknown && e.Resolution is MagnitudeResolution.Quantified or MagnitudeResolution.ReasonedEstimate)
            p.Add($"{id}: the participation is unknown, so the magnitude cannot be {e.Resolution}");
        if (e.Participation == MuscleParticipation.Unknown && e.Resolution == MagnitudeResolution.ProvisionalLowConfidence && m is not null && m.Provenance != EstimateProvenance.Inherited)
            p.Add($"{id}: with the participation unknown only an inherited working value may be kept");
        if (e.Participation == MuscleParticipation.NotInvolved && e.Resolution is MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable) p.Add($"{id}: NotInvolved cannot be participation-only");
        if (e.Participation == MuscleParticipation.NotInvolved && string.IsNullOrWhiteSpace(e.ParticipationBasis)) p.Add($"{id}: NotInvolved needs the ground on which it is stated");
        if (e.Participation == MuscleParticipation.NotInvolved && e.Resolution is MagnitudeResolution.Quantified or MagnitudeResolution.ReasonedEstimate or MagnitudeResolution.ProvisionalLowConfidence && m is null)
            p.Add($"{id}: a relation that is not involved and has no number has no magnitude to resolve (its resolution is NotEvaluated)");
        return p;
    }

    /// <summary>Validation of a whole set: every relation, plus that one muscle of one exercise is stated once.</summary>
    public static IReadOnlyList<string> ValidateSet(IEnumerable<RelationEstimate> relations, IEnumerable<StimulusReference> references)
    {
        var refs = references.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var all = relations.ToList(); var p = new List<string>();
        foreach (var dup in all.GroupBy(r => (r.ExerciseId, r.Muscle, r.Portion)).Where(g => g.Count() > 1)) p.Add($"{dup.Key.ExerciseId}/{dup.Key.Muscle}: stated {dup.Count()} times");
        foreach (var r in all) p.AddRange(Validate(r, id => refs.GetValueOrDefault(id)));
        return p;
    }
}

/// <summary>Validation of the reference families.</summary>
public static class StimulusReferenceValidator
{
    public static IReadOnlyList<string> Validate(IEnumerable<StimulusReference> references)
    {
        var p = new List<string>();
        var list = references.ToList();
        foreach (var dup in list.GroupBy(r => r.Id, StringComparer.Ordinal).Where(g => g.Count() > 1)) p.Add($"reference {dup.Key}: defined {dup.Count()} times");
        foreach (var r in list)
        {
            if (string.IsNullOrWhiteSpace(r.Id) || string.IsNullOrWhiteSpace(r.Muscle)) p.Add($"reference {r.Id}: id and muscle are required");
            if (r.Version < 1) p.Add($"reference {r.Id}: the version starts at 1");
            if (string.IsNullOrWhiteSpace(r.Limitations)) p.Add($"reference {r.Id}: the limitations are required");
            if (r.Confidence is not ("Low" or "Moderate" or "High")) p.Add($"reference {r.Id}: confidence is Low, Moderate or High");
            if (r.Status == ReferenceStatus.NotEstablished && r.ReferenceExercises.Count > 0) p.Add($"reference {r.Id}: a reference that is not established names no exercise (it would be a guess)");
            if (r.Status != ReferenceStatus.NotEstablished && (r.ReferenceExercises.Count == 0 || string.IsNullOrWhiteSpace(r.Definition))) p.Add($"reference {r.Id}: a defined reference needs its exercises and its definition");
            if (r.Status == ReferenceStatus.Established && r.EvidenceIds.Count == 0) p.Add($"reference {r.Id}: an established reference needs evidence");
            if (r.Status == ReferenceStatus.Established && r.Confidence == "Low") p.Add($"reference {r.Id}: an established reference cannot have low confidence");
        }
        return p;
    }
}

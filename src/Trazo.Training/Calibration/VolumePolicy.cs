namespace Trazo.Training.Calibration;

/// <summary>What a consumer does with a relation whose magnitude is not estimable (participation shown, no number).</summary>
public enum NonEstimablePolicy
{
    /// <summary>A. The historical number is projected only for the consumers that still read it; the new model reports no number.</summary>
    HistoricalProjectionOnly,
    /// <summary>B. The relation is excluded from every volume calculation; its participation stays in the scientific model.</summary>
    ExcludeFromVolume,
    /// <summary>C. The historical number stays as an explicit, marked fallback while the new model shows that the magnitude is not estimated.</summary>
    ExplicitFallback
}

/// <summary>Where the sets of a relation are accounted.</summary>
public enum VolumeBucket { Equivalent, Inherited, Fallback, Unquantified, None }

public readonly record struct AccountedWeight(decimal Value, VolumeBucket Bucket, bool Counts);

public static class VolumeAccounting
{
    /// <summary>
    /// The weight a relation gets under a policy. <paramref name="legacy"/> is the number the historical numeric set holds for the pair (null when it holds none). Equivalent: reasoned or quantified magnitude.
    /// Inherited: a provisional working value. Fallback: the historical number of a not-estimable relation (policy C only; marked). Unquantified: participation without any number. None: nothing to say.
    /// <paramref name="forGenerator"/> asks what the plan-making consumer sees: under A it still sees the historical number, under B it does not.
    /// </summary>
    public static AccountedWeight Of(RelationEstimate? relation, decimal? legacy, NonEstimablePolicy policy, bool forGenerator)
    {
        if (relation is null) return legacy is { } l && l > 0m ? new(l, VolumeBucket.Inherited, true) : new(0m, VolumeBucket.None, false);
        var weight = EquivalentSetWeight.Of(relation, WeightPolicy.IncludeProvisional);
        if (weight.Value is { } v && v > 0m)
            return new(v, relation.Resolution is MagnitudeResolution.Quantified or MagnitudeResolution.ReasonedEstimate ? VolumeBucket.Equivalent : VolumeBucket.Inherited, true);
        var participates = relation.Participation is MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist or MuscleParticipation.Marginal;
        var hasLegacy = legacy is { } h && h > 0m;
        if (relation.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable || (participates && relation.Magnitude is null) || (relation.Participation == MuscleParticipation.Unknown && hasLegacy))
        {
            var useLegacy = hasLegacy && (policy == NonEstimablePolicy.ExplicitFallback || (policy == NonEstimablePolicy.HistoricalProjectionOnly && forGenerator));
            if (useLegacy) return new(legacy!.Value, VolumeBucket.Fallback, true);
            return new(0m, participates || hasLegacy ? VolumeBucket.Unquantified : VolumeBucket.None, false);
        }
        return new(0m, VolumeBucket.None, false);
    }
}

namespace Trazo.Training.Calibration;

/// <summary>How the weights of a set are read by a consumer. The choice is explicit: a consumer never discovers it by finding a number.</summary>
public enum WeightPolicy
{
    /// <summary>The compatibility reading: every value the set carries counts, including inherited working values (what the generator does today).</summary>
    IncludeProvisional,
    /// <summary>Only values of a reasoned or quantified estimate count; provisional working values do not.</summary>
    ReasonedAndQuantifiedOnly
}

/// <summary>What one set of an exercise counts for one muscle, and what it does not say.</summary>
public readonly record struct WeightReading(decimal? Value, bool Counts, bool UnquantifiedParticipation)
{
    /// <summary>The number to add; zero only because nothing is added. It is an arithmetic convenience at the boundary, never a statement about the muscle.</summary>
    public decimal ToAdd => Value ?? 0m;
}

public static class EquivalentSetWeight
{
    /// <summary>The weight of one set under a policy. A relation with no number never returns a value, and the participation that has no number is flagged and counted apart.</summary>
    public static WeightReading Of(RelationEstimate? e, WeightPolicy policy)
    {
        if (e is null) return new(null, false, false);
        var participates = e.Participation is MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist or MuscleParticipation.Marginal;
        if (e.Magnitude is null || e.Resolution is MagnitudeResolution.NotEvaluated or MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable)
            return new(null, false, participates && e.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable);
        var counts = policy == WeightPolicy.IncludeProvisional || e.Resolution is MagnitudeResolution.Quantified or MagnitudeResolution.ReasonedEstimate;
        return counts ? new(e.Magnitude.Value, e.Magnitude.Value > 0m, false) : new(null, false, false);
    }

    /// <summary>What the selector's "takes part" question may use: true only when a number counts. Participation without a number does not make an exercise a multi-muscle exercise.</summary>
    public static bool CountsAsContribution(RelationEstimate? e, WeightPolicy policy) => Of(e, policy).Counts;

    /// <summary>What the relation is, in the five readings that must not be collapsed.</summary>
    public static RelationKnowledge Classify(RelationEstimate? e) => e switch
    {
        null => RelationKnowledge.NotDeclared,
        { Participation: MuscleParticipation.NotInvolved, Magnitude: { Value: 0m } } => RelationKnowledge.ExplicitZero,
        { Participation: MuscleParticipation.NotInvolved } => RelationKnowledge.NotInvolved,
        { Participation: MuscleParticipation.Unknown, Magnitude: null } => RelationKnowledge.ParticipationUnknown,
        { Magnitude: null, Resolution: MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable } => RelationKnowledge.ParticipatesMagnitudeNotEstimated,
        { Magnitude: null } => RelationKnowledge.ParticipationUnknown,
        _ => RelationKnowledge.Valued
    };
}

/// <summary>
/// The only place where a relation is turned back into the single number the legacy consumers read. It is lossy by design and says so in its name: participation without a number,
/// unknown participation and not-declared relations all become "nothing to add" for a consumer that can read nothing else, and the loss is reported with them.
/// </summary>
public static class LossyLegacyProjection
{
    public sealed record Projection(IReadOnlyDictionary<(string Exercise, string Muscle), decimal> Values, int RelationsWithoutNumber);

    public static Projection Project(IEnumerable<RelationEstimate> relations, WeightPolicy policy = WeightPolicy.IncludeProvisional)
    {
        var values = new Dictionary<(string, string), decimal>(); var lost = 0;
        foreach (var r in relations)
        {
            var w = EquivalentSetWeight.Of(r, policy);
            if (w.Value is { } v && v > 0m) values[(r.ExerciseId, r.Muscle)] = v; else if (r.Participation != MuscleParticipation.NotInvolved) lost++;
        }
        return new(values, lost);
    }
}

/// <summary>The reading of the legacy sets (values 0, 0.5, 1.0 and the catalogue role) in the new vocabulary, without inventing what they never said.</summary>
public static class LegacyContributionAdapter
{
    /// <summary>
    /// A legacy value of a muscle of an exercise. A value above zero is a provisional inherited working value; its participation is the catalogue ROLE (primary or listed secondary),
    /// which is a role and not an evidence class. A legacy zero is read as unknown participation with no magnitude: the legacy sets do not say whether a zero was evaluated.
    /// A relation the legacy set does not state is NotDeclared (null).
    /// </summary>
    public static RelationEstimate? FromLegacy(string exerciseId, string muscle, decimal? value, bool primaryRole)
    {
        if (value is null) return null;
        if (value == 0m)
            return new(exerciseId, muscle, null, MuscleParticipation.Unknown, null, MagnitudeResolution.NotEvaluated, null, []);
        return new(exerciseId, muscle, null, primaryRole ? MuscleParticipation.Principal : MuscleParticipation.RelevantSynergist,
            new(value.Value, null, null, null, null, EstimateProvenance.Inherited, "legacy catalogue role (1.0 primary, 0.5 secondary)"),
            MagnitudeResolution.ProvisionalLowConfidence, "catalogue role (legacy), not an evidence class", [],
            "Participation is the catalogue role of the legacy set.");
    }
}

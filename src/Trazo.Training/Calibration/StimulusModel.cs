namespace Trazo.Training.Calibration;

// The integrated model of F12.16: participation, magnitude, resolution, reference and evidence are five different things and each has its own type.
// NOTHING in this namespace is read by the generator, the selector, the statistics or any configuration in force: it is the inert candidate layer that a
// future contribution-set schema would carry. A test keeps it that way (no other namespace of the product refers to it).

/// <summary>What the muscle does in the exercise. It is a statement about participation, never about size.</summary>
public enum MuscleParticipation
{
    /// <summary>There is a ground to say the muscle takes no relevant part.</summary>
    NotInvolved,
    /// <summary>A prime mover of the exercise.</summary>
    Principal,
    /// <summary>A synergist that takes a relevant part.</summary>
    RelevantSynergist,
    /// <summary>A muscle that takes part without a relevant share.</summary>
    Marginal,
    /// <summary>It is not known whether the muscle takes part. This is not NotInvolved and not a zero.</summary>
    Unknown
}

/// <summary>How far the magnitude of a relation has been established. It is a statement about the estimate, never about the muscle.</summary>
public enum MagnitudeResolution
{
    /// <summary>Quantified with sufficient evidence: an observed or statistical interval narrow enough to carry the stated step, from sources that agree.</summary>
    Quantified,
    /// <summary>Estimated with a reasonable foundation: a value and a judgement range from evidence of sufficient foundation, not calibrated against a direct reference.</summary>
    ReasonedEstimate,
    /// <summary>A provisional estimate of low confidence: the working value is kept as a convention (usually inherited) that the evidence neither demonstrates nor excludes.</summary>
    ProvisionalLowConfidence,
    /// <summary>The participation is shown and the magnitude cannot be estimated defensibly: there is NO number.</summary>
    ParticipationOnlyMagnitudeNotEstimable,
    /// <summary>Not evaluated: nothing is said about the magnitude and, possibly, about the participation.</summary>
    NotEvaluated
}

/// <summary>What kind of range accompanies a value. Only the first two are intervals of data; a judgement range is never called a confidence interval.</summary>
public enum IntervalKind { Statistical, Observed, Extrapolation, Judgement }

/// <summary>Where a value comes from.</summary>
public enum EstimateProvenance
{
    /// <summary>Inherited from the legacy primary or secondary role of the catalogue and not checked against evidence.</summary>
    Inherited,
    /// <summary>Inherited and checked: the evidence does not exclude it (a supported relation).</summary>
    InheritedAndChecked,
    /// <summary>Derived from a measured ratio.</summary>
    MeasuredRatio,
    /// <summary>Proposed by a documented rule of the evidence work.</summary>
    ProposalRule
}

/// <summary>The meaning of an explicit zero. A zero exists only with a meaning; it is never the way to say "unknown".</summary>
public enum ZeroMeaning
{
    /// <summary>The muscle takes no relevant part in the exercise, on stated grounds.</summary>
    NoRelevantParticipation
}

/// <summary>The status of a reference family: whether "100 %" has a defensible meaning for the muscle or portion.</summary>
public enum ReferenceStatus
{
    /// <summary>The family is defined and sustained by direct evidence.</summary>
    Established,
    /// <summary>The family is defined by convention or reasoning and is used provisionally.</summary>
    Provisional,
    /// <summary>No defensible family exists yet: nothing can be quantified against it.</summary>
    NotEstablished
}

/// <summary>The five readings of one muscle of one exercise that must never be collapsed into a number.</summary>
public enum RelationKnowledge
{
    /// <summary>No relation was declared: nothing is said (not "does not take part").</summary>
    NotDeclared,
    /// <summary>It does not take part, on stated grounds, and carries no number.</summary>
    NotInvolved,
    /// <summary>An explicit zero: NotInvolved with the value 0 and its meaning.</summary>
    ExplicitZero,
    /// <summary>It takes part and the magnitude is not estimated: no number.</summary>
    ParticipatesMagnitudeNotEstimated,
    /// <summary>It is not known whether it takes part.</summary>
    ParticipationUnknown,
    /// <summary>It takes part and the relation carries a value.</summary>
    Valued
}

/// <summary>A reference family of equivalent sets for a muscle or one portion of it (what "100 %" means). The references are not interchangeable between muscles or portions.</summary>
public sealed record StimulusReference(
    string Id, string Muscle, string? Portion, ReferenceStatus Status, string Definition, IReadOnlyList<string> ReferenceExercises,
    IReadOnlyList<string> EvidenceIds, string Confidence, string Limitations, int Version);

/// <summary>The size of a relation, relative to the reference of the muscle. Stored on the scale of tenths, which is a storage format and says nothing about precision.</summary>
public sealed record StimulusMagnitude(
    decimal Value, decimal? Low, decimal? High, IntervalKind? IntervalKind, string? ReferenceId, EstimateProvenance Provenance, string Method, ZeroMeaning? ZeroMeaning = null);

/// <summary>One relation of the candidate layer: the exercise, the muscle (and portion), what the muscle does, how big the contribution is when that is known, and how far it is known.</summary>
public sealed record RelationEstimate(
    string ExerciseId, string Muscle, string? Portion, MuscleParticipation Participation, StimulusMagnitude? Magnitude, MagnitudeResolution Resolution,
    string? ParticipationBasis, IReadOnlyList<string> EvidenceIds, string? Note = null);

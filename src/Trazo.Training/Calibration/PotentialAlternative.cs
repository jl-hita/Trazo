namespace Trazo.Training.Calibration;

/// <summary>
/// An alternative to the universal ceiling of Medium that P2-candidate-1 puts on synergists. It exists to be compared with the candidate rule, never to replace it: the ceiling of P2 is a conservative, revisable
/// rule and not a physiological law. A synergist may be High only when its participation is shown to be relevant, the growth evidence is direct for the relation itself, the foundation is Solid or Reasonable and the
/// magnitude is a reasoned or quantified estimate. Everything else is the rule of P2.
/// </summary>
public static class HypertrophicPotentialAlternative
{
    public const string RuleVersion = "P2-alt-synergist-1";

    public static PotentialDecision Decide(PotentialInput i, string foundation, MagnitudeResolution resolution)
    {
        var p2 = HypertrophicPotentialRules.Decide(i);
        var qualifies = !i.TargetMuscle && i.Participation == MuscleParticipation.RelevantSynergist && i.Evidence == GrowthEvidence.Direct
            && foundation is "Solid" or "Reasonable" && resolution is MagnitudeResolution.ReasonedEstimate or MagnitudeResolution.Quantified;
        return qualifies ? new(PotentialLevel.High, true, "Relevant synergist with direct growth evidence, a sufficient foundation and a reasoned magnitude: High under the alternative.", false, true) : p2;
    }
}

/// <summary>What a direct trial found when the exercise was compared with the reference exercise of the muscle at a matched protocol (F12.18).</summary>
public enum ComparativeOutcome
{
    /// <summary>No trial compares the exercise with the reference exercise for this muscle.</summary>
    NoComparison,
    /// <summary>The trial reports no difference from the reference exercise.</summary>
    NoDifference,
    /// <summary>The trial reports a smaller effect than the reference exercise.</summary>
    LowerThanReference,
    /// <summary>The trial reports a larger effect than the reference exercise.</summary>
    HigherThanReference
}

/// <summary>
/// The second variant of the synergist rule (F12.18). It keeps every condition of the first alternative and adds the one the three reviewed cases showed to matter: a synergist is graded High only when a direct
/// trial that compared it with the reference exercise at a matched protocol found no difference from it (or more). Direct evidence that the exercise grows the muscle is not enough: a row that grows the
/// elbow flexors at half the rate of a curl is a good stimulus and not an equal one. No number is needed to apply it and none is invented: the outcome is the one the trial reports.
/// Like the first alternative it is a variant to evaluate in shadow, not the candidate rule.
/// </summary>
public static class HypertrophicPotentialAlternative2
{
    public const string RuleVersion = "P2-alt-synergist-2";

    public static PotentialDecision Decide(PotentialInput i, string foundation, MagnitudeResolution resolution, ComparativeOutcome comparison)
    {
        var first = HypertrophicPotentialAlternative.Decide(i, foundation, resolution);
        if (first.Level != PotentialLevel.High || i.TargetMuscle) return first;
        return comparison is ComparativeOutcome.NoDifference or ComparativeOutcome.HigherThanReference
            ? new(PotentialLevel.High, true, "Relevant synergist with direct growth evidence, a sufficient foundation, a reasoned magnitude and a direct comparison with the reference exercise that found no difference: High.", false, true)
            : HypertrophicPotentialRules.Decide(i);
    }
}

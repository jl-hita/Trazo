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

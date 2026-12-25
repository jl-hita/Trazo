namespace Trazo.Training.Calibration;

// The candidate model of the intrinsic hypertrophic potential of an exercise for a muscle or portion (F12.16). It is NOT the programme priority (what a plan needs: redundancy, fatigue,
// time, equipment, continuity) and NOT the functional role; those are other dimensions. It never reads a magnitude: PotentialInput has no field for one, so the contribution cannot
// leak into the level. Inert: the active rule (F5.7) is untouched and no selector reads this.

public enum PotentialLevel { High, Medium, Low, NotEvaluated }

/// <summary>The growth evidence of the relation itself. EMG and force models are not growth and map to None.</summary>
public enum GrowthEvidence { None, Indirect, Direct }

public enum PotentialBasis { DirectEvidence, IndirectEvidence, ReasonedInference, ProgrammingHeuristic, PatternDefault }

/// <summary>What the model needs to grade one exercise for one muscle: the active tier and its basis, the rule that gave it, what the muscle is in the exercise, and the growth evidence.</summary>
public sealed record PotentialInput(
    string ExerciseId, string Muscle, string? Portion, PotentialLevel ActiveTier, PotentialBasis Basis, string Confidence, string RuleCode,
    bool TargetMuscle, MuscleParticipation Participation, GrowthEvidence Evidence);

public sealed record PotentialDecision(PotentialLevel Level, bool EligibleForGrading, string Reason, bool CappedByConfidence, bool RaisedByEvidence);

public static class HypertrophicPotentialRules
{
    public const string RuleVersion = "P2-candidate-1";

    private static readonly string[] IsolationCodes = ["ISOLATION", "PAIR-LATERAL", "PAIR-FLY", "OVERHEAD-ANALOGY"];

    /// <summary>
    /// 1. Scope is the role: a muscle that is not involved, or that is not a target and is not shown to take a relevant part, is not graded (NotEvaluated, never Low).
    /// 2. A relevant synergist is eligible; it is graded only on growth evidence of its own, at most Medium, and otherwise stays NotEvaluated and eligible (not Low).
    /// 3. A target muscle starts from the active tier. NotEvaluated stays NotEvaluated.
    /// 4. An isolation exercise with direct growth evidence for the relation is High: isolation is not penalised for being single-joint.
    /// 5. A High that rests on reasoning of low confidence only (no growth evidence, basis not direct or indirect) is capped at Medium: low confidence does not become High by default.
    /// 6. A compound is never raised for involving more muscles: the input has no count of muscles.
    /// </summary>
    public static PotentialDecision Decide(PotentialInput i)
    {
        // The scope is the role in the exercise. A target muscle (a primary of the catalogue) whose participation the registry could not document keeps its active tier: that the evidence is missing
        // does not mean the muscle does not work. A muscle that is not a target is graded only when its participation is shown to be relevant.
        if (i.Participation == MuscleParticipation.NotInvolved || (!i.TargetMuscle && i.Participation is MuscleParticipation.Unknown or MuscleParticipation.Marginal))
            return new(PotentialLevel.NotEvaluated, false, "Out of scope: the muscle is not shown to take a relevant part.", false, false);
        if (!i.TargetMuscle)
            return i.Evidence == GrowthEvidence.Direct
                ? new(PotentialLevel.Medium, true, "Relevant synergist with direct growth evidence: graded Medium at most.", false, false)
                : new(PotentialLevel.NotEvaluated, true, "Relevant synergist without growth evidence of its own: eligible, not graded (not Low).", false, false);
        if (i.ActiveTier == PotentialLevel.NotEvaluated)
            return new(PotentialLevel.NotEvaluated, true, "No basis to grade the muscle in the active rule: stays NotEvaluated, not Low.", false, false);

        var level = i.ActiveTier; var raised = false;
        if (IsolationCodes.Contains(i.RuleCode, StringComparer.Ordinal) && i.Evidence == GrowthEvidence.Direct && level != PotentialLevel.High)
        { level = PotentialLevel.High; raised = true; }
        var capped = false;
        if (level == PotentialLevel.High && !HasGround(i)) { level = PotentialLevel.Medium; capped = true; }
        return new(level, true, raised ? "Isolation exercise with direct growth evidence for the muscle." : capped ? "High rested on low-confidence reasoning only: capped at Medium." : "Active tier kept.", capped, raised);
    }

    /// <summary>A High needs growth evidence of the relation, a direct or indirect basis, or a confidence above Low.</summary>
    public static bool HasGround(PotentialInput i) =>
        i.Evidence != GrowthEvidence.None || i.Basis is PotentialBasis.DirectEvidence or PotentialBasis.IndirectEvidence || !string.Equals(i.Confidence, "Low", StringComparison.Ordinal);

    public static IReadOnlyList<string> Validate(PotentialInput i, PotentialDecision d)
    {
        var p = new List<string>(); var id = $"{i.ExerciseId}/{i.Muscle}";
        if (d.Level != PotentialLevel.NotEvaluated && !i.TargetMuscle && i.Participation is not (MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist)) p.Add($"{id}: graded outside the scope of participation");
        if (d.Level != PotentialLevel.NotEvaluated && i.Participation == MuscleParticipation.NotInvolved) p.Add($"{id}: a muscle that is not involved was graded");
        if (d.Level == PotentialLevel.High && !HasGround(i)) p.Add($"{id}: High without growth evidence, a direct or indirect basis or a confidence above Low");
        if (d.Level == PotentialLevel.High && !i.TargetMuscle) p.Add($"{id}: a synergist cannot be High");
        if (i.ActiveTier == PotentialLevel.NotEvaluated && d.Level == PotentialLevel.Low) p.Add($"{id}: NotEvaluated became Low");
        if (!d.EligibleForGrading && d.Level != PotentialLevel.NotEvaluated) p.Add($"{id}: not eligible but graded");
        return p;
    }
}

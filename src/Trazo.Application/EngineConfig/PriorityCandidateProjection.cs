namespace Trazo.Application.EngineConfig;

// F5.7: a TRANSITIONAL projection of the candidate onto the engine's one-integer priority model, so that the offline shadow (F5.4) can run the REAL generator
// against it. It is lossy by construction: one integer per exercise cannot say "High for this muscle group" or "Variant for that lift", and the generator still
// applies its own tolerance, novelty and level corrections on top. It is evidence about what the candidate classification does inside today's selection, never
// the final hierarchical rule and never a proposal to activate integers. Tiers are spaced further apart than the 20-point pool window, so a tier is not
// blended with the next one inside the pool.

public static class PriorityCandidateProjection
{
    /// <summary>Hypertrophy tiers: High 96, Medium and NotEvaluated 70 (neutral), Low 44.</summary>
    public static int Of(HypertrophyTier tier) => tier switch { HypertrophyTier.High => 96, HypertrophyTier.Low => 44, _ => 70 };

    /// <summary>Lift roles: competition 96, specific variant 84, complementary 70, accessory 56, not evaluated 50, general preparation / no transfer 40.</summary>
    public static int Of(LiftRole role) => role switch
    {
        LiftRole.Competition => 96, LiftRole.SpecificVariant => 84, LiftRole.Complementary => 70, LiftRole.Accessory => 56, LiftRole.NotEvaluated => 50, _ => 40
    };

    /// <summary>
    /// Hypertrophy projection: the best tier among the exercise's primary groups; an exercise with no primary group keeps its legacy priority (it is not rated).
    /// </summary>
    public static PriorityModelContent ForHypertrophy(PriorityCandidateSet set, PriorityModelContent legacy) =>
        new(legacy.LegacyPriority.ToDictionary(p => p.Key, p =>
        {
            var cells = set.Hypertrophy.Where(c => c.ExerciseId == p.Key).ToArray();
            return cells.Length == 0 ? p.Value : cells.Min(c => PriorityCandidateRules.HypertrophyRank(c.Tier)) switch { 0 => 96, 1 => 70, _ => 44 };
        }, StringComparer.Ordinal), legacy.LiftSpecificity);

    /// <summary>
    /// Strength projection: an exercise that is the pattern's lift or related to it takes the best role it has for any lift of its own pattern; an exercise with no
    /// relation to a lift takes its hypertrophy tier, because strength plans still fill accessory holes by muscle group (design 04 §4.3).
    /// </summary>
    public static PriorityModelContent ForStrength(PriorityCandidateSet set, PriorityModelContent legacy, IReadOnlyDictionary<string, string> patternOf) =>
        new(legacy.LegacyPriority.ToDictionary(p => p.Key, p =>
        {
            var lift = patternOf.TryGetValue(p.Key, out var pattern) ? PriorityLifts.LiftOfPattern(pattern) : null;
            if (lift is not null) return Of(set.RoleOf(p.Key, lift));
            var cells = set.Hypertrophy.Where(c => c.ExerciseId == p.Key).ToArray();
            return cells.Length == 0 ? p.Value : cells.Min(c => PriorityCandidateRules.HypertrophyRank(c.Tier)) switch { 0 => 96, 1 => 70, _ => 44 };
        }, StringComparer.Ordinal), legacy.LiftSpecificity);
}

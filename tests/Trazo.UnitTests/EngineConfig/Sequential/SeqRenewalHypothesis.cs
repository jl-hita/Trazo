using Trazo.Application.EngineConfig;

namespace Trazo.UnitTests.EngineConfig.Sequential;

// F5.10, decision D-27 (REJECTED for this version, see the decision register): this is the hypothesis that was studied and measured, kept in the test project as the
// evidence of why it was not adopted. It is NOT a product rule and nothing in the engine can reach it. How much the strict hierarchy of the F5.7 rule may yield to the renewal of ACCESSORIES. The F5.9 sequential study showed that a best tier
// with a single member repeats in 99 % of the holes (68 % of the accessory holes of hypertrophy have one), so an accessory could hold its slot indefinitely.
//
// The answer is a bounded, ordered exception to the order of the rule and not a score: an accessory slot of HYPERTROPHY, whose best tier has ONE member that
// the previous block already used for the Nth consecutive time, may take a candidate of the CONTIGUOUS tier (Medium, never the last-resort tier, never an
// unevaluated cell) when that candidate was not used in the previous block, is not discouraged and is substantially different in stimulus from what it
// replaces. Principal slots, declared lifts and everything in strength are untouched. The intrinsic classification is never changed, nothing is added up, and the
// best exercise returns to the slot as soon as it is no longer the one the previous block used. It is a CANDIDATE like the rest of the set: nothing in the
// engine calls it, and "N = 2" is a programming heuristic (an accessory may stay for two blocks), not a result of the evidence.

/// <summary>The versioned parameters of the renewal exception. A change here is a new rule version.</summary>
internal sealed record RenewalParameters(int MaxConsecutiveBlocks)
{
    public const string RuleVersion = "study-d27-hypothesis";

    /// <summary>Two blocks: the evidence does not say how long an accessory should stay, and the legacy rule renews every block; two keeps the best exercise for a full cycle of progression before the exception applies.</summary>
    public static readonly RenewalParameters Default = new(2);
}

internal static class StudyRenewal
{
    /// <summary>
    /// The F5.7 decision with the renewal exception applied. <paramref name="consecutiveBlocks"/> says, per exercise, in how many consecutive blocks (ending at the
    /// previous one) it held an accessory slot; <paramref name="substantiallyDifferent"/> answers whether the first exercise stimulates differently from the second
    /// (false when it is a very close variant, the same exercise or the catalog cannot say: the rule never guesses). The caller supplies both: this rule reads no
    /// history and no coefficient.
    /// </summary>
    public static PriorityDecision Decide(
        PriorityCandidateSet set, PriorityGap gap, IReadOnlyList<PriorityCandidateFact> eligible, IReadOnlyDictionary<string, int> consecutiveBlocks,
        Func<string, string, bool> substantiallyDifferent, RenewalParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(consecutiveBlocks);
        ArgumentNullException.ThrowIfNull(substantiallyDifferent);
        ArgumentNullException.ThrowIfNull(parameters);
        var strict = PriorityCandidateSelector.Decide(set, gap, eligible);
        if (strict.SelectedId is null || gap.Group is null || gap.PrincipalSlot || strict.EquivalenceSet.Count != 1 || strict.Trace.Contains("tolerance-moved", StringComparison.Ordinal))
            return strict;

        var facts = eligible.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var best = strict.SelectedId;
        if (!facts[best].UsedInPreviousBlock || consecutiveBlocks.GetValueOrDefault(best) < parameters.MaxConsecutiveBlocks) return strict;

        // strict.Order lists the chosen tier first and the others by tier and then by the deterministic tie-break: the first that qualifies is the one.
        foreach (var id in strict.Order.Skip(1))
        {
            var fact = facts[id];
            if (fact.UsedInPreviousBlock || fact.Tolerance != ToleranceState.Preferred) continue;
            if (set.HypertrophyOf(id, gap.Group) is not { Tier: HypertrophyTier.Medium }) continue;
            if (!substantiallyDifferent(id, best)) continue;
            var order = new[] { id }.Concat(strict.Order.Where(other => other != id)).ToArray();
            return strict with
            {
                SelectedId = id,
                Decisive = DecisiveCriterion.Rotation,
                Order = order,
                Trace = strict.Trace + $" renewal-after-{consecutiveBlocks.GetValueOrDefault(best)}-blocks replaced={best} rule={RenewalParameters.RuleVersion}"
            };
        }
        return strict with { Trace = strict.Trace + " renewal-no-alternative" };
    }
}

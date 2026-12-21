using System.Text;

namespace Trazo.Application.EngineConfig;

// F5.7: the hierarchical selection rule of the candidate (design 04 and revision 03): hard filters (done by the caller: this rule only receives eligible
// candidates) -> hole -> intrinsic tier -> ordered preferences -> deterministic tie-break. No sum, no weights, no points. Pure: the same input gives the
// same output, nothing reads a clock, a random source or the database, and every comparison ends in a total order. It is a CANDIDATE: no engine code calls it.

/// <summary>The state of the exercise for the person, as a preference of first order. It never changes the intrinsic classification and it never excludes.</summary>
public enum ToleranceState { Preferred, Discouraged }

/// <summary>An eligible candidate and the person-side facts the preferences need. <see cref="LegacyPriority"/> is only used to report, never to decide.</summary>
public sealed record PriorityCandidateFact(
    string ExerciseId, int LegacyPriority, bool HighAptitude = true, ToleranceState Tolerance = ToleranceState.Preferred,
    bool UsedInPreviousBlock = false, int UsesThisWeek = 0);

/// <summary>What the hole asks for. Exactly one intrinsic axis applies: a muscle group (hypertrophy) or a lift (strength).</summary>
public sealed record PriorityGap(string? Group, string? Lift, bool Leader, bool PrincipalSlot, int Seed)
{
    public static PriorityGap ForGroup(string group, bool principalSlot, int seed) => new(group, null, false, principalSlot, seed);
    public static PriorityGap ForLift(string lift, bool leader, int seed) => new(null, lift, leader, true, seed);
}

public sealed record PriorityDecision(
    string? SelectedId, DecisiveCriterion Decisive, IReadOnlyList<string> EquivalenceSet, IReadOnlyList<string> Order, bool Provisional, string Trace);

public static class PriorityCandidateSelector
{
    /// <summary>
    /// Chooses among the eligible candidates of one hole. A hole whose axis the set cannot rank at all (no cell for the group, no lift given) returns no
    /// selection and says so: the rule never invents a classification and never falls back silently to the legacy integer.
    /// </summary>
    public static PriorityDecision Decide(PriorityCandidateSet set, PriorityGap gap, IReadOnlyList<PriorityCandidateFact> eligible)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(gap);
        ArgumentNullException.ThrowIfNull(eligible);
        if (eligible.Count == 0) return new(null, DecisiveCriterion.Undeclared, [], [], false, "no-eligible-candidate");
        if ((gap.Group is null) == (gap.Lift is null)) return new(null, DecisiveCriterion.Undeclared, [], [], false, "invalid-gap: exactly one of group and lift");

        var pool = eligible.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToList();
        // A leader needs high load aptitude when anyone has it (as the engine already requires); nobody having it is not an exclusion of everyone.
        if (gap.Leader && pool.Any(c => c.HighAptitude)) pool = pool.Where(c => c.HighAptitude).ToList();

        // E3: the intrinsic rank of every candidate on the axis of the hole. A candidate the axis cannot rank (hypertrophy: no cell for this group) is not a source.
        var ranked = new List<(PriorityCandidateFact Fact, int Rank, bool Provisional)>();
        foreach (var c in pool)
        {
            if (gap.Group is not null)
            {
                var cell = set.HypertrophyOf(c.ExerciseId, gap.Group);
                if (cell is null) continue;
                ranked.Add((c, PriorityCandidateRules.HypertrophyRank(cell.Tier), cell.Tier == HypertrophyTier.NotEvaluated));
            }
            else
            {
                var role = set.RoleOf(c.ExerciseId, gap.Lift!);
                ranked.Add((c, PriorityCandidateRules.StrengthRank(role), role == LiftRole.NotEvaluated));
            }
        }
        if (ranked.Count == 0) return new(null, DecisiveCriterion.Undeclared, [], [], false, "no-source-for-the-axis");

        var intrinsic = gap.Group is not null ? DecisiveCriterion.IntrinsicPriority : DecisiveCriterion.LiftSpecificity;
        var tiers = ranked.GroupBy(r => r.Rank).OrderBy(g => g.Key).ToList();

        // The equivalence set is the best tier with candidates. If everyone in it is discouraged and a worse ACCEPTABLE tier has a preferred candidate, that tier
        // is looked at first; the last resort tier (hypertrophy: Low; strength: general preparation and no transfer) is never reached this way.
        var lastResort = gap.Group is not null ? 2 : 5;
        var chosenTier = tiers[0];
        var tierNote = "";
        if (chosenTier.All(r => r.Fact.Tolerance == ToleranceState.Discouraged))
        {
            var alternative = tiers.Skip(1).FirstOrDefault(g => g.Key < lastResort && g.Any(r => r.Fact.Tolerance == ToleranceState.Preferred));
            if (alternative is not null) { chosenTier = alternative; tierNote = $" tolerance-moved-to-tier-{alternative.Key}"; }
        }
        var set1 = chosenTier.ToList();
        var provisional = set1.Any(r => r.Provisional);

        // E4: preferences in a fixed order, then E5. Each key is part of one total order.
        var ordered = set1
            .OrderBy(r => r.Fact.Tolerance == ToleranceState.Preferred ? 0 : 1)
            .ThenBy(r => gap.PrincipalSlot ? (r.Fact.UsedInPreviousBlock ? 0 : 1) : (r.Fact.UsedInPreviousBlock ? 1 : 0))
            .ThenBy(r => r.Fact.UsesThisWeek)
            .ThenBy(r => PriorityTieBreak.Of(gap.Seed, r.Fact.ExerciseId))
            .ThenBy(r => r.Fact.ExerciseId, StringComparer.Ordinal)
            .ToList();
        var selected = ordered[0];

        var decisive = Decisive(gap, intrinsic, set1, ordered, selected, tierNote.Length > 0);
        if (decisive == intrinsic && selected.Provisional) decisive = DecisiveCriterion.UnevaluatedData;

        var order = ordered.Select(r => r.Fact.ExerciseId)
            .Concat(tiers.Where(g => g.Key != chosenTier.Key).OrderBy(g => g.Key).SelectMany(g => g.OrderBy(r => PriorityTieBreak.Of(gap.Seed, r.Fact.ExerciseId)).ThenBy(r => r.Fact.ExerciseId, StringComparer.Ordinal).Select(r => r.Fact.ExerciseId)))
            .ToArray();
        var trace = new StringBuilder()
            .Append(CultureInfoInvariant($"axis={(gap.Group is not null ? "group:" + gap.Group : "lift:" + gap.Lift)} tier={chosenTier.Key} set={set1.Count} provisional={provisional}{tierNote}"))
            .ToString();
        return new(selected.Fact.ExerciseId, decisive, set1.Select(r => r.Fact.ExerciseId).OrderBy(i => i, StringComparer.Ordinal).ToArray(), order, provisional, trace);
    }

    private static string CultureInfoInvariant(FormattableString s) => FormattableString.Invariant(s);

    /// <summary>The first criterion that separated the selected exercise from the others, in the order the rule applies them.</summary>
    private static DecisiveCriterion Decisive(
        PriorityGap gap, DecisiveCriterion intrinsic,
        List<(PriorityCandidateFact Fact, int Rank, bool Provisional)> set1, List<(PriorityCandidateFact Fact, int Rank, bool Provisional)> ordered,
        (PriorityCandidateFact Fact, int Rank, bool Provisional) selected, bool toleranceMovedTier)
    {
        if (toleranceMovedTier) return DecisiveCriterion.Tolerance;
        if (set1.Count == 1) return intrinsic;
        var others = ordered.Skip(1).ToList();
        if (others.Any(o => o.Fact.Tolerance != selected.Fact.Tolerance)) return DecisiveCriterion.Tolerance;
        if (others.Any(o => o.Fact.UsedInPreviousBlock != selected.Fact.UsedInPreviousBlock)) return gap.PrincipalSlot ? DecisiveCriterion.Continuity : DecisiveCriterion.Rotation;
        if (others.Any(o => o.Fact.UsesThisWeek != selected.Fact.UsesThisWeek)) return DecisiveCriterion.WeeklyVariety;
        return DecisiveCriterion.TieBreak;
    }
}

/// <summary>
/// The engine's deterministic tie-break (seed and id), reproduced here because the engine's own is internal to its assembly. A test pins the two together so
/// that they cannot drift apart: the candidate must break ties exactly as the active rule does.
/// </summary>
public static class PriorityTieBreak
{
    public static uint Of(int seed, string exerciseId)
    {
        unchecked
        {
            var hash = 2166136261u ^ (uint)seed;
            hash *= 16777619u;
            foreach (var character in exerciseId)
            {
                hash ^= char.ToLowerInvariant(character);
                hash *= 16777619u;
            }
            hash ^= hash >> 16;
            hash *= 0x85ebca6bu;
            hash ^= hash >> 13;
            return hash;
        }
    }
}

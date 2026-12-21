using System.Globalization;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Training;

namespace Trazo.UnitTests.EngineConfig;

// F5.5: a SYNTHETIC candidate rule, kept in the test project on purpose. It exists only to exercise every class of difference the
// comparison can report, so that the instrument is known to classify before anything real is compared with it. It is not a selection
// rule of the engine, it is not derived from any science, it is not published, it has no configuration that could be activated and
// nothing outside tests/ can reach it. What it "declares" as decisive is declared by construction, never verified: that is the point,
// because the comparator trusts the declaration of the side that decided and must be seen to do so (and to say "unexplained" when
// there is none).

/// <summary>How the synthetic candidate rule behaves at one gap. One mode per class the comparator can produce from a decision.</summary>
internal enum SyntheticMode
{
    /// <summary>Chooses exactly what the baseline chooses.</summary>
    Agree,
    IntrinsicPriority, MuscleCoverage, LiftSpecificity, Tolerance, Continuity, Rotation, Equipment, TieBreak, WeeklyVariety,
    /// <summary>Chooses a different exercise and declares the cell that decided it as not evaluated.</summary>
    UnevaluatedData,
    /// <summary>Chooses a different exercise and declares nothing: the comparator must say it cannot explain it.</summary>
    Undeclared,
    /// <summary>Throws: the gap must be a technical error and the run must go on.</summary>
    Throw
}

internal static class SyntheticModes
{
    public static readonly IReadOnlyList<SyntheticMode> All = Enum.GetValues<SyntheticMode>();

    /// <summary>A stable mode per gap, from a hash of the gap key (never from the clock or a random source), so a report is reproducible byte for byte.</summary>
    public static SyntheticMode ByGapKey(ShadowGap gap)
    {
        var hash = 2166136261u;
        foreach (var c in gap.Key) hash = unchecked((hash ^ c) * 16777619u);
        return All[(int)(hash % (uint)All.Count)];
    }

    public static DecisiveCriterion Declared(SyntheticMode mode) => mode switch
    {
        SyntheticMode.IntrinsicPriority => DecisiveCriterion.IntrinsicPriority,
        SyntheticMode.MuscleCoverage => DecisiveCriterion.MuscleCoverage,
        SyntheticMode.LiftSpecificity => DecisiveCriterion.LiftSpecificity,
        SyntheticMode.Tolerance => DecisiveCriterion.Tolerance,
        SyntheticMode.Continuity => DecisiveCriterion.Continuity,
        SyntheticMode.Rotation => DecisiveCriterion.Rotation,
        SyntheticMode.Equipment => DecisiveCriterion.Equipment,
        SyntheticMode.TieBreak => DecisiveCriterion.TieBreak,
        SyntheticMode.WeeklyVariety => DecisiveCriterion.WeeklyVariety,
        SyntheticMode.UnevaluatedData => DecisiveCriterion.UnevaluatedData,
        // Agree still names a criterion (the baseline's own), Undeclared is the point of the mode.
        SyntheticMode.Agree => DecisiveCriterion.IntrinsicPriority,
        _ => DecisiveCriterion.Undeclared
    };
}

/// <summary>The "current" side of a synthetic run: the eligible candidates by id, first one chosen. A stand-in for a rule in force, not the engine's.</summary>
internal sealed class SyntheticBaselineRule(string configurationId = "synthetic-config-0", string engineVersion = "0.42.0") : IShadowDecider
{
    public string RuleId => "synthetic-baseline";
    public string ConfigurationId => configurationId;
    public string EngineVersion => engineVersion;

    public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates)
    {
        var order = candidates.Where(c => c.DiscardedBy is null).Select(c => c.ExerciseId).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        return new(order.FirstOrDefault(), DecisiveCriterion.IntrinsicPriority, ShadowCandidates.FromFacts(candidates, order), configurationId);
    }
}

/// <summary>
/// The synthetic candidate. In each mode it picks another eligible exercise than the baseline (when there is another) and declares the
/// criterion of that mode. It never reads a database, a clock or a random source and it has no state.
/// </summary>
internal sealed class SyntheticCandidateRule(Func<ShadowGap, SyntheticMode>? modeOf = null, string configurationId = "synthetic-config-1", string engineVersion = "0.42.0") : IShadowDecider
{
    private readonly Func<ShadowGap, SyntheticMode> mode = modeOf ?? SyntheticModes.ByGapKey;
    public string RuleId => "synthetic-candidate";
    public string ConfigurationId => configurationId;
    public string EngineVersion => engineVersion;

    public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates)
    {
        var m = mode(gap);
        if (m == SyntheticMode.Throw) throw new InvalidOperationException("synthetic failure (detail that must never reach a report)");

        var baseline = candidates.Where(c => c.DiscardedBy is null).Select(c => c.ExerciseId).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var order = baseline.ToList();
        if (m != SyntheticMode.Agree && order.Count > 1)
        {
            // Another exercise than the baseline's first, which one depending on the mode so that the classes do not all pick the same.
            var index = 1 + (int)m % (order.Count - 1);
            if (m == SyntheticMode.UnevaluatedData)
            {
                var unknown = candidates.Where(c => c.DiscardedBy is null && !c.Evaluated).Select(c => c.ExerciseId).OrderBy(id => id, StringComparer.Ordinal).FirstOrDefault(id => id != baseline[0]);
                if (unknown is not null) index = order.IndexOf(unknown);
            }
            var chosen = order[index];
            order.RemoveAt(index);
            order.Insert(0, chosen);
        }
        return new(order.FirstOrDefault(), SyntheticModes.Declared(m), ShadowCandidates.FromFacts(candidates, order), configurationId);
    }
}

/// <summary>
/// Candidates for a synthetic gap taken from the real seed catalog: same movement pattern and goal, discarded by level and by material, and
/// "not evaluated" where the exercise's metadata was never reviewed. Facts only; it never decides.
/// </summary>
internal sealed class CatalogFactSource(IReadOnlyList<ExerciseCatalogItem> catalog) : IShadowCandidateSource
{
    private static readonly string[] Dumbbells = ["dumbbell", "bench"];

    public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap)
    {
        var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Beginner"] = 0, ["Intermediate"] = 1, ["Advanced"] = 2 };
        var level = rank.GetValueOrDefault(gap.Level, 0);
        return catalog
            .Where(i => i.IsActive && string.Equals(i.MovementPattern, gap.Pattern, StringComparison.OrdinalIgnoreCase)
                        && i.SuitableGoals.Any(g => string.Equals(g, gap.Goal, StringComparison.OrdinalIgnoreCase)))
            .Select(i =>
            {
                string? discarded = null;
                if (rank.GetValueOrDefault(i.MinimumExperience, 0) > level) discarded = "level";
                else if (!Allowed(i, gap.Equipment)) discarded = "equipment";
                return new ShadowCandidateFact(i.Id, !Unknown(i.Id), discarded);
            })
            .ToArray();
    }

    /// <summary>Every seed exercise is reviewed, so "data not evaluated" is simulated: a fixed seventh of the ids, chosen by hash, so the unknown-data class has something to act on.</summary>
    internal static bool Unknown(string id)
    {
        var hash = 2166136261u;
        foreach (var c in id) hash = unchecked((hash ^ c) * 16777619u);
        return hash % 7 == 0;
    }

    private static bool Allowed(ExerciseCatalogItem item, string equipment) => equipment switch
    {
        "full-gym" => true,
        "dumbbells" => item.RequiredEquipment.All(e => Dumbbells.Contains(e, StringComparer.OrdinalIgnoreCase)),
        _ => item.RequiredEquipment.Length == 0
    };

    /// <summary>A reproducible set of gaps over the real patterns of the catalog: pattern × goal × level × material × week × place × seed.</summary>
    public static IReadOnlyList<ShadowGap> Gaps(IReadOnlyList<ExerciseCatalogItem> catalog)
    {
        var gaps = new List<ShadowGap>();
        foreach (var pattern in catalog.Select(i => i.MovementPattern).Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal))
            foreach (var goal in new[] { "Hypertrophy", "Strength" })
                foreach (var level in new[] { "Beginner", "Intermediate", "Advanced" })
                    foreach (var equipment in new[] { "full-gym", "dumbbells", "none" })
                        foreach (var week in new[] { 1, 5 })
                            foreach (var seed in new[] { 1, 2 })
                                gaps.Add(new("synthetic-grid", week, 0, 0, pattern, goal, level, equipment, seed));
        return gaps;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"catalog-facts({catalog.Count})");
}

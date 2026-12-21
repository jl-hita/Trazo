using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.7: the candidate set built from the real seed catalog, and the CATALOG-LEVEL gaps the hierarchical rule is compared on. A catalog-level gap is "which
/// exercise would each rule rank first for this muscle group (or this lift), for this goal, level and material": it sees every eligible exercise at once and
/// none of the generator's other mechanics (rotation, weekly distribution, tolerance history), so it measures the classification, not a whole programme.
/// </summary>
internal static class PriorityCandidateFixture
{
    public static readonly IReadOnlyList<ExerciseCatalogItem> Catalog = Trazo.UnitTests.Planning.RealCatalog.Items();

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> PrimaryGroups { get; } = Catalog.ToDictionary(
        i => i.Id, i => (IReadOnlyList<string>)i.MuscleContributions.Where(c => c.Value == 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, string> PatternOf { get; } = Catalog.ToDictionary(i => i.Id, i => i.MovementPattern, StringComparer.Ordinal);

    public static IReadOnlyList<(string ExerciseId, string Group)> PrimaryPairs { get; } = PrimaryGroups.SelectMany(p => p.Value.Select(g => (p.Key, g))).ToArray();

    public static PriorityCandidateSet Build() => new(PriorityCandidateData.HypertrophyCells(PrimaryGroups), PriorityCandidateData.LiftCells(PatternOf));

    public static readonly PriorityCandidateSet Set = Build();

    private static readonly Dictionary<string, bool> HighAptitude = ExerciseCandidateMapper.MapCatalogFacts(Catalog).Candidates
        .ToDictionary(c => c.ExerciseId, c => StrengthAptitudes.Of(c) == StrengthAptitude.High, StringComparer.Ordinal);

    public static bool IsHighAptitude(string id) => HighAptitude.GetValueOrDefault(id);

    private static readonly string[] Dumbbells = ["dumbbell", "bench"];

    public static string? DiscardedBy(ExerciseCatalogItem item, string level, string equipment)
    {
        var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Beginner"] = 0, ["Intermediate"] = 1, ["Advanced"] = 2 };
        if (rank.GetValueOrDefault(item.MinimumExperience, 0) > rank[level]) return "level";
        var allowed = equipment switch
        {
            "full-gym" => true,
            "dumbbells" => item.RequiredEquipment.All(e => Dumbbells.Contains(e, StringComparer.OrdinalIgnoreCase)),
            _ => item.RequiredEquipment.Length == 0
        };
        return allowed ? null : "equipment";
    }

    /// <summary>Gaps: every muscle group that has at least two exercises with a cell for it (hypertrophy), and every lift (strength, as leader and not) x level x material x seed.</summary>
    public static IReadOnlyList<ShadowGap> Gaps()
    {
        var gaps = new List<ShadowGap>();
        var groups = Set.Hypertrophy.GroupBy(c => c.Group).Where(g => g.Count() >= 2).Select(g => g.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray();
        foreach (var level in new[] { "Beginner", "Intermediate", "Advanced" })
            foreach (var equipment in new[] { "full-gym", "dumbbells", "none" })
                foreach (var seed in new[] { 1, 2 })
                {
                    foreach (var group in groups)
                        gaps.Add(new($"hyp:{group}", 1, 0, 0, group, "Hypertrophy", level, equipment, seed));
                    foreach (var (lift, (pattern, _)) in PriorityLifts.All)
                        foreach (var leader in new[] { true, false })
                            gaps.Add(new($"str:{lift}:{(leader ? "leader" : "second")}", 1, 0, 0, pattern, "Strength", level, equipment, seed));
                }
        return gaps;
    }

    public static IReadOnlyList<ExerciseCatalogItem> Eligible(ShadowGap gap)
    {
        IEnumerable<ExerciseCatalogItem> pool = Catalog.Where(i => i.IsActive && i.SuitableGoals.Any(g => string.Equals(g, gap.Goal, StringComparison.OrdinalIgnoreCase)));
        if (gap.CaseName.StartsWith("hyp:", StringComparison.Ordinal)) pool = pool.Where(i => i.MuscleContributions.GetValueOrDefault(gap.Pattern) == 1m);
        else pool = pool.Where(i => string.Equals(i.MovementPattern, gap.Pattern, StringComparison.OrdinalIgnoreCase));
        return pool.OrderBy(i => i.Id, StringComparer.Ordinal).ToArray();
    }

    public static PriorityGap AxisOf(ShadowGap gap)
    {
        var parts = gap.CaseName.Split(':');
        return parts[0] == "hyp" ? PriorityGap.ForGroup(parts[1], principalSlot: false, gap.Seed) : PriorityGap.ForLift(parts[1], leader: parts[2] == "leader", gap.Seed);
    }
}

/// <summary>Candidates of a catalog-level gap: facts only. "Not evaluated" is what the candidate set itself says it could not rate for this axis.</summary>
internal sealed class PriorityGapSource : IShadowCandidateSource
{
    public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap)
    {
        var axis = PriorityCandidateFixture.AxisOf(gap);
        return PriorityCandidateFixture.Eligible(gap).Select(i =>
        {
            var evaluated = axis.Group is not null
                ? PriorityCandidateFixture.Set.HypertrophyOf(i.Id, axis.Group)?.Tier != HypertrophyTier.NotEvaluated
                : PriorityCandidateFixture.Set.RoleOf(i.Id, axis.Lift!) != LiftRole.NotEvaluated;
            return new ShadowCandidateFact(i.Id, evaluated, PriorityCandidateFixture.DiscardedBy(i, gap.Level, gap.Equipment));
        }).ToArray();
    }
}

/// <summary>The rule in force, reduced to what the catalog alone can say: the exercise with the highest legacy <c>selectionPriority</c>, ties by the engine's tie-break.</summary>
internal sealed class LegacyIntegerReference(string configurationId = "legacy-integer") : IShadowDecider
{
    private static readonly Dictionary<string, int> Priority = PriorityCandidateFixture.Catalog.ToDictionary(i => i.Id, i => i.SelectionPriority, StringComparer.Ordinal);
    public string RuleId => "legacy-integer-reference";
    public string ConfigurationId => configurationId;
    public string EngineVersion => "0.42.0";

    public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates)
    {
        var order = candidates.Where(c => c.DiscardedBy is null).Select(c => c.ExerciseId)
            .OrderByDescending(id => Priority[id]).ThenBy(id => PriorityTieBreak.Of(gap.Seed, id)).ThenBy(id => id, StringComparer.Ordinal).ToArray();
        return new(order.FirstOrDefault(), DecisiveCriterion.IntrinsicPriority, ShadowCandidates.FromFacts(candidates, order), configurationId);
    }
}

/// <summary>The F5.7 candidate rule as a shadow decider. It declares what its own decision turned on (see <see cref="PriorityCandidateSelector"/>); it is not verified by the comparator.</summary>
internal sealed class PriorityCandidateDecider : IShadowDecider
{
    public string RuleId => "priority-candidate-f5.7";
    public string ConfigurationId => PriorityCandidateSet.SetId;
    public string EngineVersion => "0.42.0";

    public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates)
    {
        var eligible = candidates.Where(c => c.DiscardedBy is null)
            .Select(c => new PriorityCandidateFact(c.ExerciseId, 0, PriorityCandidateFixture.IsHighAptitude(c.ExerciseId))).ToArray();
        var decision = PriorityCandidateSelector.Decide(PriorityCandidateFixture.Set, PriorityCandidateFixture.AxisOf(gap), eligible);
        // An order the rule could not produce (no source for the axis) is reported as no selection, never as the legacy order.
        return new(decision.SelectedId, decision.Decisive, ShadowCandidates.FromFacts(candidates, decision.Order), ConfigurationId, decision.Trace.StartsWith("invalid", StringComparison.Ordinal) ? decision.Trace : null);
    }
}

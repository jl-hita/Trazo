using System.Globalization;

namespace Trazo.Application.EngineConfig;

// F5.7: a CANDIDATE set of selection priorities per goal. Designed (diseno-prioridades-objetivo-2026-12-18, revision-integrada-modelos-2026-12-18), implemented
// here, tested, never published and never activated: nothing in the engine reads it. It is data and pure rules, so a shadow comparison can evaluate it
// offline. Every cell is a PROPOSAL (validation = Proposal): no cell is professionally validated, and none claims to be a demonstrated property of the
// exercise. Unknown is not zero: what cannot be justified is NotEvaluated, and NotEvaluated is neutral and declared, never a penalty and never a reward.

/// <summary>Intrinsic hypertrophy utility of an exercise for ONE muscle group (not the contextual utility inside a programme).</summary>
public enum HypertrophyTier { High, Medium, Low, NotEvaluated }

/// <summary>What the classification rests on, from most to least backed. A cell without a stated basis is rejected.</summary>
public enum EvidenceBasis { DirectEvidence, IndirectEvidence, ReasonableInference, ProgrammingHeuristic, ProductDecision, PatternDefault }

/// <summary>Cell confidence, qualitative on purpose (no number, no percentage). There is no "High": nothing here is validated by a professional.</summary>
public enum CellConfidence { Low, Moderate }

/// <summary>Mechanical similarity of an exercise to a target lift (F1). Independent of transfer.</summary>
public enum LiftSpecificityLevel { Competition, High, Medium, Low, None, NotEvaluated }

/// <summary>The ways an exercise can help a lift (F2). Independent of specificity. Several can hold at once.</summary>
[Flags]
public enum TransferPaths { None = 0, Direct = 1, Component = 2, Musculature = 4, General = 8 }

/// <summary>Role of an exercise for a lift, DERIVED from specificity and transfer by a fixed table; it is never stored as a truth of its own.</summary>
public enum LiftRole { Competition, SpecificVariant, Complementary, Accessory, GeneralPreparation, NoRelevantTransfer, NotEvaluated }

public sealed record HypertrophyCell(string ExerciseId, string Group, HypertrophyTier Tier, EvidenceBasis Basis, CellConfidence Confidence, string RationaleKey);

public sealed record LiftCell(string ExerciseId, string Lift, LiftSpecificityLevel Specificity, TransferPaths Transfer, EvidenceBasis Basis, CellConfidence Confidence, string RationaleKey)
{
    public LiftRole Role => PriorityCandidateRules.RoleOf(Specificity, Transfer);
}

/// <summary>
/// The four lifts a plan can declare today (design 03 §4) and the movement pattern each belongs to. The competition exercise of a lift is NOT named here: it
/// is the one cell of the data whose specificity is Competition (production code names no exercise; the metadata does).
/// </summary>
public static class PriorityLifts
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["squat"] = "Squat",
        ["deadlift"] = "Hinge",
        ["bench"] = "HorizontalPush",
        ["ohp"] = "VerticalPush"
    };

    public static string? LiftOfPattern(string pattern) => All.Where(p => string.Equals(p.Value, pattern, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).FirstOrDefault();
}

/// <summary>The fixed tables of the candidate rule. A change here is a new <c>ruleVersion</c>.</summary>
public static class PriorityCandidateRules
{
    public const string RuleVersion = "f5.7-candidate-1";

    /// <summary>Table of design 03 §3, evaluated in this order. A pair that matches nothing is NotEvaluated, never a guess.</summary>
    public static LiftRole RoleOf(LiftSpecificityLevel specificity, TransferPaths transfer)
    {
        if (specificity == LiftSpecificityLevel.Competition) return LiftRole.Competition;
        if (specificity == LiftSpecificityLevel.NotEvaluated) return LiftRole.NotEvaluated;
        if (specificity == LiftSpecificityLevel.High && transfer.HasFlag(TransferPaths.Direct)) return LiftRole.SpecificVariant;
        if (specificity is LiftSpecificityLevel.Medium or LiftSpecificityLevel.Low && transfer.HasFlag(TransferPaths.Component)) return LiftRole.Complementary;
        if (specificity == LiftSpecificityLevel.High) return LiftRole.Complementary;
        if (specificity is LiftSpecificityLevel.Medium or LiftSpecificityLevel.Low && transfer.HasFlag(TransferPaths.Musculature)) return LiftRole.Accessory;
        if (specificity == LiftSpecificityLevel.None && transfer == TransferPaths.General) return LiftRole.GeneralPreparation;
        if (specificity == LiftSpecificityLevel.None && transfer == TransferPaths.None) return LiftRole.NoRelevantTransfer;
        return LiftRole.NotEvaluated;
    }

    /// <summary>Hypertrophy order: High first; NotEvaluated sits in the Medium tier (neutral, declared provisional); Low is the last resort.</summary>
    public static int HypertrophyRank(HypertrophyTier tier) => tier switch { HypertrophyTier.High => 0, HypertrophyTier.Medium => 1, HypertrophyTier.NotEvaluated => 1, _ => 2 };

    /// <summary>Strength order for a lift. NotEvaluated never goes ahead of a grounded classification and goes after Accessory.</summary>
    public static int StrengthRank(LiftRole role) => role switch
    {
        LiftRole.Competition => 0, LiftRole.SpecificVariant => 1, LiftRole.Complementary => 2, LiftRole.Accessory => 3,
        LiftRole.NotEvaluated => 4, LiftRole.GeneralPreparation => 5, _ => 6
    };
}

/// <summary>
/// The candidate priority set: immutable, versioned, hashed. It is NOT the engine's <c>PriorityModelContent</c> (one integer per exercise cannot express a
/// per-goal, per-muscle-group, per-lift classification); a transitional projection onto that integer model exists only so the offline shadow can run the
/// real generator against it (see <see cref="PriorityCandidateProjection"/>).
/// </summary>
public sealed class PriorityCandidateSet
{
    public const string SetId = "priority-candidate-f5.7-1";

    public PriorityCandidateSet(IReadOnlyList<HypertrophyCell> hypertrophy, IReadOnlyList<LiftCell> lifts)
    {
        Hypertrophy = hypertrophy.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ThenBy(c => c.Group, StringComparer.Ordinal).ToArray();
        Lifts = lifts.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ThenBy(c => c.Lift, StringComparer.Ordinal).ToArray();
        // First cell wins on a duplicate: the validator reports duplicates, the constructor never throws on what it is meant to be able to report.
        hypertrophyIndex = [];
        foreach (var c in Hypertrophy) hypertrophyIndex.TryAdd((c.ExerciseId, c.Group), c);
        liftIndex = [];
        foreach (var c in Lifts) liftIndex.TryAdd((c.ExerciseId, c.Lift), c);
    }

    private readonly Dictionary<(string, string), HypertrophyCell> hypertrophyIndex;
    private readonly Dictionary<(string, string), LiftCell> liftIndex;

    public IReadOnlyList<HypertrophyCell> Hypertrophy { get; }
    public IReadOnlyList<LiftCell> Lifts { get; }

    public HypertrophyCell? HypertrophyOf(string exerciseId, string group) => hypertrophyIndex.GetValueOrDefault((exerciseId, group));
    public LiftCell? LiftOf(string exerciseId, string lift) => liftIndex.GetValueOrDefault((exerciseId, lift));

    /// <summary>Role of the exercise for the lift; a pair that is not in the set is NotEvaluated (unknown is not "no transfer").</summary>
    public LiftRole RoleOf(string exerciseId, string lift) => LiftOf(exerciseId, lift)?.Role ?? LiftRole.NotEvaluated;

    public string ToCanonicalText()
    {
        var lines = new List<string> { $"set={SetId}", $"rule={PriorityCandidateRules.RuleVersion}" };
        lines.AddRange(Hypertrophy.Select(c => string.Create(CultureInfo.InvariantCulture, $"h|{c.ExerciseId}|{c.Group}|{c.Tier}|{c.Basis}|{c.Confidence}|{c.RationaleKey}")));
        lines.AddRange(Lifts.Select(c => string.Create(CultureInfo.InvariantCulture, $"l|{c.ExerciseId}|{c.Lift}|{c.Specificity}|{(int)c.Transfer}|{c.Basis}|{c.Confidence}|{c.RationaleKey}")));
        return string.Join('\n', lines);
    }

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalText());
}

/// <summary>What a candidate set must satisfy before it can even be compared (design 05 §2, "Valida"). Reports every problem; it never repairs.</summary>
public static class PriorityCandidateValidator
{
    /// <param name="primaryPairs">The (exercise, group) pairs whose contribution is 1 in the contribution set in force: the only pairs H1 may classify.</param>
    /// <param name="exercises">Every exercise id of the catalog.</param>
    public static IReadOnlyList<string> Validate(PriorityCandidateSet set, IReadOnlyCollection<(string ExerciseId, string Group)> primaryPairs, IReadOnlyCollection<string> exercises, IReadOnlyDictionary<string, string> patternOf)
    {
        var problems = new List<string>();
        var known = exercises.ToHashSet(StringComparer.Ordinal);
        var expected = primaryPairs.ToHashSet();
        var actual = set.Hypertrophy.Select(c => (c.ExerciseId, c.Group)).ToList();
        foreach (var dup in actual.GroupBy(p => p).Where(g => g.Count() > 1)) problems.Add($"duplicate hypertrophy cell {dup.Key.ExerciseId}/{dup.Key.Group}");
        foreach (var missing in expected.Except(actual)) problems.Add($"missing hypertrophy cell {missing.ExerciseId}/{missing.Group}");
        foreach (var extra in actual.Except(expected)) problems.Add($"hypertrophy cell outside the primary pairs {extra.ExerciseId}/{extra.Group}");
        foreach (var c in set.Hypertrophy)
            if (!known.Contains(c.ExerciseId)) problems.Add($"unknown exercise {c.ExerciseId}");

        foreach (var dup in set.Lifts.GroupBy(c => (c.ExerciseId, c.Lift)).Where(g => g.Count() > 1)) problems.Add($"duplicate lift cell {dup.Key.ExerciseId}/{dup.Key.Lift}");
        foreach (var c in set.Lifts)
        {
            if (!known.Contains(c.ExerciseId)) problems.Add($"unknown exercise {c.ExerciseId}");
            if (!PriorityLifts.All.ContainsKey(c.Lift)) problems.Add($"unknown lift {c.Lift}");
            if (c.Transfer.HasFlag(TransferPaths.Direct) && c.Specificity is not (LiftSpecificityLevel.High or LiftSpecificityLevel.Competition)) problems.Add($"Direct transfer needs High or Competition specificity: {c.ExerciseId}/{c.Lift}");
            if (c.Specificity == LiftSpecificityLevel.None && c.Transfer != TransferPaths.None && c.Transfer != TransferPaths.General) problems.Add($"None specificity admits only General transfer: {c.ExerciseId}/{c.Lift}");
            if (c.Specificity == LiftSpecificityLevel.Competition && PriorityLifts.All.TryGetValue(c.Lift, out var pattern) && patternOf.TryGetValue(c.ExerciseId, out var own) && !string.Equals(pattern, own, StringComparison.OrdinalIgnoreCase)) problems.Add($"{c.ExerciseId} is not of the pattern of {c.Lift}");
        }
        foreach (var lift in PriorityLifts.All.Keys)
        {
            var cells = set.Lifts.Where(c => c.Lift == lift && c.Specificity == LiftSpecificityLevel.Competition).ToArray();
            if (cells.Length != 1) problems.Add($"lift {lift} needs exactly one competition exercise, has {cells.Length}");
        }
        // "Evidence-direct" must cite findings: the rationale key must exist in the rationale table.
        foreach (var key in set.Hypertrophy.Select(c => c.RationaleKey).Concat(set.Lifts.Select(c => c.RationaleKey)).Distinct())
            if (!PriorityCandidateData.Rationales.ContainsKey(key)) problems.Add($"rationale key without text: {key}");
        foreach (var c in set.Hypertrophy.Where(c => c.Basis == EvidenceBasis.DirectEvidence && !PriorityCandidateData.CitedKeys.Contains(c.RationaleKey))) problems.Add($"DirectEvidence without a citation: {c.ExerciseId}/{c.Group}");
        return problems;
    }
}

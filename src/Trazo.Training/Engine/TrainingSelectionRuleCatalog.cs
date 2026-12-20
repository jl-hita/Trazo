namespace Trazo.Training;

// F5.2, delivery 2: the catalog of the rules the generator applies when it selects exercises.
//
// This is DOCUMENTATION THAT THE TESTS EXECUTE, not the source of truth: the source of truth is the generator. The ids are the ones of the
// selection audit (U-01 ... X-05), frozen; they do not depend on class or method names. Having an id here says that the rule exists and what it is;
// it does NOT say that the trace explains it: that is CurrentCoverage (what the F5.1 events already show) and Delivery (which delivery of F5.2 adds the rest).
// Rules that do not exist in the generator are not listed.

/// <summary>What kind of thing a rule is.</summary>
public enum RuleNature { FilterOrReduction, OrderingOrChoice, PlanStructure, DefinitionOrLabel, TransversalParameter, Gate, InheritedDecision }

/// <summary>Where in the algorithm a rule acts.</summary>
public enum RuleStage { BeforeGenerate, Input, Plan, Transversal, PatternPool, PatternNarrowing, PlanStructure, MainSlot, Accessories, Shortfall, Alternatives }

/// <summary>How much of a rule the events of F5.1 already explain. It says nothing about F5.2 deliveries that have not landed.</summary>
public enum RuleCoverage { NotObserved, PartiallyObserved, Observed }

/// <summary>Identifiers of the orderings (chains of keys) the trace can describe.</summary>
public static class SelectionOrderingIds
{
    public const string Pool = "ORD.POOL";
    public const string Rotation = "ORD.ROTATION";
    public const string Accessories = "ORD.ACC";
    public const string Shortfall = "ORD.SHORT";
    public const string Alternatives = "ORD.ALT";
}

/// <summary>The keys of the orderings, defined once. Only the orderings whose keys were read line by line from the generator are defined; the rest are declared with no keys.</summary>
public static class SelectionOrderings
{
    /// <summary>The keys of an ordering; null when the id is unknown, empty when the ordering is identified but its keys are not fixed yet.</summary>
    public static IReadOnlyList<OrderingKey>? KeysOf(string orderingId) => orderingId switch
    {
        SelectionOrderingIds.Pool => Pool,
        SelectionOrderingIds.Accessories => Accessories,
        SelectionOrderingIds.Shortfall => Shortfall,
        SelectionOrderingIds.Alternatives => Alternatives,
        SelectionOrderingIds.Rotation => [],
        _ => null
    };

    public static IReadOnlyList<string> Ids { get; } = Array.AsReadOnly(
        [SelectionOrderingIds.Pool, SelectionOrderingIds.Rotation, SelectionOrderingIds.Accessories, SelectionOrderingIds.Shortfall, SelectionOrderingIds.Alternatives]);

    /// <summary>Score (corrected priority), then the seed tie-break, then the id.</summary>
    private static readonly IReadOnlyList<OrderingKey> Pool = Array.AsReadOnly(new OrderingKey[]
    {
        new("Score", true, "P-07", true),
        new("TieBreak", false, "T-02", true),
        new("ExerciseId", false, "P-08", false)
    });

    /// <summary>The eight keys of the alternatives, in the order the finder sorts by them (F5.2 delivery 7).</summary>
    private static readonly IReadOnlyList<OrderingKey> Alternatives = Array.AsReadOnly(new OrderingKey[]
    {
        new("Overlap", true, "X-03", true),
        new("ThrustForHinge", false, "X-03", true),
        new("UsualPriority", true, "X-03", true),
        new("LostFunctions", false, "X-03", true),
        new("LessLoadable", false, "X-03", true),
        new("Kept", true, "X-03", true),
        new("SelectionPriority", true, "X-03", false),
        new("ExerciseId", false, "X-03", false)
    });

    /// <summary>The seven keys of the shortfall candidates, in the order <c>FillShortfalls</c> sorts by them (F5.2 delivery 6).</summary>
    private static readonly IReadOnlyList<OrderingKey> Shortfall = Array.AsReadOnly(new OrderingKey[]
    {
        new("DeltoidPart", false, "H-02", true),
        new("AlreadyInWeek", false, "H-02", false),
        new("SelectionPriority", true, "H-02", false),
        new("LoadTier", true, "H-02", true),
        new("UncommonEquipment", false, "H-02", false),
        new("TieBreak", false, "T-02", true),
        new("ExerciseId", false, "H-02", false)
    });

    /// <summary>The fifteen keys of the accessory chain, in the order the generator sorts by them. Fixed by reading the chain (F5.2 delivery 2, check P-1).</summary>
    private static readonly IReadOnlyList<OrderingKey> Accessories = Array.AsReadOnly(new OrderingKey[]
    {
        new("GivesSecondExposure", true, "A-O01", false),
        new("HamstringReserve", true, "A-O02", false),
        new("QuadricepsReserve", true, "A-O02", false),
        new("LatReserve", true, "A-O02", false),
        new("ChestReserve", true, "A-O02", false),
        new("DirectNeed", true, "A-O03", true),
        new("BicepsInArmsSlot", true, "A-O03", false),
        new("CalfReserve", true, "A-O03", false),
        new("DeficitScore", true, "A-O04", true),
        new("PriorityAfterRenewal", true, "A-O05", true),
        new("LoadTier", true, "A-O06", true),
        new("OutsideSessionScope", false, "A-O06", false),
        new("UncommonEquipment", false, "A-O06", false),
        new("TieBreak", false, "A-O06", true),
        new("ExerciseId", false, "A-O06", false)
    });
}

/// <summary>
/// One rule of the selection. <see cref="Dispositions"/> are the dispositions a candidate removed or left behind by this rule may carry (empty: the rule removes nobody
/// by itself: structure, definitions, gates, inherited decisions). The flags describe what the rule reads and are design annotations, not behaviour.
/// </summary>
public sealed record SelectionRule(
    string Id, RuleNature Nature, RuleStage Stage, string Description, RuleCoverage CurrentCoverage, int Delivery,
    IReadOnlyList<SelectionDisposition> Dispositions, string? OrderingId, bool ReadsPriority, bool ReadsContributions, bool SeedDependent);

/// <summary>The 69 rules with observable behaviour that the selection audit found, with what the trace says of each today.</summary>
public static class SelectionRuleCatalog
{
    private static readonly SelectionRule[] Rules =
    [
        new("U-01", RuleNature.InheritedDecision, RuleStage.BeforeGenerate, "Tolerance penalty: an exercise the person tolerates badly reaches the generator with a lower priority", RuleCoverage.NotObserved, 3, [], null, true, false, false),
        new("U-02", RuleNature.InheritedDecision, RuleStage.BeforeGenerate, "Exclusion because of physical limitations, applied by the caller before generating", RuleCoverage.PartiallyObserved, 3, [], null, false, false, false),
        new("U-03", RuleNature.InheritedDecision, RuleStage.BeforeGenerate, "Exclusion the person asked for explicitly", RuleCoverage.Observed, 3, [], null, false, false, false),
        new("G-01", RuleNature.Gate, RuleStage.Input, "Validation of the request", RuleCoverage.PartiallyObserved, 2, [], null, false, false, false),
        new("G-02", RuleNature.Gate, RuleStage.Input, "Validation of the catalog", RuleCoverage.PartiallyObserved, 2, [], null, false, false, false),
        new("G-03", RuleNature.PlanStructure, RuleStage.Plan, "Choice between builds: direct hamstring hinge against quadriceps work", RuleCoverage.Observed, 4, [], null, false, false, false),
        new("T-01", RuleNature.TransversalParameter, RuleStage.Transversal, "Priority window (PoolPriorityWindow = 20)", RuleCoverage.PartiallyObserved, 4, [SelectionDisposition.LostByOrdering], null, true, false, false),
        new("T-02", RuleNature.TransversalParameter, RuleStage.Transversal, "Seed tie-break TieBreak(seed, id)", RuleCoverage.Observed, 4, [SelectionDisposition.LostByTieBreak], null, false, false, true),
        new("P-01", RuleNature.FilterOrReduction, RuleStage.PatternPool, "Only reviewed or owned exercises", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("P-02", RuleNature.DefinitionOrLabel, RuleStage.PatternPool, "Membership of the movement pattern", RuleCoverage.Observed, 4, [], null, false, false, false),
        new("P-03", RuleNature.FilterOrReduction, RuleStage.PatternPool, "Minimum experience not above the person's level", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("P-04", RuleNature.FilterOrReduction, RuleStage.PatternPool, "Available equipment", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("P-05", RuleNature.FilterOrReduction, RuleStage.PatternPool, "Exclusions", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("P-06", RuleNature.FilterOrReduction, RuleStage.PatternPool, "Suitability for the goal, with fallback when nothing is marked for it", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("P-07", RuleNature.OrderingOrChoice, RuleStage.PatternPool, "Score: catalog priority corrected for goal and level", RuleCoverage.Observed, 4, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Pool, true, true, false),
        new("P-08", RuleNature.OrderingOrChoice, RuleStage.PatternPool, "Order of the pattern pool", RuleCoverage.Observed, 4, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Pool, false, false, true),
        new("N-01", RuleNature.FilterOrReduction, RuleStage.PatternNarrowing, "Hinge that trains the hamstrings", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByReduction], null, false, true, false),
        new("N-02", RuleNature.FilterOrReduction, RuleStage.PatternNarrowing, "Without a hamstring accessory: hinge with hamstrings as primary", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByReduction], null, false, false, false),
        new("S-01", RuleNature.PlanStructure, RuleStage.PlanStructure, "Split and session templates", RuleCoverage.NotObserved, 4, [], null, false, false, false),
        new("S-02", RuleNature.PlanStructure, RuleStage.PlanStructure, "Week without pulling", RuleCoverage.PartiallyObserved, 4, [], null, false, false, false),
        new("S-03", RuleNature.PlanStructure, RuleStage.PlanStructure, "Declared lift priorities", RuleCoverage.NotObserved, 4, [], null, false, false, false),
        new("S-04", RuleNature.PlanStructure, RuleStage.PlanStructure, "Main lift of a strength session", RuleCoverage.NotObserved, 4, [], null, false, false, false),
        new("S-05", RuleNature.PlanStructure, RuleStage.PlanStructure, "Horizontal press opens a strength session", RuleCoverage.NotObserved, 4, [], null, false, false, false),
        new("M-01", RuleNature.DefinitionOrLabel, RuleStage.MainSlot, "Origin of the candidates of a main slot", RuleCoverage.PartiallyObserved, 4, [], null, false, false, false),
        new("M-02", RuleNature.FilterOrReduction, RuleStage.MainSlot, "Core slot: direct abdominal work only", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByReduction], null, false, false, false),
        new("M-03", RuleNature.FilterOrReduction, RuleStage.MainSlot, "Vertical pull without candidates", RuleCoverage.Observed, 4, [], null, false, false, false),
        new("M-04", RuleNature.FilterOrReduction, RuleStage.MainSlot, "No equipment to pull with", RuleCoverage.Observed, 4, [], null, false, false, false),
        new("M-05", RuleNature.FilterOrReduction, RuleStage.MainSlot, "Substitution by a sibling pattern", RuleCoverage.Observed, 4, [], null, false, false, false),
        new("M-06", RuleNature.FilterOrReduction, RuleStage.MainSlot, "No exercise repeated within a session", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByReduction], null, false, false, false),
        new("M-07", RuleNature.Gate, RuleStage.MainSlot, "A slot without candidates fails the plan", RuleCoverage.Observed, 4, [], null, false, false, false),
        new("M-08", RuleNature.FilterOrReduction, RuleStage.MainSlot, "High aptitude for the lift being led", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByReduction], null, false, false, false),
        new("M-09", RuleNature.FilterOrReduction, RuleStage.MainSlot, "Most specific declared lift", RuleCoverage.Observed, 4, [SelectionDisposition.ExcludedByReduction], null, false, false, false),
        new("M-10", RuleNature.FilterOrReduction, RuleStage.MainSlot, "Preference for pairable exercises (dense sessions)", RuleCoverage.Observed, 4, [SelectionDisposition.RemovedByPreference], null, false, false, false),
        new("M-11", RuleNature.FilterOrReduction, RuleStage.MainSlot, "Direct hamstring hinge first", RuleCoverage.Observed, 4, [SelectionDisposition.RemovedByPreference], null, false, false, false),
        new("M-12", RuleNature.OrderingOrChoice, RuleStage.MainSlot, "Rotation and continuity order (RotateCuratedPool)", RuleCoverage.PartiallyObserved, 4, [SelectionDisposition.LostByRotation], SelectionOrderingIds.Rotation, true, false, false),
        new("M-13", RuleNature.OrderingOrChoice, RuleStage.MainSlot, "Final choice: the least used this week within the window", RuleCoverage.PartiallyObserved, 4, [SelectionDisposition.LostByWeeklyUse], null, true, false, false),
        new("A-01", RuleNature.PlanStructure, RuleStage.Accessories, "Number and kinds of accessory slots per session", RuleCoverage.PartiallyObserved, 5, [], null, false, false, false),
        new("A-F01", RuleNature.DefinitionOrLabel, RuleStage.Accessories, "Accessory pool: accessory pattern only", RuleCoverage.Observed, 5, [], null, false, false, false),
        new("A-F02", RuleNature.FilterOrReduction, RuleStage.Accessories, "Core only with explicit priority", RuleCoverage.Observed, 5, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("A-F03", RuleNature.FilterOrReduction, RuleStage.Accessories, "Reviewed or owned, goal, level, equipment, exclusion", RuleCoverage.Observed, 5, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("A-F04", RuleNature.FilterOrReduction, RuleStage.Accessories, "Banded lat isolation only when lats are prioritised", RuleCoverage.Observed, 5, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("A-F05", RuleNature.FilterOrReduction, RuleStage.Accessories, "Hamstring curl without equipment in a short or dense session", RuleCoverage.Observed, 5, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("A-F06", RuleNature.FilterOrReduction, RuleStage.Accessories, "Muscle scope of the session, deduced from its title", RuleCoverage.Observed, 5, [SelectionDisposition.NotConsideredForFunction], null, false, false, false),
        new("A-F07", RuleNature.FilterOrReduction, RuleStage.Accessories, "At most two direct hamstring accessories per week", RuleCoverage.Observed, 5, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("A-F08", RuleNature.FilterOrReduction, RuleStage.Accessories, "No accessory repeated within the session", RuleCoverage.Observed, 5, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("A-F09", RuleNature.FilterOrReduction, RuleStage.Accessories, "Lateral/Rear slots: only their own exercise", RuleCoverage.Observed, 5, [SelectionDisposition.NotConsideredForFunction], null, false, false, false),
        new("A-F10", RuleNature.FilterOrReduction, RuleStage.Accessories, "At most two weekly uses of the same lateral raise", RuleCoverage.Observed, 5, [SelectionDisposition.NotConsideredForFunction], null, false, false, false),
        new("A-F11", RuleNature.FilterOrReduction, RuleStage.Accessories, "One accessory per primary muscle and session", RuleCoverage.Observed, 5, [SelectionDisposition.CannotCoverGap], null, false, false, false),
        new("A-F12", RuleNature.FilterOrReduction, RuleStage.Accessories, "Emphasis slot: emphasised muscle still under target", RuleCoverage.Observed, 5, [SelectionDisposition.CannotCoverGap], null, false, false, false),
        new("A-F13", RuleNature.FilterOrReduction, RuleStage.Accessories, "Arms slot: biceps/triceps isolation with a direct need", RuleCoverage.Observed, 5, [SelectionDisposition.CannotCoverGap], null, false, false, false),
        new("A-F14", RuleNature.FilterOrReduction, RuleStage.Accessories, "There must be a deficit, a direct need or a second exposure", RuleCoverage.Observed, 5, [SelectionDisposition.CannotCoverGap], null, false, false, false),
        new("A-O01", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Order key 1: second exposure of a major muscle", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Accessories, false, false, false),
        new("A-O02", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Order keys 2-5: first-call reserves (hamstrings, quadriceps, lats, chest)", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Accessories, false, false, false),
        new("A-O03", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Order keys 6-8: direct need, biceps in Arms, calves", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Accessories, false, false, false),
        new("A-O04", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Order key 9: deficit score", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Accessories, false, false, false),
        new("A-O05", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Order key 10: priority with renewal (novelty)", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Accessories, true, false, false),
        new("A-O06", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Order keys 11-15: load, scope, uncommon equipment, tie-break", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Accessories, false, false, true),
        new("A-R01", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Reorder: shoulder part not yet trained first", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], null, false, false, false),
        new("A-R02", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Reorder: lateral raise before a second hamstring curl", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], null, false, false, false),
        new("A-R03", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Reorder: hamstring curl before a lateral raise when the week has no hamstrings", RuleCoverage.Observed, 5, [SelectionDisposition.LostByOrdering], null, false, false, false),
        new("A-C01", RuleNature.OrderingOrChoice, RuleStage.Accessories, "Choice: the first candidate that fits the time", RuleCoverage.Observed, 5, [SelectionDisposition.DidNotFit], null, false, false, false),
        new("H-01", RuleNature.PlanStructure, RuleStage.Shortfall, "When an exercise is added for a shortfall", RuleCoverage.Observed, 6, [], null, false, false, false),
        new("H-02", RuleNature.OrderingOrChoice, RuleStage.Shortfall, "Candidates for the shortfall", RuleCoverage.Observed, 6, [SelectionDisposition.NotConsideredForFunction, SelectionDisposition.LostByOrdering], SelectionOrderingIds.Shortfall, true, false, true),
        new("H-03", RuleNature.OrderingOrChoice, RuleStage.Shortfall, "Placement: first candidate that fits, in the shortest session", RuleCoverage.Observed, 6, [SelectionDisposition.DidNotFit], null, false, true, false),
        new("X-01", RuleNature.FilterOrReduction, RuleStage.Alternatives, "Eligible alternatives", RuleCoverage.Observed, 7, [SelectionDisposition.ExcludedByHardFilter], null, false, false, false),
        new("X-02", RuleNature.DefinitionOrLabel, RuleStage.Alternatives, "Match level of the alternatives", RuleCoverage.Observed, 7, [SelectionDisposition.CannotCoverGap], null, false, false, false),
        new("X-03", RuleNature.OrderingOrChoice, RuleStage.Alternatives, "Ranking of the alternatives", RuleCoverage.Observed, 7, [SelectionDisposition.LostByOrdering], SelectionOrderingIds.Alternatives, true, true, false),
        new("X-04", RuleNature.OrderingOrChoice, RuleStage.Alternatives, "Rotation group and limit", RuleCoverage.Observed, 7, [SelectionDisposition.LostByOrdering], null, false, false, false),
        new("X-05", RuleNature.DefinitionOrLabel, RuleStage.Alternatives, "Similarity classification", RuleCoverage.Observed, 7, [], null, false, false, false),
    ];

    private static readonly IReadOnlyDictionary<string, SelectionRule> ById = Rules.ToDictionary(r => r.Id, StringComparer.Ordinal);

    /// <summary>Every rule, in audit order.</summary>
    public static IReadOnlyList<SelectionRule> All { get; } = Array.AsReadOnly(Rules);

    public static bool TryGet(string? id, out SelectionRule rule)
    {
        if (id is not null && ById.TryGetValue(id, out var found)) { rule = found; return true; }
        rule = null!;
        return false;
    }

    /// <summary>True when the rule exists and may carry that disposition.</summary>
    public static bool Allows(string ruleId, SelectionDisposition disposition) => TryGet(ruleId, out var rule) && rule.Dispositions.Contains(disposition);
}

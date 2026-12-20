using System.Globalization;

namespace Trazo.Training;

// F5.2, delivery 2: the CONTRACT of the selection trace (identifiers, run context, event types, vocabulary).
//
// What this file is: the shape of what later deliveries will say. What it is not: observation of any decision. Only the events marked
// "emitted by delivery 2" below are produced today (RunDeclared, InheritedConstraintDeclared, RunRejected, RunSummary); every other type
// here exists so that its fields, invariants and vocabulary are fixed once, and is emitted by the delivery named in its summary.
// A rule listed in SelectionRuleCatalog is not "observed" because an identifier exists: see RuleCoverage there.
//
// Versioning: SelectionTraceSchema.Current versions the FORMAT of the trace. It is not the engine version (TrainingProgramGenerator.EngineVersion,
// 0.42.0, which changes only when generation behaviour changes) and not an engine configuration (EngineConfigStamp): it is a diagnostic
// artefact, never published or activated, and changing it never changes a generation.

/// <summary>Version of the trace format. Distinct from the engine version, from rule identities and from the active engine configuration.</summary>
public static class SelectionTraceSchema
{
    /// <summary>Format of the events of the generation trace. F5.1 events carry no schema; they are the layout <c>selection-trace/1</c> and are unchanged.</summary>
    public const string Current = "selection-trace/2";

    /// <summary>The implicit format of the F5.1 events (no header event).</summary>
    public const string F51 = "selection-trace/1";
}

/// <summary>
/// An engine configuration as the caller received it. The same shape as <c>EngineConfigStamp</c> (Application), which this project cannot
/// reference; the trace records it as given and never resolves, validates or applies it.
/// </summary>
public sealed record SelectionStamp(int ConfigId, int ContributionSet, int PriorityModel, int SelectionRule, string ManifestHash, string Source);

/// <summary>What a caller had already decided before calling the generator. The generator received the RESULT; it cannot tell where it came from.</summary>
public enum InheritedConstraintKind
{
    /// <summary>The person asked for this exercise to be left out.</summary>
    ExcludedByUser,
    /// <summary>A physical limitation rules this exercise out.</summary>
    ExcludedByLimitation,
    /// <summary>The priority reached the generator already lowered (tolerance).</summary>
    PriorityAdjusted
}

/// <summary>Coarse category of the source of an inherited constraint. Never a body area, a complaint, a date or the person's own words.</summary>
public enum InheritedConstraintOrigin { User, Limitation, Tolerance }

/// <summary>One thing the caller applied before calling. <see cref="OriginalPriority"/> and <see cref="EffectivePriority"/> are set only for <see cref="InheritedConstraintKind.PriorityAdjusted"/>.</summary>
public sealed record InheritedConstraint(
    InheritedConstraintKind Kind, string ExerciseId, InheritedConstraintOrigin Origin, string AppliedBy, int? OriginalPriority = null, int? EffectivePriority = null)
{
    /// <summary>A kind and an origin that contradict each other (an exclusion by the user that claims to come from tolerance) are not a constraint.</summary>
    public bool IsConsistent => (Kind, Origin) switch
    {
        (InheritedConstraintKind.ExcludedByUser, InheritedConstraintOrigin.User) => OriginalPriority is null && EffectivePriority is null,
        (InheritedConstraintKind.ExcludedByLimitation, InheritedConstraintOrigin.Limitation) => OriginalPriority is null && EffectivePriority is null,
        (InheritedConstraintKind.PriorityAdjusted, InheritedConstraintOrigin.Tolerance) => OriginalPriority is not null && EffectivePriority is not null,
        _ => false
    };
}

/// <summary>
/// Context a caller gives an observer for the generations it observes: who is asking, which engine configuration it received and what it
/// had already decided. Null <see cref="Constraints"/> means the caller did NOT declare (unknown); an empty list means it declared that there were none.
/// </summary>
public sealed record SelectionRunContext(string? CorrelationId = null, SelectionStamp? Stamp = null, IReadOnlyList<InheritedConstraint>? Constraints = null)
{
    public bool ConstraintsDeclared => Constraints is not null;
}

/// <summary>Whether a piece of information exists for an observation. "Not applicable" and "not recorded" are different things and are never merged.</summary>
public enum ObservationState
{
    /// <summary>The generator evaluated it and the event carries the value.</summary>
    Observed,
    /// <summary>It does not exist for this decision (a lead slot has no weekly-use contest; a rule that did not act).</summary>
    NotApplicable,
    /// <summary>It exists but the trace does not carry it (not instrumented yet, or the caller did not declare it).</summary>
    NotRecorded
}

/// <summary>Why a candidate is not the one chosen. Each value is a family of rules with its own meaning; hard filters and losses by ordering are never mixed.</summary>
public enum SelectionDisposition
{
    /// <summary>A mandatory filter: the exercise does not meet a necessary condition.</summary>
    ExcludedByHardFilter,
    /// <summary>A mandatory reduction of the slot (the slot asks for a subset).</summary>
    ExcludedByReduction,
    /// <summary>A preference removed a valid candidate from this slot; it stays valid elsewhere.</summary>
    RemovedByPreference,
    /// <summary>Valid in general, not for the function of this slot.</summary>
    NotConsideredForFunction,
    /// <summary>Does not cover the need of the slot.</summary>
    CannotCoverGap,
    /// <summary>Valid but does not fit (time, ceilings).</summary>
    DidNotFit,
    /// <summary>Eligible; lost on a key of an ordering chain.</summary>
    LostByOrdering,
    /// <summary>Inside the window; another had less weekly use.</summary>
    LostByWeeklyUse,
    /// <summary>Eligible; left outside the rotation group or behind it.</summary>
    LostByRotation,
    /// <summary>Tied on everything; the seed or the ordinal id decided.</summary>
    LostByTieBreak
}

/// <summary>What a slot, a shortfall or an alternatives request ended with.</summary>
public enum GapOutcome { Chosen, Skipped, Substituted, Failed, NoneAvailable, NotApplicable }

/// <summary>What kind of hole a <see cref="GapOpened"/> describes.</summary>
public enum GapKind { Main, Accessory, Shortfall, Alternatives }

/// <summary>How a rotation was applied.</summary>
public enum RotationMode { None, Continuity, IndexRotation }

/// <summary>Where a gate rejected a run.</summary>
public enum RunRejectionGate { Request, Catalog }

/// <summary>
/// Identifiers of the trace. They are plain strings so a trace can be serialised, compared and joined with no type of ours.
/// A rule is identified by its audit id (<c>M-13</c>, see <see cref="SelectionRuleCatalog"/>); a stage is the rule that acts (<c>StageId = RuleId</c>);
/// an ordering by <see cref="SelectionOrderingIds"/>; a gap by <see cref="Gap"/>. None of them depends on a class or method name.
/// </summary>
public static class SelectionIds
{
    /// <summary>A main slot of a build: <c>a{attempt}/u{unit}/s{session}/main{place}</c>.</summary>
    public static string MainGap(int attempt, int unit, int session, int place) => Gap(attempt, unit, session, "main", place);

    /// <summary>An accessory slot of a build: <c>a{attempt}/u{unit}/s{session}/acc{place}</c>.</summary>
    public static string AccessoryGap(int attempt, int unit, int session, int place) => Gap(attempt, unit, session, "acc", place);

    /// <summary>A shortfall of a muscle: <c>a{attempt}/short:{muscle}#{ordinal}</c>.</summary>
    public static string ShortfallGap(int attempt, string muscle, int ordinal) =>
        string.Create(CultureInfo.InvariantCulture, $"a{attempt}/short:{muscle}#{ordinal}");

    /// <summary>An alternatives request: <c>alt:{currentExerciseId}</c>.</summary>
    public static string AlternativesGap(string currentExerciseId) => "alt:" + currentExerciseId;

    private static string Gap(int attempt, int unit, int session, string kind, int place) =>
        string.Create(CultureInfo.InvariantCulture, $"a{attempt}/u{unit}/s{session}/{kind}{place}");

    /// <summary>Reads a gap id back; false when it is none of the four forms.</summary>
    public static bool TryParseGap(string? id, out GapKind kind, out int attempt)
    {
        kind = default; attempt = 0;
        if (string.IsNullOrEmpty(id)) return false;
        if (id.StartsWith("alt:", StringComparison.Ordinal) && id.Length > 4) { kind = GapKind.Alternatives; return true; }
        var parts = id.Split('/');
        if (parts.Length < 2 || !parts[0].StartsWith('a') || !int.TryParse(parts[0].AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out attempt)) return false;
        if (parts.Length == 4 && parts[1].StartsWith('u') && parts[2].StartsWith('s'))
        {
            if (parts[3].StartsWith("main", StringComparison.Ordinal) && int.TryParse(parts[3].AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out _)) { kind = GapKind.Main; return true; }
            if (parts[3].StartsWith("acc", StringComparison.Ordinal) && int.TryParse(parts[3].AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out _)) { kind = GapKind.Accessory; return true; }
            return false;
        }
        if (parts.Length == 2 && parts[1].StartsWith("short:", StringComparison.Ordinal) && parts[1].Contains('#')) { kind = GapKind.Shortfall; return true; }
        return false;
    }
}

// ---------------------------------------------------------------------------------------------------------------------------------------
// Events of delivery 2 (emitted today)
// ---------------------------------------------------------------------------------------------------------------------------------------

/// <summary>
/// First event of a run: the context the run was given. <see cref="RunId"/> is the caller's correlation id, or, without one, <c>input:</c> plus the start
/// of <see cref="InputFingerprint"/>: it then names the INPUTS, not the execution (two runs of the same inputs share it). Run-level events have Attempt 0.
/// <see cref="EquipmentKey"/> is the sorted, lower-case equipment tokens joined by <c>+</c> (the form <c>ShadowGap.Equipment</c> will use).
/// <see cref="InputFingerprint"/> is a SHA-256 of the request and the catalog as received, insensitive to the order of the catalog. Emitted by delivery 2.
/// </summary>
public sealed record RunDeclared(
    string Schema, string RunId, string EngineVersion, string Goal, string Experience, int Seed, string Split,
    IReadOnlyList<string> TrainingDays, int? SequenceSessions, string EquipmentKey, IReadOnlyList<string> CatalogVersions,
    string InputFingerprint, SelectionStamp? Stamp, bool ConstraintsDeclared) : SelectionEvent(0);

/// <summary>
/// Something the caller had already applied. <see cref="AlreadyApplied"/> is always true: the generator received the result and the trace
/// does not pretend otherwise. Declared by the caller through <see cref="SelectionRunContext"/>, never discovered by the generator. Emitted by delivery 2
/// (the caller that builds the context is delivery 3).
/// </summary>
public sealed record InheritedConstraintDeclared(
    InheritedConstraintKind Kind, string ExerciseId, InheritedConstraintOrigin Origin, string AppliedBy, int? OriginalPriority, int? EffectivePriority)
    : SelectionEvent(0)
{
    public bool AlreadyApplied => true;
}

/// <summary>
/// One error of a gate, without its localised text. <see cref="Code"/> is the stable general cause (<c>days-out-of-range</c>, <c>exercise-id-duplicate</c>...);
/// <see cref="Subject"/> is what it is about when the code knows it: the exercise id for a catalog error, the split for <c>split-unsupported</c>, otherwise null.
/// Messages that differ only in wording for the same cause share one code: the codes never claim a finer cause than the validator distinguishes.
/// </summary>
public sealed record RejectionCode(string Code, string? Subject);

/// <summary>
/// A gate rejected the run (G-01 request, G-02 catalog) before any slot. <see cref="ErrorCount"/> is the number of errors; <see cref="Codes"/> has one
/// entry per error, in the order the validator found them (so the two counts agree). Emitted by delivery 2; codes added by delivery 4.
/// </summary>
public sealed record RunRejected(int Attempt, RunRejectionGate Gate, int ErrorCount) : SelectionEvent(Attempt)
{
    public IReadOnlyList<RejectionCode> Codes { get; init; } = [];
}

/// <summary>
/// Last event of a run. <see cref="EventsEmitted"/> counts every event delivered, this one included. <see cref="Truncated"/>: the limit
/// (<see cref="SelectionLimits.MaxEventsPerRun"/>) was reached and later events were not delivered; the generation was not affected.
/// <see cref="ObserverFaults"/> counts exceptions thrown by the observer, <see cref="EventConstructionFaults"/> exceptions while building an event.
/// <see cref="ReturnedAttempt"/> is the build whose plan was returned (0 when none). Emitted by delivery 2.
/// </summary>
public sealed record RunSummary(
    int EventsEmitted, bool Truncated, int ObserverFaults, int EventConstructionFaults, bool Succeeded, int ReturnedAttempt) : SelectionEvent(0);

/// <summary>Limits of a trace. The generation never depends on them.</summary>
public static class SelectionLimits
{
    /// <summary>
    /// Events delivered to an observer in one run, RunSummary excepted. Measured on 2 500 varied requests, F5.1 delivers at most 162 events
    /// (mean 43); deliveries 4 to 7 are projected at about 8 per gap (at most 54 gaps, up to 4 builds): about 2 400. This keeps a margin of two.
    /// To be measured again when those deliveries land.
    /// </summary>
    public const int MaxEventsPerRun = 5000;
}

// ---------------------------------------------------------------------------------------------------------------------------------------
// Events of later deliveries (defined here, NOT emitted yet). Each summary names the delivery that emits it.
// ---------------------------------------------------------------------------------------------------------------------------------------

/// <summary>A hole to fill is opened (deliveries 4 to 7). <see cref="PoolSize"/> is the size of the universe it draws from; candidates outside it are not candidates and are never listed.</summary>
public sealed record GapOpened(
    int Attempt, string GapId, GapKind Kind, int Session, string SessionTitle, int Place, string? Pattern, string? SlotKind, string? Muscle,
    decimal? ShortfallSets, string Origin, int PoolSize, bool Leads, string? Reason) : SelectionEvent(Attempt);

/// <summary>A candidate a stage took away, with the first condition that failed. The rule id must exist in <see cref="SelectionRuleCatalog"/> and the disposition be one it allows.</summary>
public sealed record RemovedCandidate(string ExerciseId, SelectionDisposition Disposition, string RuleId, string? DetailCode)
{
    /// <summary>What the <see cref="DetailCode"/> family refers to when the generator knows it (delivery 5): the equipment token the profile lacks, or the level the exercise asks for. Null otherwise.</summary>
    public string? Qualifier { get; init; }
}

/// <summary>What one rule did to the candidates of a gap (deliveries 4, 5, 7). <c>Survivors(n) = Survivors(n-1) - Removed(n)</c>.</summary>
public sealed record CandidatesEvaluated(
    int Attempt, string GapId, string StageId, IReadOnlyList<string> Survivors, IReadOnlyList<RemovedCandidate> Removed) : SelectionEvent(Attempt);

/// <summary>
/// One key of an ordering: its name, direction and where it comes from. Defined once in <see cref="SelectionOrderings"/>; rows carry only values.
/// </summary>
public sealed record OrderingKey(string Name, bool Descending, string RuleId, bool Transformed);

/// <summary>
/// A candidate in an ordering. <see cref="Values"/> are aligned with the keys of the ordering; there is NO aggregate score. <see cref="SeparatedBy"/> is the index of the first
/// key on which this row differs from the previous one (null for the first; -1 when it ties on all keys).
/// </summary>
public sealed record OrderingRow(string ExerciseId, IReadOnlyList<string> Values, int? SeparatedBy);

/// <summary>A list ordered by a chain of keys (deliveries 4 to 7).</summary>
public sealed record OrderingApplied(int Attempt, string GapId, string OrderingId, IReadOnlyList<OrderingRow> Rows) : SelectionEvent(Attempt);

/// <summary>An exercise moved after the chain by a reordering rule (delivery 5).</summary>
public sealed record Reordered(int Attempt, string GapId, string RuleId, string ExerciseId, int From, int To) : SelectionEvent(Attempt);

/// <summary>The priority window applied to a list (delivery 4): its reference score, size, and who is inside or outside.</summary>
public sealed record WindowApplied(int Attempt, string GapId, string RuleId, int Reference, int Window, IReadOnlyList<string> Members, IReadOnlyList<string> Outside) : SelectionEvent(Attempt);

/// <summary>How the rotation arranged a pool (delivery 4). <see cref="Offset"/> is null unless <see cref="Mode"/> is <see cref="RotationMode.IndexRotation"/>.</summary>
public sealed record RotationApplied(
    int Attempt, string GapId, RotationMode Mode, IReadOnlyList<string> Group, IReadOnlyList<string> FamilyOf, int? Offset, IReadOnlyList<string> PreviousUsed) : SelectionEvent(Attempt);

/// <summary>Weekly use counters of the candidates of a contest (delivery 4).</summary>
public sealed record WeeklyUse(string ExerciseId, int Uses);

/// <summary>The counters M-13 compares (delivery 4).</summary>
public sealed record WeeklyUseObserved(int Attempt, string GapId, IReadOnlyList<WeeklyUse> Uses) : SelectionEvent(Attempt);

/// <summary>
/// An attempt to place a candidate in a session of the week (delivery 6). <see cref="Session"/> is the position of the session in the list the shortfall step works on.
/// A rejected attempt carries the first condition that failed (<c>MaxExercises</c>, <c>Scope</c>, <c>Duplicate</c>, <c>PrimaryMuscleCovered</c>, <c>WeeklyCeiling</c>, <c>SessionDose</c>, <c>Time</c>);
/// for the three set-dependent causes it is the one of the last number of sets tried. A fitting attempt carries the sets it fits with and the planning seconds of the session, rounded up.
/// </summary>
public sealed record PlacementAttempted(int Attempt, string GapId, string ExerciseId, int Session, bool Fits, string? Cause, int? Seconds) : SelectionEvent(Attempt)
{
    /// <summary>The sets the exercise fits with (delivery 6); null for a rejected attempt.</summary>
    public int? Sets { get; init; }
}

/// <summary>A muscle under the bottom of its weekly range, as the shortfall step sees it (delivery 6). All values are weekly effective sets.</summary>
public sealed record ShortfallEntry(string Muscle, decimal Target, decimal Tolerance, decimal Volume, decimal Shortfall, bool Prioritized);

/// <summary>
/// The muscles that justify another exercise at the moment the shortfall step looks (delivery 6), in the order the step takes them (asked-for muscles first, then the largest
/// shortfall, then the muscle name); the first one is the muscle of <see cref="GapId"/>. A muscle with a smaller shortfall, or one already given up on, is not listed.
/// <see cref="Threshold"/> is the shortfall that justifies an exercise (<c>ShortfallThatJustifiesAnotherExercise</c>).
/// </summary>
public sealed record ShortfallsDetected(int Attempt, string GapId, decimal Threshold, IReadOnlyList<ShortfallEntry> Lacking) : SelectionEvent(Attempt);

/// <summary>
/// What an attempt did to its muscle (delivery 6): the shortfall before, the shortfall recomputed after the exercise was added, whether it still justifies another exercise
/// (<see cref="Persists"/>), and whether the muscle was given up on (<see cref="Exhausted"/>: no candidate could be placed). <see cref="Session"/> and <see cref="Sets"/> say where and with how many
/// sets the exercise was added; both are null when nothing was added.
/// </summary>
public sealed record ShortfallEffect(
    int Attempt, string GapId, string Muscle, decimal ShortfallBefore, decimal ShortfallAfter, bool Persists, bool Exhausted, int? Session, int? Sets) : SelectionEvent(Attempt);

/// <summary>The alternatives returned and why (delivery 7).</summary>
public sealed record AlternativesCut(int Attempt, string GapId, string MatchLevel, IReadOnlyList<string> PoolIds, int Limit, IReadOnlyList<string> ReturnedIds) : SelectionEvent(Attempt)
{
    /// <summary>What the finder says of each returned alternative, as it returns it (delivery 7); null for a trace of an earlier delivery.</summary>
    public IReadOnlyList<ReturnedAlternative>? Details { get; init; }
}

/// <summary>One alternative as the finder hands it back (delivery 7). <see cref="Similarity"/> is null when the replaced exercise is no longer in the catalog.</summary>
public sealed record ReturnedAlternative(
    string ExerciseId, string MatchLevel, string? Similarity, IReadOnlyList<string> LostMuscles, IReadOnlyList<string> LostFunctions, bool LessLoadable, bool InRotationPool);

/// <summary>
/// What a request for alternatives asked (delivery 7): the exercise to replace, what the caller said about the person (null / empty when it said nothing, which filters nothing),
/// the primary muscles used for the comparison and the limit actually applied (1 to 10).
/// </summary>
public sealed record AlternativesRequested(
    int Attempt, string GapId, string? Goal, string? Experience, IReadOnlyList<string> Equipment, IReadOnlyList<string> PrimaryMuscles, int Excluded, int Limit) : SelectionEvent(Attempt);

/// <summary>The lead of each session of the plan (delivery 4).</summary>
public sealed record SessionLead(int Session, string? LeadFamily, string? OpeningPattern, IReadOnlyList<string> Warnings);

/// <summary>Who leads each session (delivery 4).</summary>
public sealed record PlanLeadsDeclared(int Attempt, IReadOnlyList<SessionLead> Sessions) : SelectionEvent(Attempt);

/// <summary>The choice between builds (delivery 4).</summary>
public sealed record AttemptsCompared(int Attempt, decimal PreferredQuadricepsSets, decimal KeptQuadricepsSets, decimal Threshold, bool Kept) : SelectionEvent(Attempt);

/// <summary>A candidate that did not win, and why. <see cref="DecidedByKey"/> is set only when it lost by ordering.</summary>
public sealed record Loser(string ExerciseId, SelectionDisposition Disposition, string RuleId, int? DecidedByKey);

/// <summary>
/// How a gap ended (deliveries 4 to 7). <see cref="DecisiveCriterion"/> is one of <see cref="SelectionDecisiveCriteria.Names"/> (the names of the comparison's
/// <c>DecisiveCriterion</c>) and only meaningful when <see cref="DecisiveState"/> is <see cref="ObservationState.Observed"/>.
/// </summary>
public sealed record GapResolved(
    int Attempt, string GapId, GapOutcome Outcome, string? SelectedId, string? Via, ObservationState DecisiveState, string? DecisiveRuleId,
    string? DecisiveCriterion, IReadOnlyList<string> Considered, IReadOnlyList<Loser> Losers, string? DetailCode) : SelectionEvent(Attempt);

/// <summary>The criterion names the trace may use for a decision. Equal to the names of <c>DecisiveCriterion</c> in the comparison (Application, which this project cannot reference): a test keeps them equal.</summary>
public static class SelectionDecisiveCriteria
{
    public static readonly IReadOnlyList<string> Names = Array.AsReadOnly(
        ["Undeclared", "IntrinsicPriority", "MuscleCoverage", "LiftSpecificity", "Tolerance", "Continuity", "Rotation", "Equipment", "TieBreak", "UnevaluatedData", "WeeklyVariety"]);
}

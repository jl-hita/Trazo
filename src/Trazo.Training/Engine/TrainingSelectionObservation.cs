namespace Trazo.Training;

// F5.1: passive observation of how the program generator selects exercises.
//
// An observer is optional (null = no observation, the default everywhere). The generator calls it only to REPORT what it has already
// decided; nothing it receives can be read back by the generator, no event is built from state the generator does not already hold,
// and a failing observer is swallowed (see SelectionWatch), so the plan produced is the same with and without one.
// The events describe the CURRENT rules. They carry no judgement, no coefficient of any new model and no candidate rule (that is F5.2).

/// <summary>Receives the facts of a generation. Implementations must not throw and must not keep references into generator state.</summary>
public interface ISelectionObserver
{
    void Observe(SelectionEvent selectionEvent);

    /// <summary>
    /// What the caller can tell about the generations this observer watches (F5.2): correlation id, engine configuration received, what it had
    /// already decided. Read ONCE at the start of a run. The default, null, declares nothing, so implementations written for F5.1 are unaffected.
    /// </summary>
    SelectionRunContext? Context => null;
}

/// <summary>
/// Something the generator did while selecting. Events of one generation arrive in the order the generator produced them.
/// <see cref="Seq"/> is that order made explicit: 1, 2, 3 ... within a run, assigned when the event is delivered (0 only on an event nobody delivered).
/// Events are immutable: their collections are read-only copies owned by the event, never lists the generator still holds.
/// </summary>
public abstract record SelectionEvent(int Attempt)
{
    public int Seq { get; init; }
}

/// <summary>
/// One call of the internal build. <see cref="TrainingProgramGenerator.Generate"/> may build the plan more than once (to decide a hamstring
/// hinge); only the attempt named by <see cref="ResultReturned"/> produced the returned plan.
/// </summary>
public sealed record BuildStarted(int Attempt, bool PreferDirectHinge, bool RulesBeforeWeeklyVolume, int Seed, string Goal, string Experience) : SelectionEvent(Attempt);

/// <summary>The build ended. <see cref="ExerciseIds"/> lists the exercises of every session of the unit, in session and slot order, <b>once per session of every week</b>
/// (the same exercise therefore repeats across weeks); it is not the set of distinct exercises of the plan. Empty on failure.</summary>
public sealed record BuildFinished(int Attempt, bool Succeeded, IReadOnlyList<string> ExerciseIds, IReadOnlyList<string> Errors) : SelectionEvent(Attempt);

/// <summary>The build whose plan Generate returned.</summary>
public sealed record ResultReturned(int Attempt) : SelectionEvent(Attempt);

/// <summary>
/// Every catalog exercise of a movement pattern, as the generator first sees it. <see cref="PoolEntry.DiscardedBy"/> names the first hard filter
/// that rules it out (never both: the filters are tested in a fixed order) or is null when it is usable; usable ones carry the score and the
/// tie-break key the generator ranks them with and their position. When no usable exercise is marked for the goal, the generator uses all the
/// usable ones: then <see cref="GoalFallback"/> is true and goal-unsuited exercises are not discarded.
/// </summary>
public sealed record PatternPoolObserved(int Attempt, TrainingMovementPattern Pattern, bool GoalFallback, IReadOnlyList<PoolEntry> Entries) : SelectionEvent(Attempt);

/// <param name="Rank">Position (0 = first) among the exercises the pattern keeps, null when discarded.</param>
public sealed record PoolEntry(string ExerciseId, string? DiscardedBy, int? Score, uint? TieBreak, int? Rank)
{
    /// <summary>
    /// What is finer than <see cref="DiscardedBy"/> when the generator knows it, null otherwise (never invented): for <c>MissingEquipment</c> the first required
    /// token the profile lacks (normalised); for <c>ExperienceTooHigh</c> the level the exercise asks for. <c>NotReviewed</c>, <c>Excluded</c> and
    /// <c>GoalMismatch</c> have no finer cause.
    /// </summary>
    public string? DetailCode { get; init; }
}

/// <summary>Further narrowing of a pattern's candidates before any slot uses them (the hinge rules). <see cref="Dropped"/> were removed by <see cref="Rule"/>.</summary>
public sealed record PatternNarrowed(int Attempt, TrainingMovementPattern Pattern, string Rule, IReadOnlyList<string> Dropped) : SelectionEvent(Attempt);

/// <summary>The candidates of a main slot after one of the generator's narrowing steps, in the order the generator holds them.</summary>
public sealed record SlotNarrowed(int Attempt, int Session, string SessionTitle, TrainingMovementPattern Pattern, string Step, IReadOnlyList<string> ExerciseIds) : SelectionEvent(Attempt);

/// <summary>The exercise a main slot took. <see cref="Via"/> says by which of the generator's own branches. <see cref="Considered"/> is the list
/// that branch chose among: the candidates within the priority window of the best one for <c>LeastUsedThisWeekWithinWindow</c>, and the whole ordered
/// list for <c>LeadsSession</c> and <c>DeclaredLiftSecondExposure</c> (which take one fixed candidate and do not use the window).</summary>
public sealed record SlotChosen(
    int Attempt, int Session, string SessionTitle, TrainingMovementPattern Pattern, string ExerciseId, string Via, bool LeadsSession,
    IReadOnlyList<string> Considered) : SelectionEvent(Attempt);

/// <summary>A slot that took nothing, and why (the generator's own reason).</summary>
public sealed record SlotSkipped(int Attempt, int Session, string SessionTitle, TrainingMovementPattern Pattern, string Reason) : SelectionEvent(Attempt);

/// <summary>The ranked candidates of an accessory slot, after the generator's rules and reorderings, with the deficit score each had.</summary>
public sealed record AccessoryRanked(int Attempt, int Session, string SessionTitle, string SlotKind, IReadOnlyList<AccessoryEntry> Candidates) : SelectionEvent(Attempt);

public sealed record AccessoryEntry(string ExerciseId, decimal DeficitScore);

/// <summary>The accessory a slot took, or null when no ranked candidate fitted the session (time or ceilings).</summary>
public sealed record AccessoryChosen(int Attempt, int Session, string SessionTitle, string SlotKind, string? ExerciseId, int RankedCount) : SelectionEvent(Attempt);

/// <summary>An exercise added afterwards for a muscle still under its range: the ranked candidates and the one taken (null: none fitted).</summary>
public sealed record ShortfallRanked(int Attempt, string Muscle, IReadOnlyList<string> Candidates, string? ChosenExerciseId, int? ChosenSession) : SelectionEvent(Attempt);

/// <summary>The order the alternative finder gave for a replacement. Attempt is always 0.</summary>
public sealed record AlternativesRanked(string CurrentExerciseId, IReadOnlyList<string> Eligible, IReadOnlyList<string> Ranked, IReadOnlyList<string> InRotationPool) : SelectionEvent(0);

namespace Trazo.Domain.Planning;

public enum TrainingPlanStatus
{
    Active,
    /// <summary>Every week of the plan has passed.</summary>
    Completed,
    /// <summary>Closed by the user to start another plan. Kept so the history is never lost.</summary>
    Archived
}

/// <summary>
/// Why the user says they archived a plan. The names are stored and exported as they are: never rename one. It is only kept with the
/// research consent (docs/research-consent.md) and is the user's opinion, not a measure of the plan. Having completed the plan is a
/// reason of its own: archiving does not imply it.
/// </summary>
public enum PlanArchiveReason
{
    PlanCompleted,
    WantNewPlan,
    NoTime,
    TooDemanding,
    TooEasy,
    /// <summary>Discomfort while training. Health data: it also needs the health data consent.</summary>
    Discomfort,
    GoalsChanged,
    NotConvinced,
    Other
}

/// <summary>How a plan advances: by calendar weeks, or by the order of its sessions (the user trains on whatever days suit them).</summary>
public enum PlanSchedulingMode
{
    Calendar,
    Sequence
}

public enum TrainingPlanOrigin
{
    Manual,
    Generated
}

public enum PlannedSessionStatus
{
    Planned,
    Completed,
    /// <summary>Logged, but not everything prescribed was done.</summary>
    Partial,
    /// <summary>Logged as not done.</summary>
    Skipped
}

public enum WorkoutOutcome
{
    Completed,
    Partial,
    NotCompleted
}

/// <summary>Where the goal and level of a plan come from; see <see cref="TrainingPlan.DeclaredGoal"/>.</summary>
public enum ObjectiveDeclaration
{
    /// <summary>Stored before it was recorded: kept, but not acted on in a plan the user wrote.</summary>
    LegacyUnverified,
    /// <summary>The user did not say.</summary>
    NotDeclared,
    Declared
}

/// <summary>
/// A user's training plan: the profile it was generated for and the macrocycle (a list of phases).
/// Only the phase summary is stored here; the detailed sessions are generated one mesocycle at a time
/// (see <see cref="TrainingMesocycle"/>), so future sessions do not exist until they are needed and can
/// use what the user actually did.
/// </summary>
public sealed class TrainingPlan
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public TrainingPlanStatus Status { get; set; } = TrainingPlanStatus.Active;
    /// <summary>Why it was archived. Null when it was not asked, not answered or the plan is not archived.</summary>
    public PlanArchiveReason? ArchiveReason { get; set; }
    /// <summary>Immutable provenance: editing a generated plan never turns it into a manual plan.</summary>
    public TrainingPlanOrigin Origin { get; set; } = TrainingPlanOrigin.Generated;
    /// <summary>Null only in a plan the user wrote without saying what it is for. Read it through <see cref="DeclaredGoal"/>.</summary>
    public required string? Goal { get; set; }
    /// <summary>Null only in a plan the user wrote without saying their level. Read it through <see cref="DeclaredExperience"/>.</summary>
    public required string? Experience { get; set; }
    /// <summary>
    /// Whether what <see cref="Goal"/> and <see cref="Experience"/> hold was said by the person. It matters in plans the user wrote:
    /// the ones created before this was recorded were given a default for both, which cannot be told from a choice.
    /// </summary>
    public ObjectiveDeclaration ObjectiveDeclaration { get; set; } = ObjectiveDeclaration.LegacyUnverified;

    /// <summary>The goal to act on: what a generated plan was built for, or what the user said of a plan of theirs. Null otherwise.</summary>
    public string? DeclaredGoal => Declares ? Goal : null;
    public string? DeclaredExperience => Declares ? Experience : null;
    private bool Declares => Origin == TrainingPlanOrigin.Generated || ObjectiveDeclaration == ObjectiveDeclaration.Declared;
    public required string Split { get; set; }
    public DateOnly StartDate { get; set; }
    /// <summary>Plan length in periods: weeks in a calendar plan, cycles (one pass through the session rotation) in a sequence plan.</summary>
    public int TotalWeeks { get; set; }
    public PlanSchedulingMode SchedulingMode { get; set; } = PlanSchedulingMode.Calendar;
    /// <summary>Sessions in one period: the training days of a calendar plan, the sessions of one rotation in a sequence plan.</summary>
    public int SessionsPerPeriod { get; set; }
    /// <summary>
    /// Days the calendar has been moved forward by rescheduling the plan from today. <see cref="StartDate"/> already includes them;
    /// the date a workout may be registered from is <c>StartDate - ScheduleShiftDays</c>, so rescheduling never closes the past.
    /// </summary>
    public int ScheduleShiftDays { get; set; }
    public string[] TrainingDays { get; set; } = [];
    public int MaxSessionMinutes { get; set; }
    /// <summary>Equipment tokens the user has. Empty means everything is available.</summary>
    public string[] AvailableEquipment { get; set; } = [];
    public string[] ExcludedExerciseIds { get; set; } = [];
    /// <summary>Body areas with a limitation or injury (see the options endpoint). Drives exercise exclusions.</summary>
    public string[] Limitations { get; set; } = [];
    /// <summary>Per-muscle priorities as "Muscle:Priority" entries (Emphasize, Grow, Maintain). A muscle that is not listed is Grow.</summary>
    public string[] MusclePriorities { get; set; } = [];
    /// <summary>
    /// Families of lift the user wants to get stronger at (Squat, Hinge, HorizontalPush, VerticalPush; at most two). Empty = none declared,
    /// which is what every plan created before they existed has. Written once when a generated plan is created and never changed: a plan
    /// keeps the specific work it was started with, so the blocks already generated are never reinterpreted (D-P07).
    /// </summary>
    public string[] PriorityLifts { get; set; } = [];
    public bool IncludeDeloadPhases { get; set; }
    /// <summary>Training weeks between deloads (4-8), or 0 when TRAZO places them automatically.</summary>
    public int DeloadEveryTrainingWeeks { get; set; } = 4;
    /// <summary>What the user said about their starting point: Regular, New or Returning.</summary>
    public string Readiness { get; set; } = "Regular";
    /// <summary>Weeks at the start of the plan that are preparation (part of <see cref="TotalWeeks"/>); zero when there is none.</summary>
    public int PreparationWeeks { get; set; }
    /// <summary>A "Returning" plan whose break was long (three months or more): an experienced lifter then gets a heavier-handed preparation than after a short one.</summary>
    public bool LongBreak { get; set; }
    /// <summary>Makes selection reproducible: the same profile and seed always give the same plan.</summary>
    public int Seed { get; set; }
    /// <summary>
    /// The generation rules of the prebuilt program the plan was started from (see <c>ProgramStrategy</c>), used by every
    /// block of the plan. Written once, when the plan is created. Null for a manual plan, a plan generated from the user's own
    /// profile and a program plan older than this column that needs no special rule.
    /// </summary>
    public string? GenerationStrategyJson { get; set; }
    public string EngineVersion { get; set; } = string.Empty;
    public string MacrocycleName { get; set; } = string.Empty;
    public string MacrocycleNotes { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<TrainingPlanPhase> Phases { get; set; } = [];
    public List<TrainingMesocycle> Mesocycles { get; set; } = [];
}

/// <summary>One phase of the macrocycle (accumulation, intensification or deload). Summary only.</summary>
public sealed class TrainingPlanPhase
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public int SequenceNumber { get; set; }
    public required string Name { get; set; }
    public required string PhaseType { get; set; }
    /// <summary>First and last plan period (week, or cycle in a sequence plan) of the phase, 1-based. The dates exist only in calendar plans.</summary>
    public int StartPeriod { get; set; }
    public int EndPeriod { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public required string Objective { get; set; }
}

/// <summary>A generated block of consecutive weeks (at most four) inside one phase.</summary>
public sealed class TrainingMesocycle
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public int Sequence { get; set; }
    public int PhaseSequenceNumber { get; set; }
    public required string PhaseType { get; set; }
    public bool IsDeload { get; set; }
    /// <summary>First plan week (1-based) covered by this block.</summary>
    public int StartWeek { get; set; }
    public int Weeks { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // ---- Generation trace. Written once, when the engine generates the block, and never changed afterwards. All five are null
    // together on a block generated before the trace existed and on a manual block (no engine generated it): "no trace available".
    // Nothing is reconstructed or defaulted for those, because what was true at the time was not stored.

    /// <summary>Structured context the block was generated from (see <c>MesocycleGenerationTrace</c>). Independent of later edits to the plan.</summary>
    public string? GenerationSnapshotJson { get; set; }
    /// <summary>Layout version of <see cref="GenerationSnapshotJson"/>, so old snapshots stay readable when the layout grows.</summary>
    public int? SnapshotSchemaVersion { get; set; }
    /// <summary>Version of the engine that generated THIS block, read from the engine at the moment of generation (not from the plan).</summary>
    public string? EngineVersion { get; set; }
    /// <summary>SHA-256 of the exercise catalog as the generator saw it (see <c>CatalogFingerprint</c>). Equal catalogs give equal values.</summary>
    public string? CatalogFingerprint { get; set; }
    /// <summary>When the block was generated.</summary>
    public DateTimeOffset? GeneratedAt { get; set; }
    /// <summary>
    /// The engine configuration (<c>engine_configs</c>) in force when the block was generated. Null for a block generated before the
    /// configuration existed and for a manual block: its configuration is then found by the date of the block, and says so. Never rewritten.
    /// </summary>
    public int? EngineConfigId { get; set; }
    /// <summary>
    /// One entry for every time the pending part of the block was generated again (the user changed the training days), with the first
    /// week replaced and the trace of that generation. The trace above stays the one of the original sessions. Null: never regenerated.
    /// </summary>
    public string? RegenerationsJson { get; set; }

    public List<PlannedSession> Sessions { get; set; } = [];
}

public sealed class PlannedSession
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public Guid MesocycleId { get; set; }
    /// <summary>Plan week, 1-based.</summary>
    public int WeekNumber { get; set; }
    /// <summary>Planned date. Null in a sequence plan: those sessions have no date, only a place in the program.</summary>
    public DateOnly? Date { get; set; }
    /// <summary>
    /// Position of the session in the program, 1-based and unique inside the plan. It is the identity of the session in the
    /// program order and never changes when the user logs the session on a different day than planned.
    /// </summary>
    public int SequenceIndex { get; set; }
    public required string Title { get; set; }
    public int EstimatedDurationMinutes { get; set; }
    /// <summary>
    /// The prescription as JSON <c>{"exercises":[...]}</c>, the contract the engine's adaptation adjuster edits
    /// (sets, repetitions, RIR, rest, load target, progression rule, muscle groups).
    /// </summary>
    public required string PrescriptionJson { get; set; }

    // ---- Original prescription. Written once, when the session is created, and never changed afterwards (EF refuses to). It is null on
    // a session created before it existed, on a manual session and on a session whose original could not be recovered: "no snapshot",
    // never rebuilt from today's catalog or engine. The three columns are null together, except PrescriptionSource, which only
    // says who authored the first prescription.

    /// <summary>The prescription exactly as the engine generated it (the same layout as <see cref="PrescriptionJson"/>). Only for engine-generated sessions.</summary>
    public string? OriginalPrescriptionJson { get; set; }
    /// <summary>Layout version of <see cref="OriginalPrescriptionJson"/> (see <c>PrescriptionChangeTrace.SnapshotSchemaVersion</c>).</summary>
    public int? OriginalPrescriptionSchemaVersion { get; set; }
    /// <summary>Who authored the first prescription: <see cref="PrescriptionSources.Engine"/> or <see cref="PrescriptionSources.User"/>. Null when it was not recorded.</summary>
    public string? PrescriptionSource { get; set; }
    public PlannedSessionStatus Status { get; set; } = PlannedSessionStatus.Planned;
    public DateTimeOffset UpdatedAt { get; set; }
    /// <summary>
    /// Optimistic-concurrency token: how many times the row has been modified (0 when created and on sessions that existed before the column).
    /// EF puts the value it read in the WHERE of every UPDATE and DELETE, and <c>TrazoDbContext</c> advances it on every UPDATE, so a write built on
    /// a stale copy of the session affects no row and fails with <c>DbUpdateConcurrencyException</c> instead of silently overwriting the winner.
    /// Never set it by hand.
    /// </summary>
    public int Version { get; set; }
}

/// <summary>What the user did in one planned session, and how it felt.</summary>
public sealed class WorkoutLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid PlanId { get; set; }
    public Guid PlannedSessionId { get; set; }
    /// <summary>When the log was REGISTERED in TRAZO (server clock). The time the workout happened is <see cref="PerformedAt"/>.</summary>
    public DateTimeOffset LoggedAt { get; set; }
    /// <summary>When the workout really happened. Defaults to the registration time; it is the chronology of all the evidence.</summary>
    public DateTimeOffset PerformedAt { get; set; }
    /// <summary>The local date of <see cref="PerformedAt"/> in <see cref="TimeZoneId"/> (the day the user trained).</summary>
    public DateOnly PerformedOn { get; set; }
    /// <summary>IANA zone used to compute <see cref="PerformedOn"/>.</summary>
    public string TimeZoneId { get; set; } = string.Empty;
    /// <summary>Optional idempotency key sent by the client: the same key always means the same request.</summary>
    public Guid? ClientRequestId { get; set; }
    public WorkoutOutcome Outcome { get; set; }
    /// <summary>None, Time, Fatigue, Equipment, Motivation, Illness or Other.</summary>
    public string NonCompletionReason { get; set; } = "None";
    /// <summary>Unknown, Good, Partial or Insufficient.</summary>
    public string Recovery { get; set; } = "Unknown";
    /// <summary>Whole-session effort, 0 to 10.</summary>
    public decimal? SessionRpe { get; set; }
    public bool PainReported { get; set; }
    public string? Notes { get; set; }
    /// <summary>
    /// Post-exercise answers, one object per exercise (the engine's format): <c>[{"exerciseId":"bench","stimulus":"adequate","discomfort":"none","preFatigue":"recovered"}]</c>.
    /// Collected for every account; only Premium adapts the plan from them.
    /// </summary>
    public string? ExerciseFeedbackJson { get; set; }
    /// <summary>
    /// Answers about each muscle trained: <c>[{"muscle":"Chest","recovery":"recovered","workload":"low"}]</c>. Collected for every
    /// account; only Premium adapts the plan from them.
    /// </summary>
    public string? MuscleFeedbackJson { get; set; }
    /// <summary>
    /// What the person answered when asked for the next weight they have:
    /// <c>[{"exerciseId":"bench","fromKg":60,"heavier":true,"nextKg":62.5}]</c>, with no <c>nextKg</c> when they did not know.
    /// </summary>
    public string? LoadAnswersJson { get; set; }
    /// <summary>
    /// What the repetitions of a one-sided exercise in this log mean. 0 (the default, and every log made before the convention): not known, they may be per side or in total and are never reinterpreted.
    /// 1: per side (the person entered the repetitions of ONE side). Only the app that shows the per-side wording sends 1. Two-sided exercises are not affected.
    /// </summary>
    public int RepetitionConvention { get; set; }

    public List<WorkoutSetLog> Sets { get; set; } = [];
}

public sealed class WorkoutSetLog
{
    public Guid Id { get; set; }
    public Guid WorkoutLogId { get; set; }
    public required string ExerciseId { get; set; }
    public int SetNumber { get; set; }
    /// <summary>0 for the main set; 1 and up for the segments that follow it in a drop set, rest-pause or myo-reps set.</summary>
    public int SegmentIndex { get; set; }
    public decimal? WeightKg { get; set; }
    public int? Repetitions { get; set; }
    public decimal? Rir { get; set; }
    public bool Completed { get; set; } = true;
    /// <summary>When a set was not done: fatigue, pain, time, equipment, illness, motivation or other.</summary>
    public string? SkippedReason { get; set; }
    public bool PainReported { get; set; }
}

/// <summary>Audit of the changes the engine made to future sessions on its own, also used for cooldowns.</summary>
public sealed class PlanAdaptation
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public Guid? WorkoutLogId { get; set; }
    /// <summary>reduction_sets, raise_reserve, restore_sets, deload, hold_progression, load_update.</summary>
    public required string Kind { get; set; }
    public string[] ExerciseIds { get; set; } = [];
    public int SessionsChanged { get; set; }
    public required string Explanation { get; set; }
    public DateTimeOffset AppliedAt { get; set; }
    /// <summary>When the workout that caused the change happened (its <c>PerformedAt</c>). Cooldowns are measured from it. Null on old rows.</summary>
    public DateTimeOffset? EvidenceAt { get; set; }

    // ---- Prescription traceability (see PrescriptionChangeTrace). Null on rows written before it existed: nothing is reconstructed for them.

    /// <summary>Who made the change: <see cref="PrescriptionSources.Engine"/>, <see cref="PrescriptionSources.User"/> or <see cref="PrescriptionSources.Administrator"/>. Null on old rows.</summary>
    public string? Source { get; set; }
    /// <summary>Version of the engine that decided an automatic change. Null for user changes and for old rows.</summary>
    public string? EngineVersion { get; set; }
    /// <summary>Layout version of <see cref="ChangesJson"/>.</summary>
    public int? SchemaVersion { get; set; }
    /// <summary>
    /// Which sessions this operation changed and how: for each one the exact prescription before and after. Null when the operation changed
    /// no prescription, and on rows written before the trace existed.
    /// </summary>
    public string? ChangesJson { get; set; }
}

/// <summary>Who authored a prescription or a change to it.</summary>
public static class PrescriptionSources
{
    public const string Engine = "engine";
    public const string User = "user";
    public const string Administrator = "admin";
}

/// <summary>
/// The user's lasting changes to one session of the week of a generated plan, identified by the session's title: applied to
/// every block generated afterwards (docs/plan-customisation.md).
/// </summary>
public sealed class PlanSessionAdjustment
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public required string SessionTitle { get; set; }
    public required string AdjustmentJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

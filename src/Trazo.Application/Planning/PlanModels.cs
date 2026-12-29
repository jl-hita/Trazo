using Trazo.Training;
namespace Trazo.Application.Planning;

// Views returned by the plan service. They only ever describe the macrocycle (phases) and the CURRENT week:
// no view contains the sessions of future weeks.

public sealed record PhaseView(
    int Sequence, string Name, string Type, DateOnly? StartDate, DateOnly? EndDate, string Objective, int StartPeriod = 0, int EndPeriod = 0);

public sealed record MacrocycleView(string Name, string Notes, IReadOnlyList<PhaseView> Phases);

public sealed record MesocycleView(int Sequence, string PhaseType, bool IsDeload, int StartWeek, int Weeks, int WeekInBlock);

public sealed record PlanView(
    Guid Id,
    string Status,
    string Origin,
    string Timeline,
    int CurrentWeek,
    int TotalWeeks,
    DateOnly StartDate,
    DateOnly? EndDate,
    string Goal,
    string Experience,
    string Split,
    IReadOnlyList<string> TrainingDays,
    int MaxSessionMinutes,
    IReadOnlyList<string> AvailableEquipment,
    IReadOnlyList<string> ExcludedExerciseIds,
    IReadOnlyList<string> Limitations,
    int? CurrentPhase,
    MacrocycleView Macrocycle,
    string Disclaimer,
    string SchedulingMode = "Calendar",
    int SessionsPerPeriod = 0,
    IReadOnlyDictionary<string, string>? MusclePriorities = null,
    IReadOnlyList<PriorityDeliveryView>? PriorityDelivery = null,
    // The first day a workout of this plan can be dated.
    DateOnly? EarliestLogDate = null,
    // Whether the user can change the training days and split: a generated calendar plan, not a prebuilt program, not finished.
    bool CanChangeTrainingDays = false,
    // Families of lift the plan was created to get stronger at (empty = none declared). Fixed for the life of the plan.
    IReadOnlyList<string>? PriorityLifts = null,
    // Null when no lift was declared or there is no block to look at yet.
    IReadOnlyList<PriorityLiftDeliveryView>? PriorityLiftDelivery = null,
    // What the person should know about the plan as a whole, such as a material that allows no pulling. Null when there is nothing.
    IReadOnlyList<string>? Notices = null);

/// <summary>
/// What a muscle priority asked for and what the block in progress really holds, in effective weekly sets. <c>Status</c> is Met, Below or Above;
/// <c>Note</c> explains a shortfall (or an excess in maintenance) and is null when the block holds what was asked. Present only while the
/// block was generated with the current priorities; a change applies from the next block.
/// </summary>
public sealed record PriorityDeliveryView(string Muscle, string Priority, decimal TargetSets, decimal AssignedSets, string Status, string? Note);

/// <summary>
/// What the block in progress really does for a declared lift family. <paramref name="Status"/>: <c>Lift</c> (the lift itself leads
/// sessions), <c>Variation</c> (only a variation of it could) or <c>NotApplied</c> (nothing the profile can do: no specific work).
/// </summary>
public sealed record PriorityLiftDeliveryView(string Family, string Status, IReadOnlyList<string> Exercises, int SessionsPerWeek);

public sealed record ExerciseView(
    string ExerciseId,
    string Name,
    int Order,
    int Sets,
    int MinRepetitions,
    int MaxRepetitions,
    decimal? TargetRir,
    int RestSeconds,
    string ProgressionRule,
    decimal? TargetLoadKg,
    string? LoadBasis,
    int? WarmupSets,
    string? WarmupNote,
    IReadOnlyList<string> PrimaryMuscles,
    IReadOnlyList<string> SecondaryMuscles,
    string? SwappedFromExerciseId,
    LastPerformanceView? LastPerformance = null,
    string? SupersetGroup = null,
    bool IsExtra = false,
    /// <summary>
    /// A swapped exercise the user has never done: what they did the last time with the exercise it replaced, as a reference only
    /// (<c>SuggestionBasis</c> is <c>reference</c>, no load is proposed). Null when the exercise was not swapped or has its own history.
    /// </summary>
    LastPerformanceView? ReplacedPerformance = null,
    // Only for apps that declare the techniques capability; null means straight sets.
    Trazo.Training.TrainingTechniquePrescription? Technique = null,
    // What the weight of a set means: External, Bodyweight, BodyweightLoadable or Assisted. An app that does not know it keeps asking for a weight.
    string LoadMode = "External",
    /// <summary>
    /// Pain, a strong discomfort, a pause or a deload: neither the plan nor the app may propose more load than was last lifted.
    /// </summary>
    bool IncreaseOnHold = false,
    /// <summary>Dumbbells that carry one set: 2 = the weight is that of EACH dumbbell, 1 = the single dumbbell; null = not a dumbbell exercise or not classified (see docs/dumbbell-load-convention.md).</summary>
    int? DumbbellCount = null,
    /// <summary>Done one side at a time: the repetitions to enter are those of each side (the log then states <c>repetitionConvention</c> 1).</summary>
    bool IsUnilateral = false);

/// <summary>One set of the last time the user did an exercise.</summary>
public sealed record LastSetView(int SetNumber, decimal? WeightKg, int? Repetitions, decimal? Rir);

/// <summary>
/// What the user did the last time with an exercise (any plan) and a proposed working load for the next time:
/// <c>SuggestionBasis</c> is <c>repeat</c> (same load) or <c>increase</c> (every set reached the top of the range).
/// </summary>
/// <summary>
/// <c>SuggestionBasis</c> is <c>repeat</c>, <c>increase</c> or <c>estimate</c> (Premium: from the estimated maximum of the last <c>BasedOnSessions</c> sessions of the exercise).
/// </summary>
public sealed record LastPerformanceView(DateOnly Date, IReadOnlyList<LastSetView> Sets, decimal? SuggestedLoadKg, string? SuggestionBasis, int? BasedOnSessions = null,
    /// <summary>Only what was done is given: the account has no recommendations for this plan, so the app proposes and prefills nothing.</summary>
    bool AdviceWithheld = false,
    /// <summary>
    /// The load should change but which one there is is not known: "next_available" or "lower_available". Never comes with a
    /// proposed number. Absent for apps that do not read it, which keep the load last used.
    /// </summary>
    string? LoadGuidance = null,
    // Set when the app may ask for the next weight the person has (see LoadQuestionView). Older apps ignore it.
    LoadQuestionView? LoadQuestion = null);

public sealed record LoggedSetView(string ExerciseId, int SetNumber, decimal? WeightKg, int? Repetitions, decimal? Rir, bool Completed, string? SkippedReason, bool Pain, int Segment = 0);

public sealed record LogView(
    Guid Id, DateTimeOffset LoggedAt, string Outcome, string NonCompletionReason, string Recovery, decimal? SessionRpe,
    bool PainReported, string? Notes, IReadOnlyList<LoggedSetView> Sets, DateTimeOffset? PerformedAt = null, DateOnly? PerformedOn = null,
    // What was answered about each exercise, so a workout taken back to be corrected keeps it.
    IReadOnlyDictionary<string, ExerciseFeedbackInput>? ExerciseFeedback = null);

/// <summary><c>Date</c> is the planned date; <c>SequenceIndex</c> is the position of the session in the program (it never changes).</summary>
public sealed record SessionView(
    Guid Id, int WeekNumber, DateOnly? Date, DayOfWeek? Day, string Title, int EstimatedDurationMinutes, string Status,
    IReadOnlyList<ExerciseView> Exercises, LogView? Log, int SequenceIndex = 0,
    // How each superset letter is alternated, for apps that declare the techniques capability.
    IReadOnlyList<Trazo.Training.TrainingSupersetPrescription>? Supersets = null,
    // The user fixed something in this session of a generated plan.
    bool Customised = false,
    /// <summary>A pending session left without any exercise by the user's limitations: it cannot be logged until it has one.</summary>
    bool NeedsReview = false,
    /// <summary>A session still to be done of a plan the user wrote: what they answer or lift never changes it.</summary>
    bool Manual = false,
    /// <summary>A manual plan without Premium: the app gives no advice of its own on what load to use either.</summary>
    bool AdviceWithheld = false);

public sealed record WeekView(
    Guid PlanId, int WeekNumber, DateOnly? WeekStart, DateOnly? WeekEnd, string Timeline, MesocycleView? Mesocycle,
    IReadOnlyList<SessionView> Sessions, bool Locked = false);

/// <summary>One week of the current block with its sessions (prescription and, once done, the log).</summary>
public sealed record BlockWeekView(int WeekNumber, DateOnly? WeekStart, DateOnly? WeekEnd, bool IsCurrent, IReadOnlyList<SessionView> Sessions);

/// <summary>
/// The whole current block (mesocycle, at most four weeks) so the user sees where the month is going: volume and intensity
/// per week. Later blocks are never served: they do not exist until their first week arrives.
/// </summary>
public sealed record BlockView(Guid PlanId, MesocycleView? Mesocycle, IReadOnlyList<BlockWeekView> Weeks, bool Locked = false);

/// <summary>One thing the engine did (or decided not to do) after a session, in words the user can read.</summary>
/// <param name="Kind">reduction_sets, raise_reserve, restore_sets, deload, hold_progression, muscle_add_set, muscle_reduce_set, load_update, reentry, reschedule, skip or review.</param>
/// <param name="Changed">False for a review that left the plan as it was.</param>
public sealed record AdaptationEntryView(
    Guid Id, DateTimeOffset At, string Kind, string Summary, string Explanation, IReadOnlyList<ExerciseRefView> Exercises, int SessionsChanged,
    bool Changed, string? SourceSession, DateOnly? SourceDate);

public sealed record ExerciseRefView(string ExerciseId, string Name);

/// <summary>
/// The adjustments of the current plan, newest first, with totals. <c>Scope</c> is <c>block</c> (the block in progress, the default) or <c>plan</c>
/// (every block of the active plan); the totals and the entries follow it. <c>PlanChanges</c> is the number of changes in the whole plan and
/// <c>HasEarlier</c> says there is more than the block shows. <c>Automatic</c> is false when the account has no automatic adaptation.
/// </summary>
public sealed record AdaptationHistoryView(
    int Reviews, int Changes, int SessionsAdjusted, bool Automatic, IReadOnlyList<AdaptationEntryView> Entries,
    string Scope = "block", int PlanChanges = 0, bool HasEarlier = false,
    /// <summary>Load recommendations the user accepted: theirs, so they are in neither <c>Changes</c> nor <c>SessionsAdjusted</c>.</summary>
    int AcceptedByUser = 0);

/// <summary>One decision of longitudinal learning: how the weekly sets of a muscle changed for a block and why. Action is decrease, restore, hold or abstain.</summary>
public sealed record VolumeDecisionView(
    int BlockSequence, string Muscle, string Action, decimal BaselineSets, decimal PreviousSets, decimal ProposedSets,
    string Reason, string PolicyVersion);

public sealed record VolumeDecisionsView(IReadOnlyList<VolumeDecisionView> Decisions);

public sealed record AppliedAdaptationView(string Kind, IReadOnlyList<string> ExerciseIds, int SessionsChanged, string Explanation);

public sealed record ExerciseAdviceView(string ExerciseId, string Action, string Explanation, decimal? NextLoadKg, IReadOnlyList<int>? SuggestedRepetitions);

public sealed record AdaptationReport(
    IReadOnlyList<ExerciseAdviceView> Exercises, string SessionAction, string SessionExplanation,
    IReadOnlyList<AppliedAdaptationView> Applied, IReadOnlyList<string> Notes, bool Locked = false,
    /// <summary>The plan is the user's own: nothing in this report was or will be written into it.</summary>
    bool Manual = false);

/// <summary><c>Replayed</c> is true when the session had already been logged with exactly the same data: the saved result is returned again.</summary>
public sealed record LogResult(SessionView Session, AdaptationReport Adaptation, bool Replayed = false);

public sealed record AlternativeView(
    string ExerciseId, string Name, string MovementPattern, IReadOnlyList<string> PrimaryMuscles,
    IReadOnlyList<string> RequiredEquipment, string MatchLevel,
    // How it compares with the replaced exercise: "same", "similar" or "different" (see TrainingExerciseAlternativeFinder).
    string? Similarity = null, IReadOnlyList<string>? LostMuscles = null, IReadOnlyList<string>? LostFunctions = null,
    bool LessLoadable = false,
    // How far it keeps the purpose of the replaced exercise (category and the dimensions compared); null when the pair could not be compared. Derived, never stored.
    AlternativeSuitability? Suitability = null);

public sealed record AlternativesResult(string ExerciseId, IReadOnlyList<AlternativeView> Alternatives, string? Message);

public sealed record HistoryItem(
    Guid SessionId, int WeekNumber, DateOnly? Date, string Title, string Outcome, DateTimeOffset LoggedAt, int CompletedSets, int PlannedSets,
    DateTimeOffset? PerformedAt = null);

/// <summary>
/// Volume of one plan week, in sets. <see cref="PlannedSets"/> is null while the block of that week has not been generated
/// yet (blocks are generated when reached, so the future is never stored); <see cref="CompletedSets"/> is null for weeks
/// that have not started.
/// </summary>
public sealed record WeekLoadView(
    int Week, DateOnly? WeekStart, string? PhaseType, bool IsDeload, int? PlannedSets, int? CompletedSets, int PlannedSessions, int LoggedSessions);

/// <summary>
/// Volume of the whole plan, one entry per period, to draw planned against real load. A period is a plan week in a calendar plan and a
/// rotation (a group of sessions, not seven days) in a sequence plan: <paramref name="PeriodKind"/> says which. What the user really
/// received in time is in <paramref name="Rolling"/>.
/// </summary>
public sealed record PlanLoadView(
    Guid PlanId, int TotalWeeks, int CurrentWeek, string Unit, IReadOnlyList<WeekLoadView> Weeks, string PeriodKind = "Week",
    RollingLoadView? Rolling = null);

/// <summary>
/// The dose of the last seven real days against what the current block prescribes per seven days. <paramref name="ObservedSessionsPer7Days"/>
/// is null while there is not enough evidence of the user's pace (see <c>LoadMetrics</c>); <paramref name="NominalSessionsPer7Days"/> is what
/// they planned.
/// </summary>
public sealed record RollingLoadView(
    int WindowDays, DateTimeOffset From, DateTimeOffset To, int Workouts, int NominalSessionsPer7Days, decimal? ObservedSessionsPer7Days,
    IReadOnlyList<MuscleDoseView> Actual, IReadOnlyList<MuscleDoseView> PrescribedPer7Days);

/// <summary>A pending session whose planned date has passed. It can still be registered, or skipped, whenever the user wants.</summary>
public sealed record OverdueSessionView(Guid Id, int SequenceIndex, string Title, DateOnly Date);

public sealed record RecoveryAlternativeView(Guid SessionId, int SequenceIndex, string Title);

/// <summary>
/// Whether the muscles of the session are recovered: <c>State</c> is Ready, Caution or Wait, <c>AvailableAt</c> the estimate (null when
/// ready), <c>Reasons</c> why it is better to wait, and <c>Alternatives</c> later pending sessions that are ready now. Advice only.
/// </summary>
public sealed record AvailabilityView(string State, DateTimeOffset? AvailableAt, IReadOnlyList<string> Reasons, IReadOnlyList<RecoveryAlternativeView> Alternatives);

/// <summary>Where the session is in the program: its period (week of the plan), place inside it and block.</summary>
public sealed record NextPositionView(int Period, int SessionInPeriod, int SessionsInPeriod, MesocycleView? Mesocycle);

/// <summary>
/// The session the user should do next, decided by the backend so no client has to work it out. <c>Session</c> is null when nothing
/// is pending (plan finished or locked). <c>Availability</c> is Premium: without it <c>AvailabilityLocked</c> is true.
/// </summary>
public sealed record NextSessionView(
    Guid PlanId, string SchedulingMode, string Timeline, SessionView? Session, NextPositionView? Position,
    AvailabilityView? Availability, bool AvailabilityLocked, IReadOnlyList<OverdueSessionView> Overdue, bool Locked = false,
    ReentryView? Reentry = null, RescheduleOfferView? Reschedule = null, AdjustmentView? Adjustment = null, FrequencyView? Frequency = null);

/// <summary>
/// The pace the user really keeps against the plan's: <c>State</c> is Unknown, OnTrack, Below or Above; <c>Observed</c> and <c>Nominal</c> are sessions
/// per seven days; <c>SuggestedSessionsPerWeek</c> is only set when the pace is clearly lower. Informative: it changes nothing in the plan.
/// </summary>
public sealed record FrequencyView(
    string State, decimal? Observed, int Nominal, int? SuggestedSessionsPerWeek, string Message, Guid? ProposalId = null);

/// <summary>
/// What to do about the sessions not done, decided by <c>AdjustmentAdvisor</c> from the real state: <c>Strategy</c> is Continue, Shift, EaseBack
/// or Rebuild; <c>Reason</c> the code and <c>Message</c> the explanation. <c>CanReschedule</c> offers <c>POST plans/current/reschedule</c>;
/// <c>SuggestSkip</c> says omitting the oldest late session (<c>POST plans/current/sessions/{id}/skip</c>) is better than recovering it.
/// Omitting is always available while there is a pending session and is never done on its own.
/// </summary>
public sealed record AdjustmentView(string Strategy, string Reason, string Message, int EaseBackSessions, bool CanReschedule, bool SuggestSkip, bool CanSkip);

/// <summary>Omits a pending session on purpose: <c>Reason</c> is Time, Fatigue, Equipment, Motivation, Illness or Other.</summary>
public sealed record SkipSessionRequest(string? Reason, string? Notes);

/// <summary>
/// Optional body of the archive request; older clients send none. <c>Reason</c> is the name of a <c>PlanArchiveReason</c> and
/// <c>PlanId</c> the plan the user was looking at when asked, so the answer is never attached to another one.
/// </summary>
public sealed record ArchivePlanRequest(string? Reason, Guid? PlanId);

/// <summary>Muscle to priority (Emphasize, Grow, Maintain). A muscle that is not listed is Grow; an empty map clears every priority.</summary>
public sealed record UpdateMusclePrioritiesRequest(IReadOnlyDictionary<string, string>? MusclePriorities);

/// <summary>The body areas (Knee, Shoulder, LowerBack, Wrist, Elbow) the user cannot load now; replaces the previous set, empty clears it.</summary>
public sealed record UpdateLimitationsRequest(IReadOnlyList<string>? Limitations);

/// <summary>What omitting did: the session (now Skipped), the next one, and whether the omission also adapted the plan (physical reasons, Premium).</summary>
public sealed record SkipResult(SessionView Session, bool Adapted, string Message);

/// <summary>Shown when the user has been away for a long time: advice to ease back in. The plan does not move meanwhile.</summary>
public sealed record ReentryView(int DaysSinceLastWorkout, string Message, bool Applied = false);

/// <summary>Offered in a calendar plan when the program is at least a week behind the calendar: <c>POST plans/current/reschedule</c> moves it to today.</summary>
public sealed record RescheduleOfferView(int WeeksBehind);

/// <summary>What rescheduling did: whole weeks the pending program moved forward, sessions whose date changed, and the plan's new dates.</summary>
public sealed record RescheduleResult(int WeeksShifted, int SessionsMoved, DateOnly StartDate, DateOnly EndDate);

public sealed record PlanOptions(
    IReadOnlyList<string> Goals, IReadOnlyList<string> Experience, IReadOnlyList<string> Splits,
    IReadOnlyList<string> Days, IReadOnlyList<string> Limitations, IReadOnlyList<string> Equipment,
    int MinimumTrainingDays, int MaximumTrainingDays, int MinimumSessionMinutes, int MaximumSessionMinutes,
    int MinimumTotalWeeks, int MaximumTotalWeeks, int DefaultTotalWeeks,
    IReadOnlyList<DayOption> DayOptions, string WeekStartsOn, string DefaultTimeZone,
    IReadOnlyList<string>? SchedulingModes = null, int MinimumSessionsPerPeriod = 2, int MaximumSessionsPerPeriod = 6,
    IReadOnlyList<SplitSupportOption>? SplitSupport = null,
    PreparationOptions? Preparation = null,
    PriorityLiftOptions? PriorityLifts = null,
    // The server can show the first week of a plan before creating it.
    bool Preview = true);

/// <summary>The first week of a plan that has not been created. <c>Seed</c> sent back when creating gives this same week.</summary>
public sealed record PlanPreview(int Seed, IReadOnlyList<PreviewSession> Sessions, IReadOnlyList<string>? Notices = null);

public sealed record PreviewSession(string Title, DateOnly? Date, DayOfWeek? Day, int EstimatedDurationMinutes, IReadOnlyList<PreviewExercise> Exercises);

public sealed record PreviewExercise(string ExerciseId, string Name, int Sets, int MinRepetitions, int MaxRepetitions);

/// <summary>
/// The families of lift a person can declare as the ones they want to get stronger at, how many at most, and the goals that accept them.
/// Absent in a server that does not know them, so a client only offers what the server understands.
/// </summary>
public sealed record PriorityLiftOptions(IReadOnlyList<string> Families, int Maximum, IReadOnlyList<string> Goals);

/// <summary>The starting points a plan can declare and the weeks of preparation each one suggests (the user may change them within the limits).</summary>
public sealed record PreparationOptions(
    IReadOnlyList<string> Readiness, int MinimumWeeks, int MaximumWeeks, int NewWeeks, int ReturningShortBreakWeeks,
    int ReturningLongBreakWeeks, int LongBreakMonths, int MinimumWeeksAfter);

/// <summary>
/// What a split supports: the numbers of training days it accepts in a calendar plan and the numbers of sessions per period it accepts
/// in a sequence plan. The backend owns these rules; a client should offer only these combinations.
/// </summary>
public sealed record SplitSupportOption(string Split, IReadOnlyList<int> CalendarDays, IReadOnlyList<int> SequenceSessions);

/// <summary>A day of the week with a stable id (the English name used everywhere in the API), ISO number (Monday = 1) and Spanish labels.</summary>
public sealed record DayOption(string Id, int IsoNumber, string Label, string ShortLabel);

// Requests.

public sealed record LogSetRequest(
    string? ExerciseId, int? SetNumber, decimal? WeightKg, int? Repetitions, decimal? Rir, bool? Completed,
    string? SkippedReason, bool? PainReported,
    // 0 (or absent) is the main set; 1-10 are the segments that follow it.
    int? Segment = null);

public sealed record LogSessionRequest(
    string? Outcome, string? NonCompletionReason, string? Recovery, decimal? SessionRpe, bool? PainReported,
    string? Notes, LogSetRequest[]? Sets, Dictionary<string, ExerciseFeedbackInput>? ExerciseFeedback = null,
    DateTimeOffset? PerformedAt = null, Guid? ClientRequestId = null, Dictionary<string, MuscleFeedbackInput>? MuscleFeedback = null,
    LoadAnswerRequest[]? LoadAnswers = null,
    // 1 = the repetitions of a one-sided exercise are per side (sent by the app that says so); 0 or absent = not stated.
    int? RepetitionConvention = null);

/// <summary>
/// The two questions about a muscle: how recovered it was before its first exercise (recovered|justRecovered|notRecovered) and how
/// much work it was after its last one (low|adequate|high). The key is the muscle name used in the prescriptions.
/// </summary>
public sealed record MuscleFeedbackInput(string? Recovery, string? Workload);

/// <summary>The three post-exercise questions: stimulus low|adequate|high, discomfort none|mild|strong, pre-fatigue recovered|loaded.</summary>
/// <summary>
/// The answers about one exercise. <c>Pain</c> says it hurt; the app sends it for an exercise that is no longer in the session
/// (swapped during the workout), whose sets cannot carry the flag.
/// </summary>
public sealed record ExerciseFeedbackInput(string? Stimulus, string? Discomfort, string? PreFatigue, bool Pain = false);

/// <summary>An exercise the user adds to one session. Sets, repetitions, RIR and rest are optional and default to a moderate dose.</summary>
public sealed record AddExerciseRequest(string? ExerciseId, int? Sets, int? MinRepetitions, int? MaxRepetitions, decimal? TargetRir, int? RestSeconds);

public sealed record SwapRequest(string? ReplacementExerciseId, bool? ApplyToRemainingBlock);

/// <summary>A plan written by the user: one weekly routine (the training days) repeated for every week of the plan.</summary>
public sealed record ManualPlanInput(
    string? Name, string? Notes, DateOnly? StartDate, int? TotalWeeks, string? Goal, string? Experience,
    ManualDayInput[]? Days, string? TimeZone = null, string? SchedulingMode = null);

/// <summary>
/// A pending session of a generated plan as the user wants it. <c>Scope</c> is "session" (only this one) or "plan" (this one
/// and its later repetitions, in this block and the next ones).
/// </summary>
public sealed record SessionEditRequest(string? Scope, ManualExerciseInput[]? Exercises, ManualSupersetInput[]? Supersets = null);

public sealed record SessionMinutesRequest(int? Minutes, bool? ApplyToPendingWeeks = null, Guid[]? StartedSessionIds = null);

/// <summary>What applying a new time to the weeks not started would do. <c>FromWeek</c> is null when no written session would change.</summary>
public sealed record SessionMinutesPreview(
    int Minutes, int? FromWeek, DateOnly? FromDate, int UpdatedSessions, int KeptSessions,
    int LongestBefore, int LongestAfter, int SetsBefore, int SetsAfter);

/// <summary>The weekdays wanted (English names) and the split; a null split keeps the current one if those days allow it.</summary>
public sealed record TrainingDaysRequest(string[]? Days, string? Split = null);

/// <summary>
/// What a change of training days would do. <c>Changes</c> is false when days and split are already the plan's. <c>Comparison</c> is one
/// typical week of the same block with the current and the new days. <c>AdjustedSessions</c> counts the sessions to be replaced that no
/// longer read as generated (automatic adjustments or the user's own changes); <c>LostAdjustments</c> are the sessions whose lasting
/// changes have no session of the same name to return to.
/// </summary>
public sealed record TrainingDaysPreview(
    int FromWeek, DateOnly FromDate, IReadOnlyList<string> Days, string Split, string CurrentSplit, IReadOnlyList<string> Splits,
    string RecommendedSplit, bool Changes, Frequency.FrequencyPreview? Comparison, int ReplacedSessions, int AdjustedSessions,
    IReadOnlyList<string> LostAdjustments);

public sealed record ManualDayInput(string? Day, string? Title, ManualExerciseInput[]? Exercises, ManualSupersetInput[]? Supersets = null);

/// <summary>A technique of an exercise. Only the type is required: the rest takes the default figures of that technique.</summary>
public sealed record ManualTechniqueInput(
    string? Type, string? AppliesTo = null, int? MaxSegments = null, int? RestSeconds = null, int? LoadDropPercent = null,
    int? SegmentMinRepetitions = null, int? SegmentMaxRepetitions = null, decimal? TargetRir = null);

/// <summary>How a superset letter of the day is alternated; rounds default to the most sets of its exercises.</summary>
public sealed record ManualSupersetInput(string? Group, int? Rounds = null, int? RestBetweenSeconds = null, int? RestAfterRoundSeconds = null);

public sealed record ManualExerciseInput(
    string? ExerciseId, int? Sets, int? MinRepetitions, int? MaxRepetitions, decimal? TargetRir, int? RestSeconds,
    string? SupersetGroup = null, ManualTechniqueInput? Technique = null);

/// <summary>
/// A proposal to reorganise the training days because the user persistently trains a different number of days. <c>Preview</c> is the next block
/// as the engine would generate it with the new days against the current ones. Nothing changes until it is accepted, and then only the blocks
/// generated afterwards: the block in progress is never rewritten.
/// </summary>
public sealed record FrequencyProposalView(
    Guid Id, string Kind, string Status, IReadOnlyList<string> FromDays, IReadOnlyList<string> ToDays, string Reason,
    Trazo.Application.Planning.Frequency.FrequencyPreview? Preview, DateTimeOffset CreatedAt, DateTimeOffset? DecidedAt,
    int? AppliedFromSequence, string PolicyVersion);

/// <summary>Where the user's real pace stands (Insufficient, OnTrack, Transient, PersistentReduction, PersistentReturn), the pending proposal if any, and the history.</summary>
public sealed record FrequencyOverviewView(
    string Pattern, string Message, FrequencyProposalView? Pending, IReadOnlyList<FrequencyProposalView> History, bool CanRevert);

/// <summary>Something pain holds back until the person says it is gone. Without an exercise it is the whole plan.</summary>
public sealed record PainHoldView(Guid Id, string? ExerciseId, string? ExerciseName, DateTimeOffset Since);

/// <summary>
/// The explanation of why an exercise stands in a session, from decisions that were stored. <c>Access</c> is <c>full</c> for Premium and <c>history</c> for a lapsed Premium (the explanations already
/// recorded stay readable; none is created); <c>ReadOnly</c> repeats that. Nothing in it is text: the apps render it from the fact codes.
/// </summary>
public sealed record ExplanationResult(string Access, bool ReadOnly, DecisionExplanation Explanation, EngineRecordView? EngineRecord = null, string Contract = ExplanationResult.ContractVersion)
{
    /// <summary>Layout of this answer. Apps may rely on it: fields are only ever added, and an app that does not know a fact code shows nothing for it.</summary>
    public const string ContractVersion = "explanation-api/1";
}

/// <summary>
/// Where the engine's own reasons come from, when there are any: which generation recorded them, when and with which engine. <c>Complete</c> is false when the engine's trace was cut, an observer
/// failed, or a later engine decision touched the session after the record was made; the explanation then reads each engine aspect as partial. Absent when nothing was recorded.
/// </summary>
public sealed record EngineRecordView(string Origin, DateTimeOffset RecordedAt, string EngineVersion, bool Complete, Guid? DecisionId);

using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// One generated session in program order. <c>WeekNumber</c> is the plan period number (a calendar week in calendar mode, a
/// sequence period in sequence mode); <c>Date</c> and <c>Day</c> are populated only for calendar plans.
/// </summary>
/// <param name="EstimatedDurationMinutes">What is stored and shown: the single closure of the session (<see cref="SessionClosure"/>).</param>
/// <param name="PlanningMinutes">The engine's own estimate at allocation (the volume of the peak of the block), which is what the decisions of
/// the engine about time were made with; code that decides, such as the reorganisation of the days, reads this one and not the displayed one.</param>
public sealed record GeneratedSession(
    int WeekNumber, DateOnly? Date, DayOfWeek? Day, string Title, int EstimatedDurationMinutes, string PrescriptionJson, int PlanningMinutes = 0)
{
    /// <summary>
    /// The place of the session in its week as the engine built it, which is what the selection trace names it by. The sessions of a
    /// result are ordered by date, so a plan that starts in the middle of a week does not list them in this order. Null when unknown.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int? ProgramIndex { get; init; }
}

/// <summary>
/// Result of generating one block. A successful result contains the ordered sessions and the engine's non-blocking quality report;
/// failures contain errors and no sessions. The engine version travels with the result so persisted prescriptions can be traced
/// to the rules that produced them.
/// </summary>
public sealed record MesocycleGeneration(
    IReadOnlyList<GeneratedSession> Sessions, IReadOnlyList<string> Errors, TrainingProgramQualityReport? Quality,
    string EngineVersion = "",
    // What the recorder saw of this run; not part of the plan, so it is not serialised (the serialised plan is byte-identical with and without it).
    [property: System.Text.Json.Serialization.JsonIgnore] DecisionRecorder? Recorder = null)
{
    public bool Succeeded => Errors.Count == 0 && Sessions.Count > 0;
}

/// <summary>
/// Generates ONE block of a plan with the shared pure engine. Given the same profile, seed, block, catalog, history and rotation
/// position it produces the same sessions. Calendar plans lay the unit over fixed training weekdays; sequence plans lay a continuous
/// session rotation over consecutive periods and resume at the persisted session position. The period number (and calendar date,
/// where applicable) is absolute within the plan; a period boundary never resets a sequence rotation.
/// </summary>
public static class MesocycleGenerator
{
    /// <summary>
    /// The weekly target of each configurable muscle for this profile before any learning, with the limits a learned change must respect.
    /// It uses exactly the same inputs as <see cref="Generate"/>, so the longitudinal layer reads the numbers the generator will use.
    /// </summary>
    public static IReadOnlyList<TrainingMuscleBaseline> Baselines(PlanProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var sequence = profile.SchedulingMode == Trazo.Domain.Planning.PlanSchedulingMode.Sequence;
        return TrainingMusclePriorityPlanner.Baselines(
            profile.Goal, profile.Experience, profile.MusclePriorities,
            sequence ? profile.SessionsPerPeriod : profile.TrainingDays.Count, profile.MaxSessionMinutes);
    }

    /// <param name="learnedTargets">Weekly targets from the longitudinal layer (see <c>Longitudinal.LongitudinalVolumePlanner</c>); null or empty leaves the block exactly as it was without learning.</param>
    /// <param name="rotationPosition">Sequence plans only: how many sessions the plan already has, that is, where in the rotation the
    /// block begins. It comes from what is persisted (the order of the existing sessions), never from the clock.</param>
    /// <param name="observer">Optional and passive (F5.2): receives the selection trace of the run, with what this method applied before the generator (the person's exclusions and the limitation rules) declared in its context.</param>
    /// <param name="upstreamConstraints">What an earlier step of the caller applied and this method cannot see (tolerance: <see cref="InheritedConstraints.PriorityChanges"/>); declared after the ones above. Ignored without an observer.</param>
    public static MesocycleGeneration Generate(
        PlanProfile profile,
        int seed,
        MesocycleSlot slot,
        IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        IReadOnlyList<string>? previousBlockExerciseIds = null,
        bool continuesPreviousBlock = false,
        IReadOnlyList<TrainingLoadReference>? loadReferences = null,
        int rotationPosition = 0,
        IReadOnlyDictionary<TrainingMuscleGroup, decimal>? learnedTargets = null,
        TechniqueAllowance? techniques = null,
        TrainingDensityRequest? density = null,
        bool rulesBeforeRoles = false,
        bool rulesBeforeWeeklyVolume = false,
        ISelectionObserver? observer = null,
        IReadOnlyList<InheritedConstraint>? upstreamConstraints = null,
        DecisionRecorder? recorder = null,
        bool rulesBeforeSpecificity = false)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(catalog);

        var byLimitation = LimitationRules.ExcludedExerciseIds(profile.Limitations, catalog, profile.AvailableEquipment, profile.ExcludedExerciseIds);
        var excluded = profile.ExcludedExerciseIds
            .Concat(byLimitation)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        // F5.2 delivery 3: with an observer, what this caller applied before the generator is declared to the run it watches. Passive: the lists above are
        // the ones the generator receives, the declaration is only a labelled view of them (see InheritedConstraints), and without an observer none of it is built.
        // F13.5: the explanation recorder, when the caller asks for one, watches the same run through a composite that gives it no say over steering or context.
        observer = CompositeSelectionObserver.Compose(observer, recorder);
        var watched = observer is null ? null
            : new ConstraintDeclaringObserver(observer, [.. InheritedConstraints.Exclusions(profile.ExcludedExerciseIds, byLimitation), .. upstreamConstraints ?? []]);

        var sequence = profile.SchedulingMode == Trazo.Domain.Planning.PlanSchedulingMode.Sequence;
        // The user's muscle priorities become the volume targets the allocator already understands (none = the default dose).
        var priorities = TrainingMusclePriorityPlanner.Build(
            profile.Goal, profile.Experience, profile.MusclePriorities,
            sequence ? profile.SessionsPerPeriod : profile.TrainingDays.Count, profile.MaxSessionMinutes, learnedTargets);
        if (!priorities.Succeeded) return new([], priorities.Errors, null);
        var result = TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(
            profile.Goal, profile.Experience, PlanSchedule.WeekStart(profile.StartDate, slot.StartWeek), slot.Weeks,
            sequence ? [] : profile.TrainingDays, profile.MaxSessionMinutes, profile.AvailableEquipment, excluded,
            MuscleVolumeTargets: priorities.Targets.Count > 0 ? priorities.Targets : null, IsDeload: slot.IsDeload, Split: profile.Split,
            RotationIndex: Math.Abs(seed % 1000) + slot.Sequence,
            // A preparation eases somebody in: no pending load change is asked of it.
            LoadReferences: slot.IsPreparation ? loadReferences?.Select(r => r with { Earned = null }).ToArray() : loadReferences,
            PreviousBlockExerciseIds: previousBlockExerciseIds,
            ContinuesPreviousBlock: continuesPreviousBlock,
            ReturnsFromLighterBlock: !continuesPreviousBlock && slot.Sequence > 1,
            SelectionSeed: seed,
            RulesBeforeRoles: rulesBeforeRoles,
            RulesBeforeWeeklyVolume: rulesBeforeWeeklyVolume,
            RulesBeforeSpecificity: rulesBeforeSpecificity,
            KeepsWeekWithoutPulling: profile.KeepsWeekWithoutPulling,
            CallerWritesRest: true,
            PriorityLifts: profile.PriorityLifts,
            Sequence: sequence ? new TrainingSessionSequence(profile.SessionsPerPeriod, rotationPosition) : null,
            MinimumSessionDurationMinutes: profile.MinimumSessionMinutes,
            // Only the program of the plan makes it dense; the caller only says what pain holds back.
            Density: profile.Dense ? (density ?? new TrainingDensityRequest()) with { PreferPairableExercises = profile.DensityPreferPairableExercises } : null), catalog, watched);
        if (!result.Succeeded) return new([], result.Errors, null);

        // The engine returns the sessions of every period in program order. A sequence plan keeps that order and has no dates;
        // a calendar plan places each session on its training day of the week.
        var taper = FinalTaper.Applies(profile, slot);
        var phased = result.Prescription!.Sessions.Select(session => session with
        {
            Exercises = slot.PhaseType == IntensificationPhase.PhaseType
                ? taper && session.WeekNumber == slot.Weeks
                    ? FinalTaper.Apply(IntensificationPhase.Apply(session.Exercises))
                    : IntensificationPhase.Apply(session.Exercises)
                : slot.IsPreparation ? PreparationPhase.Apply(session.Exercises, session.WeekNumber, slot.Weeks,
                    PreparationPhase.ProfileFor(profile.Readiness, profile.Experience, profile.LongBreak))
                : session.Exercises
        }).Select(session => slot.IsPreparation || (taper && session.WeekNumber == slot.Weeks)
            // The engine estimated the session before it was lowered: a shorter session says so, the same way the engine does for its own changes.
            ? session with { EstimatedDurationMinutes = (int)Math.Ceiling(TrainingProgramVolumeAllocator.EstimateDurationSeconds(session) / 60m) }
            : session).ToArray();
        var presses = LimitationRules.PressIds(catalog);
        phased = phased.Select(session => session with
        {
            Exercises = LimitationRules.ProtectPresses(session.Exercises, profile.Limitations, presses)
        }).ToArray();
        var planned = phased.Select(Planned).ToArray();
        var withoutTechniques = planned.ToArray();
        // Techniques belong to training weeks: never a deload, a preparation, nor the introductory week of a new block.
        if (techniques is not null && !slot.IsDeload && !slot.IsPreparation && TechniquePlanner.Applies(profile))
        {
            var introduction = slot.Weeks >= 3 && !continuesPreviousBlock ? 1 : 0;
            var lowered = learnedTargets?.Keys.ToArray() ?? [];
            foreach (var group in planned.Select((session, index) => (session, index))
                         .Where(x => x.session.WeekNumber != introduction && !(taper && x.session.WeekNumber == slot.Weeks)).GroupBy(x => x.session.WeekNumber).ToArray())
            {
                var week = TechniquePlanner.ApplyToWeek(
                    profile, group.Select(x => x.session).ToArray(), catalog, techniques, lowered);
                foreach (var (x, changed) in group.Zip(week)) planned[x.index] = changed;
            }
        }
        // Phases, techniques and supersets are decided: from here on the hypertrophy rest is the written one, in dense programs too.
        // PlanningMinutes keeps the estimate they were decided with.
        if (profile.Goal == TrainingGoal.Hypertrophy && !rulesBeforeRoles)
        {
            planned = planned.Select(WithWrittenRest).ToArray();
            withoutTechniques = withoutTechniques.Select(WithWrittenRest).ToArray();
        }
        var facts = ExerciseFacts.From(catalog);
        // Last of all, what was decided has to fit the maximum of the person as it will be told to them.
        // Dense programs promise their work within the estimate they plan with; what their time should be is still open (INC-062).
        if (!rulesBeforeRoles && !rulesBeforeWeeklyVolume && !profile.Dense)
            SessionTimeFit.Apply(profile, planned, withoutTechniques, phased.Select(session => session.Title).ToArray(), catalog, facts);
        var inWeek = new Dictionary<int, int>();
        var programIndex = phased.Select(session =>
        {
            var place = inWeek.GetValueOrDefault(session.WeekNumber);
            inWeek[session.WeekNumber] = place + 1;
            return place;
        }).ToArray();
        var generated = phased.Select((session, index) =>
        {
            var week = slot.StartWeek + session.WeekNumber - 1;
            var final = planned[index];
            // The engine estimated each session once, at the volume of the peak of the block; what is stored is closed with the one model,
            // week by week, on what is really prescribed (phases, protections and techniques included).
            var closed = SessionClosure.Close(PrescriptionJson.Serialize(final.Exercises, final.SupersetGroups, final.Supersets), SessionModel.Generated, facts);
            return new GeneratedSession(
                week, sequence ? null : PlanSchedule.DateFor(profile.StartDate, week, session.Day), sequence ? null : session.Day,
                session.Title, closed.Minutes, closed.Json, final.EstimatedDurationMinutes) { ProgramIndex = programIndex[index] };
        });
        var sessions = (sequence
                ? generated
                : generated.OrderBy(session => session.Date).ThenBy(session => session.Title, StringComparer.Ordinal))
            .ToArray();
        return new(sessions, [], result.Prescription.QualityReport, result.Prescription.EngineVersion, recorder);
    }

    private static TechniqueSession WithWrittenRest(TechniqueSession session) => session with
    {
        Exercises = session.Exercises.Select(e => e with { RestSeconds = TrainingProgramGenerator.WrittenHypertrophyRest(e.RestSeconds, e.Role) }).ToArray(),
        Supersets = session.Supersets.Select(s => s with
        {
            RestAfterRoundSeconds = TrainingProgramGenerator.WrittenHypertrophyRest(s.RestAfterRoundSeconds)
        }).ToArray()
    };

    /// <summary>The session with the supersets the engine decided, if any, lettered in session order.</summary>
    private static TechniqueSession Planned(TrainingSessionPrescription session)
    {
        var groups = new Dictionary<string, string>();
        var supersets = new List<TrainingSupersetPrescription>();
        foreach (var pair in session.SupersetPairs ?? [])
        {
            var group = ((char)('A' + supersets.Count)).ToString();
            groups[pair.FirstExerciseId] = groups[pair.SecondExerciseId] = group;
            var rounds = session.Exercises.Where(e => groups.GetValueOrDefault(e.ExerciseId) == group).Max(e => e.Sets);
            supersets.Add(new(group, rounds, pair.RestBetweenSeconds, pair.RestAfterRoundSeconds, TechniqueReasons.ShortOnTime));
        }
        return new(session.WeekNumber, session.Exercises, session.EstimatedDurationMinutes, groups, supersets);
    }
}

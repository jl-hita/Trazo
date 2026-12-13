using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>What is shown with a session still to be done: it never asks for more than the rest of the plan allows.</summary>
public sealed partial class TrainingPlanService
{
    /// <summary>The last time of each exercise, and what holds an increase or a load back in the sessions being shown.</summary>
    private sealed class SessionGuidance
    {
        public Dictionary<LastKey, LastPerformanceView> Last { get; } = [];
        /// <summary>Exercises not done for so long that a target written back then no longer applies.</summary>
        public HashSet<string> Stale { get; } = new(StringComparer.Ordinal);
        /// <summary>The heaviest load of the latest workout of each exercise, sets with pain included.</summary>
        public Dictionary<string, decimal> Lifted { get; } = new(StringComparer.Ordinal);
        /// <summary>A pain report on a whole session, or a pause or deload of the progression, holds every exercise.</summary>
        public bool AllHeld { get; set; }
        public IReadOnlySet<string> Held { get; set; } = new HashSet<string>();
        public HashSet<Guid> PlannedDeloadSessions { get; } = [];
        public HashSet<Guid> AdaptationDeloadSessions { get; } = [];
        /// <summary>Plans written by the user: their loads are shown as written.</summary>
        public HashSet<Guid> ManualPlans { get; } = [];
        public bool Premium { get; init; }
        public Protections Protections { get; set; } = null!;
        public LoadBook Loads { get; set; } = LoadBook.Empty;
        /// <summary>The active manual plan <see cref="Readings"/> belong to.</summary>
        public Guid? ReadPlan { get; set; }
        public Dictionary<RangeKey, LoadReading> Readings { get; set; } = [];
        /// <summary>
        /// Whether the view says what was done the last time. The week and the next session do; the block and a single session only
        /// need the guards on their targets.
        /// </summary>
        public bool ShowLast { get; set; } = true;
    }

    /// <summary>An exercise as a session asks for it.</summary>
    private readonly record struct LastKey(string ExerciseId, int Min, int Max, decimal? Rir)
    {
        public static LastKey Of(string exerciseId, TrainingExercisePrescription asked) =>
            new(exerciseId, asked.MinRepetitions, asked.MaxRepetitions, asked.TargetRepetitionsInReserve);
    }

    private async Task<SessionGuidance> GuidanceAsync(
        Guid userId, IReadOnlyList<PlannedSession> sessions, bool premium, CancellationToken ct)
    {
        var guidance = new SessionGuidance { Premium = premium };
        var protections = await ProtectionsAsync(userId, ct);
        guidance.Protections = protections;
        guidance.Held = protections.Held;
        guidance.AllHeld = protections.AllHeld;

        var blocks = sessions.Select(s => s.MesocycleId).Distinct().ToList();
        var deloadBlocks = (await db.TrainingMesocycles.AsNoTracking().Where(m => m.IsDeload && blocks.Contains(m.Id)).Select(m => m.Id).ToListAsync(ct)).ToHashSet();
        foreach (var session in sessions)
        {
            if (deloadBlocks.Contains(session.MesocycleId)) guidance.PlannedDeloadSessions.Add(session.Id);
            if (PrescriptionJson.IsAdaptationDeload(session.PrescriptionJson)) guidance.AdaptationDeloadSessions.Add(session.Id);
        }

        var planIds = sessions.Select(s => s.PlanId).Distinct().ToList();
        var manualPlans = await db.TrainingPlans.AsNoTracking()
            .Where(p => planIds.Contains(p.Id) && p.Origin == TrainingPlanOrigin.Manual).ToListAsync(ct);
        guidance.ManualPlans.UnionWith(manualPlans.Select(p => p.Id));

        await LoadLastPerformanceAsync(userId, sessions, premium, guidance, ct);
        // The reading of the user's own active plan: what a Premium card proposes, and what an accepted load is checked against.
        if (manualPlans.FirstOrDefault(p => p.Status == TrainingPlanStatus.Active) is { } active
            && (premium || sessions.Any(s => PrescriptionJson.Read(s.PrescriptionJson).Any(e => AcceptedLoad.Read(s.PrescriptionJson, e.ExerciseId) is not null))))
        {
            guidance.ReadPlan = active.Id;
            guidance.Readings = await LoadReadingsAsync(active, protections, ct);
        }
        return guidance;
    }

    /// <summary>
    /// One exercise of a session still to be done, as it is shown. The app starts from the target and, without one, from the
    /// proposal, so only one of the two is given and neither exceeds what the guards allow. The stored prescription is not changed.
    /// </summary>
    private (TrainingExercisePrescription Exercise, LastPerformanceView? Last, bool Held) Guard(
        PlannedSession session, TrainingExercisePrescription exercise, SessionGuidance guidance)
    {
        if (guidance.ManualPlans.Contains(session.PlanId)) exercise = AsAccepted(session.PrescriptionJson, exercise);
        var last = guidance.Last.GetValueOrDefault(LastKey.Of(exercise.ExerciseId, exercise));
        var held = guidance.AllHeld || guidance.Held.Contains(exercise.ExerciseId);
        var adaptationDeload = guidance.AdaptationDeloadSessions.Contains(session.Id);
        var noIncrease = held || adaptationDeload || guidance.PlannedDeloadSessions.Contains(session.Id);
        var heaviest = last?.Sets.Max(s => s.WeightKg);
        if (guidance.Lifted.TryGetValue(exercise.ExerciseId, out var lifted) && !(heaviest <= lifted)) heaviest = lifted;

        // A target written before a long break is not shown for a session still to be done.
        if (guidance.Stale.Contains(exercise.ExerciseId))
            exercise = exercise with { TargetLoadKg = null, LoadBasis = null };

        var reading = ReadingFor(session, exercise, guidance);
        // A load accepted from a recommendation is hidden, never deleted, while it is not safe to ask for it.
        if (exercise.TargetLoadKg is { } target && AcceptedLoad.Read(session.PrescriptionJson, exercise.ExerciseId) is { } accepted
            && Unsafe(exercise.ExerciseId, TrainingLoadModes.Parse(LoadModeOf(exercise.ExerciseId)), target, accepted, noIncrease,
                guidance.Protections, reading))
            exercise = exercise with { TargetLoadKg = null, LoadBasis = null };

        last = SameReading(session, last, guidance, reading, heaviest);

        // With assistance the number is the help: more is easier, so what may not be asked for is less of it than is known to be fine.
        var mode = TrainingLoadModes.Parse(LoadModeOf(exercise.ExerciseId));
        var limit = mode == TrainingLoadMode.Assisted ? guidance.Protections.SafeLoad(exercise.ExerciseId, mode) : heaviest;
        if (noIncrease && Harder(mode, last?.SuggestedLoadKg, limit))
            last = last! with { SuggestedLoadKg = limit, SuggestionBasis = "repeat", BasedOnSessions = null };
        if (noIncrease && last?.LoadGuidance == TrainingLoadGuidance.NextAvailable)
            last = last with { LoadGuidance = null };
        // A load already written above the last one is not asked for while it is held. A planned deload block keeps what it was
        // generated with, and a plan the user wrote keeps what they wrote.
        if ((held || adaptationDeload) && !guidance.ManualPlans.Contains(session.PlanId) && Harder(mode, exercise.TargetLoadKg, limit))
            exercise = exercise with { TargetLoadKg = null, LoadBasis = null };

        // A target of a generated plan that the progression has left behind is not shown beside the advice to change it (the
        // stored one is kept).
        if (last?.LoadGuidance is { } told && !guidance.ManualPlans.Contains(session.PlanId) && exercise.TargetLoadKg is { } written
            && (told == TrainingLoadGuidance.LowerAvailable ? !(written < heaviest) : written <= heaviest))
            exercise = exercise with { TargetLoadKg = null, LoadBasis = null };

        if (exercise.TargetLoadKg is not null && last is not null)
            last = last with { SuggestedLoadKg = null, SuggestionBasis = null, BasedOnSessions = null, LoadGuidance = null };
        if (last is not null && Withholds(session, guidance)) last = Withheld(last);
        if (last is not null) last = last with { LoadQuestion = QuestionFor(exercise.ExerciseId, mode, last, guidance) };
        return (exercise, last, noIncrease);
    }

    /// <summary>
    /// The next weight is asked for only where the direction is given without a number, and only when the last workout says without
    /// doubt which load it is asked from (its working load is also its heaviest) and it was not already answered.
    /// </summary>
    private static LoadQuestionView? QuestionFor(string exerciseId, TrainingLoadMode mode, LastPerformanceView last, SessionGuidance guidance)
    {
        if (last.LoadGuidance is null || mode == TrainingLoadMode.Bodyweight) return null;
        var from = TrainingExerciseProgressionEngine.MainLoad(last.Sets.Select(s =>
            new TrainingExecutedSet("working", s.WeightKg, s.Repetitions, s.Rir, true)));
        if (from is not > 0 || from != last.Sets.Max(s => s.WeightKg)) return null;
        // With assistance less help is the progression: a smaller number.
        var heavier = last.LoadGuidance == TrainingLoadGuidance.NextAvailable && mode != TrainingLoadMode.Assisted;
        return guidance.Loads.Answered(exerciseId, from.Value, heavier) ? null : LoadAnswers.Question(from.Value, heavier);
    }

    /// <summary>
    /// What goes with an exercise of a session already done. A generated plan keeps it as it was; in a plan the user wrote it follows
    /// the same rule as a pending one, so a done session is not a way round it.
    /// </summary>
    private (TrainingExercisePrescription Exercise, LastPerformanceView? Last, bool Held) Done(
        PlannedSession session, TrainingExercisePrescription exercise, SessionGuidance? guidance)
    {
        var last = guidance?.Last.GetValueOrDefault(LastKey.Of(exercise.ExerciseId, exercise));
        if (guidance is null || last is null || !guidance.ManualPlans.Contains(session.PlanId)) return (exercise, last, false);
        var heaviest = last.Sets.Max(s => s.WeightKg);
        last = SameReading(session, last, guidance, ReadingFor(session, exercise, guidance), heaviest)!;
        return (exercise, Withholds(session, guidance) ? Withheld(last) : last, false);
    }

    /// <summary>
    /// A plan the user wrote has no loads of its own: the only target it may ask for is one they accepted. Anything else was written
    /// by the engine before it stopped changing these plans, and was never accepted: it is not shown (nor deleted).
    /// </summary>
    private static TrainingExercisePrescription AsAccepted(string prescriptionJson, TrainingExercisePrescription exercise) =>
        exercise.TargetLoadKg is null || AcceptedLoad.Read(prescriptionJson, exercise.ExerciseId) is not null
            ? exercise
            : exercise with { TargetLoadKg = null, LoadBasis = null };

    private static bool Withholds(PlannedSession session, SessionGuidance guidance) =>
        !guidance.Premium && guidance.ManualPlans.Contains(session.PlanId);

    /// <summary>
    /// In a plan the user wrote, any proposal for the next session (repeating the load too) is Premium: only what was done is given.
    /// "recalibrate" stays after a long break, so that no app puts an old load in the fields.
    /// </summary>
    private static LastPerformanceView Withheld(LastPerformanceView last) => last with
    {
        SuggestedLoadKg = null, BasedOnSessions = null, AdviceWithheld = true, LoadGuidance = null,
        SuggestionBasis = last.SuggestionBasis is RecalibrateBasis or SwapContinuity.ReferenceBasis ? last.SuggestionBasis : null
    };

    private static LoadReading? ReadingFor(PlannedSession session, TrainingExercisePrescription exercise, SessionGuidance guidance) =>
        guidance.ReadPlan == session.PlanId
            ? guidance.Readings.GetValueOrDefault(new RangeKey(exercise.ExerciseId, exercise.MinRepetitions, exercise.MaxRepetitions))
            : null;

    /// <summary>In a plan the user wrote a card reads the same progression as the recommendations, and proposes no change itself.</summary>
    private static LastPerformanceView? SameReading(
        PlannedSession session, LastPerformanceView? last, SessionGuidance guidance, LoadReading? reading, decimal? heaviest) =>
        last is not null && guidance.Premium && guidance.ManualPlans.Contains(session.PlanId) && last.SuggestionBasis != RecalibrateBasis
            ? FromReading(last, reading, heaviest)
            : last;

    private static LastPerformanceView FromReading(LastPerformanceView last, LoadReading? reading, decimal? heaviest)
    {
        // Without a reading in this plan (history of an earlier one) only repeating is said: no second calculation of progression.
        if (reading is null)
            return last.SuggestionBasis is "increase" or "estimate" or "lower" or "decrease" || last.LoadGuidance is not null
                ? last with { SuggestedLoadKg = heaviest, SuggestionBasis = "repeat", BasedOnSessions = null, LoadGuidance = null }
                : last;
        // A change of load is only ever offered by its recommendation, to be accepted or not. What the card carries is what the app
        // puts in the fields, so it is never the proposal: only the load already used, never harder than what is safe now.
        // Without a number there is nothing to accept: the direction is all the recommendation can say.
        return last with
        {
            SuggestedLoadKg = reading.RepeatKg, SuggestionBasis = reading.RepeatKg is null ? null : "repeat", BasedOnSessions = null,
            LoadGuidance = reading.Guidance
        };
    }

    /// <summary>
    /// Whether an accepted load may not be asked for now: something holds increases, pain was told since with nothing clean after it,
    /// the health data that would tell are missing, or what was done since calls for less.
    /// </summary>
    private static bool Unsafe(
        string exerciseId, TrainingLoadMode mode, decimal target, AcceptedLoadMark accepted, bool noIncrease, Protections protections,
        LoadReading? reading)
    {
        var safe = protections.SafeLoad(exerciseId, mode);
        var exceeds = safe is null || Harder(mode, target, safe);
        if (exceeds && (noIncrease || protections.HealthUnknown(exerciseId) || protections.PainSince(exerciseId, accepted.At))) return true;
        if (reading is null || reading.SourceLoggedAt <= accepted.At) return false;
        // Something easier is called for: less weight or, with assistance, more help than the value accepted gives.
        return mode == TrainingLoadMode.Assisted
            ? target <= reading.HelpFoundTooLittle
            : reading.Action == nameof(TrainingExerciseProgressionAction.ReduceLoad)
                && (reading.Guidance == TrainingLoadGuidance.LowerAvailable || reading.NextKg < target);
    }

    private async Task<SessionView> PendingViewAsync(PlannedSession session, Guid userId, CancellationToken ct)
    {
        var guidance = await GuidanceAsync(userId, [session], await subscriptions.HasPremiumAsync(userId, ct), ct);
        guidance.ShowLast = false;
        return ToSessionView(session, null, guidance);
    }
}

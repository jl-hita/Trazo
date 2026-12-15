using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>One set the user logged, reduced to what the engine needs.</summary>
public sealed record SetRecord(decimal? WeightKg, int? Repetitions, decimal? Rir, bool Completed, string? SkippedReason, bool Pain);

/// <summary>One exercise in one logged session, with the prescription it was done against.</summary>
public sealed record ExerciseExposureRecord(
    DateTimeOffset At,
    string ExerciseId,
    int PlannedSets,
    int MinRepetitions,
    int MaxRepetitions,
    decimal? TargetRir,
    TrainingProgressionRule Rule,
    bool ProgressionEligible,
    IReadOnlyList<SetRecord> Sets,
    WorkoutOutcome Outcome,
    string Recovery,
    int? OriginalPlannedSets = null,
    /// <summary>The block (mesocycle) the session belongs to; null when unknown.</summary>
    Guid? Block = null,
    /// <summary>What the weight of a set means for this exercise.</summary>
    TrainingLoadMode LoadMode = TrainingLoadMode.External,
    /// <summary>The user answered that the exercise gave a strong discomfort: no automatic increase follows from it.</summary>
    bool StrongDiscomfort = false,
    /// <summary>Done with a pain since confirmed as gone: no signal any more, and no basis for an increase either.</summary>
    bool ClosedPain = false,
    /// <summary>The loads that can really be put on it (see <see cref="LoadAvailability"/>); null when not known.</summary>
    LoadAvailability? Availability = null);

public sealed record SessionRecord(
    DateTimeOffset At, WorkoutOutcome Outcome, string Reason, string Recovery, bool Pain, decimal? Rpe, decimal? CompletionRatio);


public sealed record AdaptationInput(
    IReadOnlyList<ExerciseExposureRecord> ExerciseHistory,
    IReadOnlyList<SessionRecord> SessionHistory,
    IReadOnlyCollection<string> ExercisesInLoggedSession,
    IReadOnlyList<TrainingAutoAdaptationRecord> RecentlyApplied,
    DateTimeOffset Now,
    /// <summary><see cref="IncreaseGuard.HeldExercises"/> of the same workouts: also holds what was marked outside a session's sets.</summary>
    IReadOnlySet<string>? Held = null,
    /// <summary>Pain about a whole session the person has not confirmed as gone, however long ago it was reported.</summary>
    bool OpenSessionPain = false);

/// <summary>The engine's reading of one exercise after a session. <see cref="NextLoadKg"/> is what the next session should show.</summary>
public sealed record ExerciseAdvice(
    string ExerciseId, string Action, string Explanation, decimal? NextLoadKg, IReadOnlyList<int>? SuggestedRepetitions,
    /// <summary>
    /// Set when the load should change but no available one is known (see <see cref="TrainingLoadGuidance"/>). With
    /// <see cref="TrainingLoadGuidance.NextAvailable"/>, <see cref="NextLoadKg"/> is only the load last used, as a reference.
    /// </summary>
    string? LoadGuidance = null);

/// <summary>A change the engine decided to make by itself to the upcoming sessions.</summary>
public sealed record AutoAction(TrainingAutoAdaptationKind Kind, IReadOnlyList<string> ExerciseIds, string Explanation);

public sealed record AdaptationOutcome(
    IReadOnlyList<ExerciseAdvice> Exercises,
    string SessionAction,
    string SessionExplanation,
    IReadOnlyList<AutoAction> Actions,
    IReadOnlyList<string> Notes,
    bool PainReviewPending = false,
    IReadOnlyCollection<string>? PainExerciseIds = null,
    /// <summary>The progression is paused for every exercise (a hold of these days, or pain not yet reviewed).</summary>
    bool ProgressionHeld = false)
{
    /// <summary>Exercises whose recent exposures carry a pain signal; empty when none.</summary>
    public IReadOnlyCollection<string> PainExercises => PainExerciseIds ?? [];

    /// <summary>
    /// True when no automatic INCREASE (load, repetitions or sets) may be applied to <paramref name="exerciseId"/>:
    /// either a pain report is pending review for the whole plan (general pain) or the exercise itself carries pain or a
    /// strong discomfort.
    /// </summary>
    public bool BlocksIncreaseFor(string exerciseId) =>
        PainReviewPending || PainExercises.Contains(exerciseId, StringComparer.Ordinal);
}

/// <summary>
/// Reads what the user logged and decides what changes in the upcoming sessions. Pure: it wires the engine's pieces
/// (<see cref="TrainingExerciseProgressionEngine"/>, <see cref="TrainingAdaptationPolicy"/>,
/// <see cref="TrainingExerciseVolumeAdapter"/>, <see cref="TrainingAutoAdaptationPolicy"/>) together and persists nothing.
/// Safety signals (pain) are never turned into automatic changes: they pause progression and are reported.
/// </summary>
public static class AdaptationPlanner
{
    public const int ProgressionHoldDays = 7;

    public static AdaptationOutcome Evaluate(AdaptationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var notes = new List<string>();
        var recent = input.RecentlyApplied.ToList();

        // Session-level reading (recovery, effort, completion, pain). A session left out for the agenda and one from before a long
        // break say nothing about how the person is coping now (SessionEvidence).
        var sessionDecision = TrainingAdaptationPolicy.Evaluate(SessionEvidence.Readable(input.SessionHistory).TakeLast(5).Select(ToFeedback).ToArray());

        // Exercise-level volume reading, only for the exercises of the session just logged.
        var volume = TrainingExerciseVolumeAdapter.Evaluate(
                input.ExerciseHistory.Where(e => input.ExercisesInLoggedSession.Contains(e.ExerciseId, StringComparer.Ordinal))
                    .GroupBy(e => e.ExerciseId, StringComparer.Ordinal)
                    .SelectMany(group => VolumeExposures(SessionEvidence.Practised(group.OrderBy(e => e.At).ToArray())))
                    .OrderBy(e => e.ExerciseId, StringComparer.Ordinal)
                    .ToArray())
            .ToDictionary(r => r.ExerciseId, StringComparer.Ordinal);

        foreach (var recommendation in volume.Values.Where(r =>
                     r.Action is TrainingExerciseVolumeAction.PauseAndReview or TrainingExerciseVolumeAction.ReviewWithoutReduction))
            notes.Add($"{recommendation.ExerciseId}: {recommendation.Explanation}");

        var actions = new List<AutoAction>();
        var holdNow = false;

        // Pain precedence. Pain is a safety signal, never a performance signal. While a pain report is pending review
        // (general pain declared in the recent session window), nothing may increase automatically: not loads, not
        // repetitions, not sets. Pain on a specific exercise (any of its last three exposures) blocks that exercise.
        // An open hold counts as a report that is still pending, however long ago it was made.
        if (input.OpenSessionPain && sessionDecision.Action != TrainingAdaptationAction.PauseAffectedExerciseAndReview)
            sessionDecision = TrainingAdaptationPolicy.Evaluate([new TrainingSessionFeedback(
                TrainingSessionOutcome.Completed, PainSignal: TrainingPainSignal.NewOrWorsening)]);
        var painPending = sessionDecision.Action == TrainingAdaptationAction.PauseAffectedExerciseAndReview;
        var painExercises = input.ExerciseHistory
            .GroupBy(e => e.ExerciseId, StringComparer.Ordinal)
            .Where(group => group.OrderBy(e => e.At).TakeLast(IncreaseGuard.ExerciseWindow).Any(e => HasPain(e) || e.StrongDiscomfort))
            .Select(group => group.Key)
            .Union(input.Held ?? new HashSet<string>(), StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();

        void TryDecide(string proposalAction, IReadOnlyList<string> targets, string explanation)
        {
            var decision = TrainingAutoAdaptationPolicy.Decide(proposalAction, targets, input.Now, recent);
            if (!decision.ShouldApply)
            {
                if (decision.SkipReason is not null) notes.Add(decision.SkipReason);
                return;
            }
            actions.Add(new AutoAction(decision.Kind, decision.ExerciseIds, explanation));
            recent.Add(new TrainingAutoAdaptationRecord(decision.Kind, input.Now));
            if (decision.Kind == TrainingAutoAdaptationKind.HoldProgression) holdNow = true;
        }

        var reduceTargets = volume.Values.Where(r => r.Action == TrainingExerciseVolumeAction.ProposeReduceOneSet)
            .Select(r => r.ExerciseId).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var restoreTargets = volume.Values.Where(r => r.Action == TrainingExerciseVolumeAction.ProposeRestoreOneSet)
            .Select(r => r.ExerciseId).OrderBy(id => id, StringComparer.Ordinal).ToArray();

        // A deload absorbs every other change, so it is decided first.
        switch (sessionDecision.Action)
        {
            case TrainingAdaptationAction.ProposeDeload:
                TryDecide("propose_deload", [], "Descarga conservadora de las próximas sesiones: mitad de series y 2 repeticiones más en reserva.");
                break;
            case TrainingAdaptationAction.ReviewAndReduceTrainingStress:
                TryDecide("review_and_reduce_training_stress", reduceTargets,
                    reduceTargets.Length > 0
                        ? "Una serie menos en los ejercicios con fatiga repetida, en las próximas sesiones."
                        : "Una repetición más en reserva (RIR +1) en las próximas sesiones por recuperación insuficiente repetida.");
                break;
            case TrainingAdaptationAction.HoldProgressionAndReview:
                TryDecide("hold_progression_and_review", [], "Se pausa la progresión de carga durante una semana.");
                break;
            case TrainingAdaptationAction.PauseAffectedExerciseAndReview:
                notes.Add(sessionDecision.Explanation);
                break;
        }

        if (reduceTargets.Length > 0 && actions.All(a => a.Kind != TrainingAutoAdaptationKind.ReduceSets))
            TryDecide("review_and_reduce_training_stress", reduceTargets, "Una serie menos en los ejercicios con fatiga repetida, en las próximas sesiones.");
        if (restoreTargets.Length > 0)
        {
            // Restoring a set is a volume increase: it must not coexist with a pain report in the affected scope.
            var allowedRestores = painPending ? Array.Empty<string>() : restoreTargets.Where(id => !painExercises.Contains(id, StringComparer.Ordinal)).ToArray();
            if (allowedRestores.Length > 0)
                TryDecide("restore_volume", allowedRestores, "Se recupera una serie reducida antes, sin superar la dosis original.");
            else
                notes.Add("No se recupera ninguna serie porque hay dolor sin resolver.");
        }

        // Exercise-level progression.
        var holdActive = holdNow || painPending || input.RecentlyApplied.Any(a => a.Kind == TrainingAutoAdaptationKind.HoldProgression
            && input.Now - a.AppliedAt < TimeSpan.FromDays(ProgressionHoldDays));
        var advice = new List<ExerciseAdvice>();
        foreach (var exerciseId in input.ExercisesInLoggedSession.OrderBy(id => id, StringComparer.Ordinal))
        {
            var history = input.ExerciseHistory.Where(e => string.Equals(e.ExerciseId, exerciseId, StringComparison.Ordinal))
                .OrderBy(e => e.At).ToArray();
            if (history.Length == 0) continue;
            // Nothing noted of it this time (no set done, none skipped with a reason): it was not done, so there is nothing to say.
            if (!history[^1].Sets.Any(s => s.Completed || s.Pain || !string.IsNullOrEmpty(s.SkippedReason))) continue;
            advice.Add(AdviseExercise(history, holdActive || input.Held?.Contains(exerciseId) == true, painPending));
        }

        return new AdaptationOutcome(advice, sessionDecision.Action.ToString(), sessionDecision.Explanation, actions, notes, painPending, painExercises, holdActive);
    }

    /// <summary>
    /// The progression of one exercise from its history (oldest first, ending in the exposure that decides it), with the pauses the
    /// caller read: the same reading <see cref="Evaluate"/> makes of each exercise.
    /// </summary>
    public static ExerciseAdvice Advise(IReadOnlyList<ExerciseExposureRecord> history, bool holdActive, bool painPending)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (history.Count == 0) throw new ArgumentException("The history is empty.", nameof(history));
        return AdviseExercise(history, holdActive, painPending);
    }

    /// <summary>
    /// The load change the progression decides from the history of one exercise (oldest first, ending in the exposure that decides it),
    /// as <see cref="Evaluate"/> decides it without a pause; null when the load stays. The caller answers for pauses and for pain
    /// reported elsewhere.
    /// </summary>
    public static ExerciseAdvice? LoadChange(IReadOnlyList<ExerciseExposureRecord> history)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (history.Count == 0) return null;
        var advice = AdviseExercise(history, holdActive: false, painPending: false);
        return advice.LoadGuidance is null && advice.NextLoadKg is > 0 && advice.Action is nameof(TrainingExerciseProgressionAction.IncreaseLoad)
            or nameof(TrainingExerciseProgressionAction.ReduceLoad) ? advice : null;
    }

    /// <summary>
    /// The pauses of the progression the sessions of a plan call for (a hold or a deload), read from the history alone, oldest first.
    /// A plan the engine does not write has no row that records them, so the pause is derived from the same session reading
    /// <see cref="Evaluate"/> makes (each session read with the five before it). It persists nothing and claims no change was applied.
    /// </summary>
    public static IReadOnlyList<TrainingAutoAdaptationRecord> ReadPauses(IReadOnlyList<SessionRecord> history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var pauses = new List<TrainingAutoAdaptationRecord>();
        for (var i = 0; i < history.Count; i++)
        {
            var action = TrainingAdaptationPolicy.Evaluate(SessionEvidence.Readable(history.Take(i + 1).ToList()).TakeLast(5).Select(ToFeedback).ToArray()).Action;
            var kind = action switch
            {
                TrainingAdaptationAction.HoldProgressionAndReview => TrainingAutoAdaptationKind.HoldProgression,
                TrainingAdaptationAction.ProposeDeload => TrainingAutoAdaptationKind.Deload,
                _ => TrainingAutoAdaptationKind.None
            };
            if (kind != TrainingAutoAdaptationKind.None) pauses.Add(new TrainingAutoAdaptationRecord(kind, history[i].At));
        }
        return pauses;
    }

    public const string ClosedPainExplanation =
        "La última vez hubo dolor y ya lo has confirmado como resuelto: esa sesión no cuenta para subir la carga. Registra antes una sesión normal.";

    /// <summary>
    /// The advice for one repetition range: read up to the latest time that range was really done. Null when it never was. What shows a
    /// proposal for a range and what offers it as a recommendation both ask here.
    /// </summary>
    public static ExerciseAdvice? AdviseRange(
        IReadOnlyList<ExerciseExposureRecord> history, int minRepetitions, int maxRepetitions, bool holdActive, bool painPending)
    {
        ArgumentNullException.ThrowIfNull(history);
        for (var i = history.Count - 1; i >= 0; i--)
            if (history[i].MinRepetitions == minRepetitions && history[i].MaxRepetitions == maxRepetitions && history[i].Sets.Any(s => s.Completed))
                return AdviseExercise(history.Take(i + 1).ToArray(), holdActive, painPending);
        return null;
    }

    private static ExerciseAdvice AdviseExercise(IReadOnlyList<ExerciseExposureRecord> history, bool holdActive, bool painPending)
    {
        // Exposures from before a long break are not evidence of what the user can do now, and a session that was left out is no exposure:
        // it neither confirms nor interrupts the run of sessions the progression waits for.
        history = SessionEvidence.Practised(history);
        var latest = history[^1];
        var lastLoad = WorkingLoad(latest);
        // The only source of a step: loads known to be available. Without them there is no number to go to.
        var available = latest.Availability ?? LoadAvailability.Unknown;
        // With assistance a heavier number is less work: its levels are read in Available instead.
        decimal? step = lastLoad is { } used && latest.LoadMode != TrainingLoadMode.Assisted ? available.NextAbove(used) - used : null;
        var prescription = new TrainingExerciseProgressionPrescription(
            latest.ExerciseId, latest.PlannedSets, latest.MinRepetitions, latest.MaxRepetitions, latest.TargetRir,
            latest.Rule, step, LoadMode: latest.LoadMode);
        // An exercise can come twice a week with different repetition ranges (a heavy day and a volume day): each range
        // progresses on its own exposures. Pain is read on all of them, whatever the range.
        var exposures = history.Where(e => e.MinRepetitions == latest.MinRepetitions && e.MaxRepetitions == latest.MaxRepetitions)
            .TakeLast(3).Select(ToExposure).ToArray();
        if (history.TakeLast(3).Any(HasPain)) exposures[^1] = exposures[^1] with { PainReported = true };

        var raw = Available(TrainingExerciseProgressionEngine.Evaluate(prescription, exposures), available, lastLoad, latest.LoadMode,
            () => TrainingExerciseProgressionEngine.Evaluate(prescription with { SmallestLoadIncrementKg = null }, exposures));
        var result = TrainingProgressionHold.Apply(raw, holdActive || history.TakeLast(IncreaseGuard.ExerciseWindow).Any(e => e.StrongDiscomfort));
        // Say WHY the increase was withheld: a pain report is a different reason from a routine progression pause.
        if (painPending && !ReferenceEquals(result, raw) && result.Action == TrainingExerciseProgressionAction.HoldAndReview)
            result = result with
            {
                Explanation = "No se incrementa la carga ni las repeticiones porque se ha declarado dolor. La progresión automática queda en pausa hasta que confirmes que ya no duele."
            };
        // Say why, instead of the engine's general words for a session that does not count (those speak of a deload).
        if (latest.ClosedPain && result.Action == TrainingExerciseProgressionAction.HoldAndReview && !history.TakeLast(3).Any(HasPain))
            result = result with { Explanation = ClosedPainExplanation };
        // The load of a session done with pain is not carried on as a target either.
        var painNow = HasPain(latest) || latest.ClosedPain;
        var earlier = history.Count > 1 ? WorkingLoad(history[^2]) : null;
        if (!painNow && lastLoad is { } now && earlier is { } before && history[^2].MinRepetitions == latest.MinRepetitions
            && LoadJump.IsUnconfirmed(now, before))
            return new ExerciseAdvice(latest.ExerciseId, nameof(TrainingExerciseProgressionAction.HoldAndReview),
                "La carga anotada es mucho mayor que la anterior: no se usa como referencia hasta que la repitas. Si fue un error, corrígela.",
                before, null);

        var guidance = result.SuggestedLoadKg is not null ? null : GuidanceOf(result.Action, latest.LoadMode);
        // The next session shows the suggested load; otherwise the load that was actually used, unless pain was reported. A load
        // that was too heavy is not carried on.
        decimal? next = guidance == TrainingLoadGuidance.LowerAvailable ? null : result.SuggestedLoadKg ?? (painNow ? null : lastLoad);
        // A bodyweight exercise has no load to carry over, and an added load of zero is no target.
        if (latest.LoadMode == TrainingLoadMode.Bodyweight || next is <= 0) next = null;
        return new ExerciseAdvice(latest.ExerciseId, result.Action.ToString(), result.Explanation, next, result.SuggestedRepetitionsBySet, guidance);
    }

    private static string? GuidanceOf(TrainingExerciseProgressionAction action, TrainingLoadMode mode) => (action, mode) switch
    {
        (TrainingExerciseProgressionAction.IncreaseLoad, _) => TrainingLoadGuidance.NextAvailable,
        // With assistance, taking help away is the progression.
        (TrainingExerciseProgressionAction.ReduceLoad, TrainingLoadMode.Assisted) => TrainingLoadGuidance.NextAvailable,
        (TrainingExerciseProgressionAction.ReduceLoad, _) => TrainingLoadGuidance.LowerAvailable,
        _ => null
    };

    /// <summary>A number the engine estimated is moved to a load that exists; one that cannot be is not given.</summary>
    private static TrainingExerciseProgressionRecommendation Available(
        TrainingExerciseProgressionRecommendation raw, LoadAvailability available, decimal? lastLoad, TrainingLoadMode mode,
        Func<TrainingExerciseProgressionRecommendation> withoutStep)
    {
        if (mode == TrainingLoadMode.BodyweightLoadable && lastLoad is null or 0
            && raw.Action == TrainingExerciseProgressionAction.IncreaseLoad)
            return raw with { SuggestedLoadKg = available.Smallest };
        if (lastLoad is not { } used || !available.Covers(used)) return raw;
        if (mode == TrainingLoadMode.Assisted)
        {
            if (raw.Action != TrainingExerciseProgressionAction.ReduceLoad) return raw;
            return available.NextBelow(used) is { } less
                ? raw with { SuggestedLoadKg = less }
                : raw with
                {
                    Action = TrainingExerciseProgressionAction.AdvanceVariation,
                    Explanation = "Dos exposiciones consecutivas cumplen el rango y el RIR. Pasa a una variante más difícil o a un ejercicio con carga."
                };
        }
        var real = raw.Action switch
        {
            TrainingExerciseProgressionAction.ReduceLoad =>
                raw.SuggestedLoadKg is { } down && available.AtOrBelow(down) is { } under && under < used ? under : available.NextBelow(used),
            TrainingExerciseProgressionAction.IncreaseLoad when raw.SuggestedLoadKg is { } up =>
                available.AtOrBelow(up) is { } over && over > used ? over : available.NextAbove(used),
            _ => raw.SuggestedLoadKg
        };
        if (real == raw.SuggestedLoadKg) return raw;
        // The step known is the one the other way (only the next heavier load was answered): what was worked out from it is not a
        // weight they have, and neither is it named in the text.
        if (real is null && raw.SuggestedLoadKg is not null) return withoutStep();
        // The text names the load that was moved: it names the one that exists instead.
        var explanation = raw.SuggestedLoadKg is { } named && real is { } there
            ? raw.Explanation.Replace($" {named:0.##} kg en la próxima", $" {there:0.##} kg en la próxima", StringComparison.Ordinal)
            : raw.Explanation;
        return raw with { SuggestedLoadKg = real, Explanation = explanation };
    }

    /// <summary>A set-level pain signal: the pain flag or a set skipped because of pain.</summary>
    private static bool HasPain(ExerciseExposureRecord e) =>
        e.Sets.Any(s => s.Pain || string.Equals(s.SkippedReason, "pain", StringComparison.OrdinalIgnoreCase));

    /// <summary>The load of most completed sets of the exposure, the reference the engine progresses from.</summary>
    internal static decimal? WorkingLoad(ExerciseExposureRecord exposure) =>
        TrainingExerciseProgressionEngine.MainLoad(exposure.Sets.Select(ToExecuted));

    private static TrainingExecutedSet ToExecuted(SetRecord s) =>
        new("working", s.WeightKg, s.Repetitions, s.Rir, s.Completed, s.SkippedReason);

    private static TrainingExerciseExposure ToExposure(ExerciseExposureRecord e) =>
        new(e.Sets.Select(ToExecuted).ToArray(),
            // Whether THIS exercise was finished is read from its sets: a session left partial elsewhere says nothing about it.
            SessionCompleted: e.Outcome != WorkoutOutcome.NotCompleted,
            RecoveryInsufficient: string.Equals(e.Recovery, "Insufficient", StringComparison.OrdinalIgnoreCase),
            PainReported: HasPain(e),
            ProgressionEligible: e.ProgressionEligible,
            HistoricalPrescription: new TrainingExerciseProgressionPrescriptionSnapshot(e.PlannedSets, e.MinRepetitions, e.MaxRepetitions, e.TargetRir),
            SkippedSetReason: e.Sets.Select(s => s.SkippedReason).FirstOrDefault(r => !string.IsNullOrEmpty(r)));

    /// <summary>The three latest exposures of one exercise (oldest first), each read against what came before it.</summary>
    private static IEnumerable<TrainingExerciseVolumeExposure> VolumeExposures(IReadOnlyList<ExerciseExposureRecord> history)
    {
        for (var i = Math.Max(0, history.Count - 3); i < history.Count; i++)
        {
            var current = history[i];
            var earlier = history.Take(i).ToArray();
            yield return ToVolumeExposure(current) with
            {
                PerformanceFell = PerformanceFell(current, earlier),
                RecoveryInsufficient = string.Equals(current.Recovery, "Insufficient", StringComparison.OrdinalIgnoreCase),
                ReducedThisBlock = current.Block is not null &&
                    history.Take(i + 1).Any(e => e.Block == current.Block && e.OriginalPlannedSets > e.PlannedSets)
            };
        }
    }

    /// <summary>
    /// True when, with the same load and repetition range as one of the three latest comparable times, a set gave at least one
    /// repetition less, counting the reserve written. Adding the reserve takes out the planned changes of effort from week to week
    /// and the habit of writing it too low or too high. Only as many first sets as both times have are compared: a block adds sets,
    /// and the later ones give less on their own.
    /// </summary>
    private static bool PerformanceFell(ExerciseExposureRecord current, IReadOnlyList<ExerciseExposureRecord> earlier)
    {
        if (WorkingLoad(current) is not { } load) return false;
        var now = RepetitionsPossible(current, load);
        return earlier.Where(e => e.MinRepetitions == current.MinRepetitions && e.MaxRepetitions == current.MaxRepetitions
                                  && WorkingLoad(e) == load)
            .TakeLast(3).Any(e =>
            {
                var then = RepetitionsPossible(e, load);
                var count = Math.Min(then.Length, now.Length);
                return count > 0 && then.Take(count).Average() - now.Take(count).Average() >= 1m;
            });
    }

    /// <summary>The same reading for the exposure of one exercise at one instant, against everything done before it.</summary>
    public static bool PerformanceFellAt(IEnumerable<ExerciseExposureRecord> history, string exerciseId, DateTimeOffset at)
    {
        var own = history.Where(e => string.Equals(e.ExerciseId, exerciseId, StringComparison.Ordinal)).OrderBy(e => e.At).ToArray();
        var current = own.LastOrDefault(e => e.At == at);
        return current is not null && PerformanceFell(current, own.Where(e => e.At < at).ToArray());
    }

    /// <summary>Repetitions plus reserve of each set done with <paramref name="load"/>, in order.</summary>
    private static decimal[] RepetitionsPossible(ExerciseExposureRecord e, decimal load) =>
        e.Sets.Where(s => s.Completed && s.WeightKg == load && s.Repetitions is not null && s.Rir is not null)
            .Select(s => s.Repetitions!.Value + s.Rir!.Value).ToArray();

    private static TrainingExerciseVolumeExposure ToVolumeExposure(ExerciseExposureRecord e)
    {
        var completed = e.Sets.Where(s => s.Completed).ToArray();
        var rirs = completed.Where(s => s.Rir is not null).Select(s => s.Rir!.Value).ToArray();
        return new TrainingExerciseVolumeExposure(
            e.ExerciseId, e.PlannedSets, completed.Length,
            e.Sets.Select(s => s.SkippedReason).FirstOrDefault(r => !string.IsNullOrEmpty(r)),
            SessionCompleted: e.Outcome == WorkoutOutcome.Completed,
            PainReported: HasPain(e),
            TargetRir: e.TargetRir,
            ActualAverageRir: completed.Length > 0 && rirs.Length == completed.Length ? rirs.Average() : null,
            OriginalPlannedSets: e.OriginalPlannedSets);
    }

    private static TrainingSessionFeedback ToFeedback(SessionRecord s) => new(
        Outcome: s.Outcome switch
        {
            WorkoutOutcome.Completed => TrainingSessionOutcome.Completed,
            WorkoutOutcome.Partial => TrainingSessionOutcome.Partial,
            _ => TrainingSessionOutcome.NotCompleted
        },
        NonCompletionReason: Enum.TryParse<TrainingNonCompletionReason>(s.Reason, true, out var reason) ? reason : TrainingNonCompletionReason.None,
        Recovery: Enum.TryParse<TrainingRecoveryRating>(s.Recovery, true, out var recovery) ? recovery : TrainingRecoveryRating.Unknown,
        PainSignal: s.Pain ? TrainingPainSignal.NewOrWorsening : TrainingPainSignal.None,
        SessionRpe: s.Rpe,
        // Sets left undone for a reason of the agenda (time, equipment, motivation) are no sign of stress.
        SetCompletionRatio: SessionEvidence.ShortfallSaysNothing(s.Reason) ? null : s.CompletionRatio);
}

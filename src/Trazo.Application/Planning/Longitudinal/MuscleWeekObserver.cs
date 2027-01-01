using System.Text.Json;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>What the observer needs; the service loads it, the observer never touches the database.</summary>
public sealed record ObserverInput(
    Guid UserId,
    Guid PlanId,
    IReadOnlyList<PlannedSession> Sessions,
    /// <summary>Every workout of the user (any plan), with its sets: the previous exposure of an exercise may be from an earlier plan.</summary>
    IReadOnlyList<WorkoutLog> Logs,
    IReadOnlyDictionary<Guid, (int Sequence, bool IsDeload)> Mesocycles,
    IReadOnlyCollection<int> Periods,
    DateTimeOffset Now,
    /// <summary>Sequences of the preparation blocks (a deliberate low volume, so nothing is learned from them). Null when the plan has none.</summary>
    IReadOnlySet<int>? PreparationSequences = null,
    /// <summary>Effective secondary muscles of the catalog, for sessions stored before prescriptions carried them.</summary>
    IReadOnlyDictionary<string, IReadOnlyList<string>>? StoredStimulus = null,
    /// <summary>Exercises whose logged weight is help received, not a load: no performance is read from them.</summary>
    IReadOnlySet<string>? AssistedExercises = null);

/// <summary>
/// Turns the workouts of a plan into one observation per muscle and period (<see cref="MuscleWeekObservation"/>). Pure and deterministic.
///
/// Data quality policy (what each kind of workout is allowed to teach):
/// - complete workout with its performance logged: full evidence;
/// - incomplete workout: the sets really done count, the rest is not invented (a period with under 60 % of the prescribed sets is partial);
/// - workout without feedback: evidence of performance only; a missing answer is never read as a bad one;
/// - workout with pain: excluded from learning and reported (it can only make the next decision more conservative);
/// - workout registered long after it happened: excluded (its date, and so its order, is not reliable);
/// - first workout after a long absence: excluded from performance and fatigue (a re-entry says nothing about the dose);
/// - duplicated registration of the same planned session: only the first one counts;
/// - assisted exercise: the logged weight is help received, not a load, so its sets count but no performance is read from it;
/// - substituted exercise: the stimulus goes to the muscles of the exercise really done, and performance is only ever compared
///   with earlier exposures of the SAME exercise, so a new exercise starts a new history.
/// </summary>
public static class MuscleWeekObserver
{
    public static IReadOnlyList<MuscleWeekObservation> Build(ObserverInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        // One workout per planned session (the first one registered), in the order they happened.
        var logs = input.Logs.GroupBy(l => l.PlannedSessionId).Select(g => g.OrderBy(l => l.LoggedAt).First())
            .OrderBy(l => l.PerformedAt).ThenBy(l => l.LoggedAt).ToList();
        var flags = new Dictionary<Guid, LogFlags>();
        var returns = ReturnSessions.Of(logs.Where(l => l.Sets.Any(x => x.Completed)).Select(l => (l.Id, l.PerformedAt)));
        for (var i = 0; i < logs.Count; i++)
        {
            var log = logs[i];
            flags[log.Id] = new LogFlags(
                Pain: log.PainReported || log.Sets.Any(IsPain),
                Late: (log.LoggedAt - log.PerformedAt).TotalDays > LongitudinalPolicy.LateRegistrationDays,
                Returning: returns.Contains(log.Id) || i > 0 && (log.PerformedAt - logs[i - 1].PerformedAt).TotalDays > LongitudinalPolicy.AbsenceDays);
        }

        // The repetition range each planned session asked of each exercise, where the session is one of this plan.
        var ranges = new Dictionary<(Guid Session, string Exercise), (int Min, int Max)>();
        foreach (var session in input.Sessions)
            foreach (var e in PrescriptionJson.Read(session.PrescriptionJson))
                ranges[(session.Id, e.ExerciseId.ToLowerInvariant())] = (e.MinRepetitions, e.MaxRepetitions);

        // Earlier exposures per exercise, only from workouts that can serve as a reference. An exposure is compared with the latest one
        // done for the same repetition range: moving from heavy sets to long ones changes the estimate without anybody being weaker.
        var history = new Dictionary<string, List<(DateTimeOffset At, Indicator Value, (int Min, int Max)? Range)>>(StringComparer.OrdinalIgnoreCase);
        var previousOf = new Dictionary<(Guid Log, string Exercise), (DateTimeOffset At, Indicator Value)>();
        foreach (var log in logs)
        {
            var f = flags[log.Id];
            foreach (var group in log.Sets.GroupBy(s => s.ExerciseId, StringComparer.OrdinalIgnoreCase))
            {
                var indicator = input.AssistedExercises?.Contains(group.Key) == true ? null : IndicatorOf(group);
                if (indicator is null || f.Pain || f.Late) continue;
                (int Min, int Max)? range = ranges.TryGetValue((log.PlannedSessionId, group.Key.ToLowerInvariant()), out var asked) ? asked : null;
                if (history.TryGetValue(group.Key, out var earlier))
                {
                    var found = earlier.FindLastIndex(e => e.Range is null || range is null || e.Range == range);
                    if (found >= 0) previousOf[(log.Id, group.Key.ToLowerInvariant())] = (earlier[found].At, earlier[found].Value);
                }
                if (!history.ContainsKey(group.Key)) history[group.Key] = [];
                history[group.Key].Add((log.PerformedAt, indicator, range));
            }
        }

        var logBySession = logs.ToDictionary(l => l.PlannedSessionId);
        var rows = new List<MuscleWeekObservation>();
        foreach (var period in input.Periods.Distinct().OrderBy(p => p))
        {
            var sessions = input.Sessions.Where(s => s.WeekNumber == period).OrderBy(s => s.SequenceIndex).ToList();
            if (sessions.Count == 0) continue;
            var block = input.Mesocycles.TryGetValue(sessions[0].MesocycleId, out var found) ? found : (Sequence: 0, IsDeload: false);
            var acc = new Dictionary<string, Acc>(StringComparer.Ordinal);
            var processed = DateTimeOffset.MinValue;

            foreach (var session in sessions)
            {
                var prescription = PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(session.PrescriptionJson, input.StoredStimulus));
                var muscles = new Dictionary<string, IReadOnlyDictionary<string, decimal>>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in prescription)
                    muscles.TryAdd(e.ExerciseId, e.Contributions().ToDictionary(p => p.Key.ToString(), p => p.Value, StringComparer.Ordinal));
                var prescribedBySessionMuscle = new Dictionary<string, decimal>(StringComparer.Ordinal);
                foreach (var exercise in prescription)
                    foreach (var (muscle, contribution) in muscles[exercise.ExerciseId])
                    {
                        prescribedBySessionMuscle[muscle] = prescribedBySessionMuscle.GetValueOrDefault(muscle) + exercise.Sets * contribution;
                        Get(acc, muscle).Prescribed += exercise.Sets * contribution;
                    }
                var meaningful = prescribedBySessionMuscle.Where(p => p.Value >= LongitudinalPolicy.MeaningfulSets).Select(p => p.Key).ToList();
                foreach (var muscle in meaningful) Get(acc, muscle).SessionsPlanned++;

                if (!logBySession.TryGetValue(session.Id, out var log)) continue;
                if (log.LoggedAt > processed) processed = log.LoggedAt;
                var f = flags[log.Id];
                if (f.Late) { foreach (var m in meaningful) Get(acc, m).Late++; continue; }
                if (f.Pain) { foreach (var m in meaningful) Get(acc, m).Pain++; continue; }
                if (f.Returning) { foreach (var m in meaningful) Get(acc, m).Returning = true; continue; }

                var feedback = Feedback(log.ExerciseFeedbackJson);
                var muscleAnswers = MuscleAnswers.Read(log.MuscleFeedbackJson);
                var perMuscle = new Dictionary<string, SessionAcc>(StringComparer.Ordinal);
                foreach (var exercise in prescription)
                {
                    var sets = log.Sets.Where(s => string.Equals(s.ExerciseId, exercise.ExerciseId, StringComparison.OrdinalIgnoreCase)).ToList();
                    var done = sets.Where(s => s.Completed && !IsPain(s)).ToList();
                    var main = done.Main().ToList();
                    var skippedForFatigue = sets.Main().Any(s => !s.Completed && string.Equals(s.SkippedReason, "fatigue", StringComparison.OrdinalIgnoreCase));
                    feedback.TryGetValue(exercise.ExerciseId, out var answer);
                    var change = previousOf.TryGetValue((log.Id, exercise.ExerciseId.ToLowerInvariant()), out var previous)
                        ? Change(IndicatorOf(sets), previous, log.PerformedAt) : null;
                    var primary = exercise.PrimaryMuscleGroups.Select(m => m.ToString()).ToHashSet(StringComparer.Ordinal);
                    foreach (var (muscle, contribution) in muscles[exercise.ExerciseId])
                    {
                        if (!perMuscle.TryGetValue(muscle, out var s)) perMuscle[muscle] = s = new SessionAcc();
                        s.Sets += LoggedSets.EffectiveCount(done) * contribution;
                        // How the sets went belongs, like performance, to the muscles the exercise trains directly.
                        if (primary.Contains(muscle))
                        {
                            s.Main += main.Count;
                            s.Below += main.Count(x => x.Repetitions is { } r && r < exercise.MinRepetitions);
                        }
                        if (skippedForFatigue) s.Fatigue++;
                        if (done.Count > 0)
                        {
                            if (string.Equals(answer.PreFatigue, "loaded", StringComparison.OrdinalIgnoreCase)) s.Fatigue++;
                            if (answer.Stimulus is not null) s.Answers++;
                            if (string.Equals(answer.Stimulus, "low", StringComparison.OrdinalIgnoreCase)) s.LowStimulus++;
                            if (string.Equals(answer.Discomfort, "mild", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(answer.Discomfort, "strong", StringComparison.OrdinalIgnoreCase)) s.Discomfort++;
                            // Performance is a signal of the lift it was measured on: only the muscles the exercise trains as PRIMARY receive it.
                            // A synergist is exposed to the work (and to its fatigue) but never inherits the performance of someone else's lift.
                            if (change is { } c && primary.Contains(muscle) && main.Count > 0) { s.PerformanceSum += c * main.Count; s.PerformanceWeight += main.Count; s.Samples++; }
                        }
                    }
                }

                // The answers about the muscle itself count once per session, whatever the number of exercises that train it.
                foreach (var (muscle, s) in perMuscle)
                {
                    if (s.Sets <= 0 || !muscleAnswers.TryGetValue(muscle, out var answer)) continue;
                    if (string.Equals(answer.Recovery, "notRecovered", StringComparison.OrdinalIgnoreCase)) s.Fatigue++;
                    if (answer.Workload is not null) s.Answers++;
                    if (string.Equals(answer.Workload, "low", StringComparison.OrdinalIgnoreCase)) s.LowStimulus++;
                }

                foreach (var muscle in meaningful)
                {
                    var a = Get(acc, muscle);
                    perMuscle.TryGetValue(muscle, out var s);
                    s ??= new SessionAcc();
                    a.Performed += s.Sets;
                    a.Fatigue += s.Fatigue;
                    if (string.Equals(log.Recovery, "Insufficient", StringComparison.OrdinalIgnoreCase)) a.Fatigue++;
                    if (log.SessionRpe is { } rpe && rpe >= LongitudinalPolicy.HighSessionRpe) a.Fatigue++;
                    if (log.Outcome != WorkoutOutcome.Completed && string.Equals(log.NonCompletionReason, "Fatigue", StringComparison.OrdinalIgnoreCase)) a.Fatigue++;
                    if (s.Sets >= LongitudinalPolicy.MeaningfulSets)
                    {
                        a.Exposures++;
                        a.SessionsDone++;
                        a.Completed += s.Main;
                        a.Below += s.Below;
                        a.Answers += s.Answers;
                        a.LowStimulus += s.LowStimulus;
                        a.Discomfort += s.Discomfort;
                        a.PerformanceSum += s.PerformanceSum;
                        a.PerformanceWeight += s.PerformanceWeight;
                        a.Samples += s.Samples;
                    }
                }
            }

            foreach (var (muscle, a) in acc.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (a.Prescribed < LongitudinalPolicy.MeaningfulSets) continue;
                string quality;
                string? reason = null;
                if (block.IsDeload) { quality = "excluded"; reason = "deload"; }
                else if (input.PreparationSequences?.Contains(block.Sequence) == true) { quality = "excluded"; reason = "preparation"; }
                else if (a.Exposures == 0)
                {
                    quality = "excluded";
                    reason = a.Pain > 0 ? "pain" : a.Returning ? "return_from_absence" : a.Late > 0 ? "date_unreliable" : "no_valid_exposure";
                }
                else if (a.Performed / a.Prescribed < LongitudinalPolicy.PartialCompletionRatio) { quality = "partial"; reason = "low_completion"; }
                else quality = "valid";

                rows.Add(new MuscleWeekObservation
                {
                    Id = Guid.NewGuid(), UserId = input.UserId, PlanId = input.PlanId, Period = period,
                    MesocycleSequence = block.Sequence, IsDeload = block.IsDeload, Muscle = muscle, Quality = quality, Reason = reason,
                    PrescribedSets = a.Prescribed, PerformedSets = a.Performed, SessionsPlanned = a.SessionsPlanned,
                    SessionsDone = a.SessionsDone, Exposures = a.Exposures, CompletedSets = a.Completed, BelowRangeSets = a.Below,
                    PerformanceChangePercent = a.PerformanceWeight > 0 ? Math.Round(a.PerformanceSum / a.PerformanceWeight, 2) : null,
                    PerformanceSamples = a.Samples, FatigueSignals = a.Fatigue, FeedbackAnswers = a.Answers,
                    LowStimulusAnswers = a.LowStimulus, DiscomfortAnswers = a.Discomfort, PainSessions = a.Pain,
                    ReturnFromAbsence = a.Returning, ProcessedThrough = processed, UpdatedAt = input.Now
                });
            }
        }
        return rows;
    }

    private static bool IsPain(WorkoutSetLog set) =>
        set.PainReported || string.Equals(set.SkippedReason, "pain", StringComparison.OrdinalIgnoreCase);

    private static Acc Get(Dictionary<string, Acc> acc, string muscle)
    {
        if (!acc.TryGetValue(muscle, out var a)) acc[muscle] = a = new Acc();
        return a;
    }

    /// <summary>
    /// A simple, transparent indicator of how much the user lifted: the best completed set as load x (1 + repetitions / 30) (the Epley form),
    /// or the best repetitions when no load is logged. When the reserve was written down in every set, the repetitions that were left count
    /// as done (repetitions plus reserve): two sessions with the same load and repetitions but another reserve are not the same performance.
    /// It is only ever compared with the same exercise, in the same unit, and it is a signal of performance, not a measure of muscle growth.
    /// </summary>
    private static Indicator? IndicatorOf(IEnumerable<WorkoutSetLog> sets)
    {
        var done = sets.Main().Where(s => s.Completed && !IsPain(s) && s.Repetitions is > 0).ToList();
        if (done.Count == 0) return null;
        var weighted = done.Where(s => s.WeightKg is > 0).ToList();
        if (weighted.Count > 0)
        {
            var reserve = weighted.All(s => s.Rir is >= 0);
            return new Indicator(weighted.Max(s => s.WeightKg!.Value * (1m + s.Repetitions!.Value / 30m)), true,
                reserve ? weighted.Max(s => s.WeightKg!.Value * (1m + (s.Repetitions!.Value + s.Rir!.Value) / 30m)) : null);
        }
        return new Indicator(done.Max(s => s.Repetitions!.Value), false,
            done.All(s => s.Rir is >= 0) ? done.Max(s => s.Repetitions!.Value + s.Rir!.Value) : null);
    }

    /// <summary>
    /// The change between two exposures, as a percentage. With the reserve known at both times it is read with it; if either lacks it, with the
    /// repetitions alone, as before: a number is never made up for the missing reserve.
    /// </summary>
    private static decimal? Change(Indicator? current, (DateTimeOffset At, Indicator Value) previous, DateTimeOffset at)
    {
        if (current is null || current.Weighted != previous.Value.Weighted) return null;
        if ((at - previous.At).TotalDays > LongitudinalPolicy.ComparableGapDays) return null;
        var withReserve = current.WithReserve is not null && previous.Value.WithReserve is not null;
        var now = withReserve ? current.WithReserve!.Value : current.Value;
        var before = withReserve ? previous.Value.WithReserve!.Value : previous.Value.Value;
        return before <= 0m ? null : (now - before) / before * 100m;
    }

    private static Dictionary<string, (string? Stimulus, string? Discomfort, string? PreFatigue)> Feedback(string? json)
    {
        var result = new Dictionary<string, (string?, string?, string?)>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var id = Text(item, "exerciseId");
                if (!string.IsNullOrWhiteSpace(id)) result[id] = (Text(item, "stimulus"), Text(item, "discomfort"), Text(item, "preFatigue"));
            }
        }
        catch (JsonException) { /* Unreadable feedback is missing feedback, never a negative answer. */ }
        return result;
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private sealed record LogFlags(bool Pain, bool Late, bool Returning);
    private sealed record Indicator(decimal Value, bool Weighted, decimal? WithReserve);

    private sealed class SessionAcc
    {
        public decimal Sets;
        public int Main, Below, Fatigue, Answers, LowStimulus, Discomfort, Samples;
        public decimal PerformanceSum, PerformanceWeight;
    }

    private sealed class Acc
    {
        public int SessionsPlanned, SessionsDone, Exposures, Completed, Below, Fatigue, Answers, LowStimulus, Discomfort, Samples, Pain, Late;
        public decimal Prescribed, Performed;
        public bool Returning;
        public decimal PerformanceSum, PerformanceWeight;
    }
}

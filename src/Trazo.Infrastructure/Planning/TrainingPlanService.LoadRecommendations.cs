using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.Localization;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// The load recommendations of a plan the user wrote (docs/load-recommendations.md): the progression's own reading, offered for the next
/// pending session and written only when the user accepts it. Nothing is stored to offer one: it is read again when it is answered.
/// </summary>
public sealed partial class TrainingPlanService
{
    public const string AcceptedLoadKind = "user_accepted_load";
    public const string DismissedLoadKind = "user_dismissed_load";
    private const int RecommendationSchemaVersion = 3;
    private const decimal MaximumLoadKg = 1000m;
    private const string Increase = "increase";
    private const string Decrease = "decrease";

    private const string HeldText = "No se propone subir la carga mientras haya una pausa o una señal de dolor sin resolver.";
    private const string HealthUnknownText = "No se propone subir la carga: sin tus datos de salud no se puede saber si hubo dolor.";
    private const string OutdatedMessage = "Esta recomendación ha cambiado desde que la viste. No se ha modificado nada.";
    private const string AcceptedExplanation = "El usuario aceptó una recomendación de carga.";
    private const string DismissedExplanation = "El usuario dejó para más adelante una recomendación de carga.";
    private const string ManualOnlyMessage = "Las recomendaciones que se aceptan son de los planes que has creado tú.";

    private readonly record struct RangeKey(string ExerciseId, int Min, int Max);

    /// <summary>
    /// Whether <paramref name="load"/> asks for more than <paramref name="than"/>. In an assisted exercise the number is the help, so
    /// less of it is harder. Unknown values are never harder.
    /// </summary>
    private static bool Harder(TrainingLoadMode mode, decimal? load, decimal? than) =>
        mode == TrainingLoadMode.Assisted ? load < than : load > than;

    /// <summary>The progression's reading of one exercise and repetition range, as the next session that asks for it would take it.</summary>
    private sealed record LoadReading(
        PlannedSession Session, TrainingExercisePrescription Asked, TrainingLoadMode Mode, string Action, string Explanation, decimal? NextKg,
        IReadOnlyList<int>? Repetitions, decimal? LastUsedKg, decimal? SafeKg, bool IncreaseBlocked, string? Change, string Key,
        Guid SourceLogId, DateTimeOffset SourceAt, DateTimeOffset SourceLoggedAt, DateOnly SourceDate, bool Decided,
        decimal? HelpFoundTooLittle = null, string? Guidance = null)
    {
        public bool Offered => Change is not null && !Decided;
        public decimal? LimitKg => IncreaseBlocked ? SafeKg : null;
        /// <summary>The load really used the latest time, never harder than the limit while something holds progression back.</summary>
        public decimal? RepeatKg => IncreaseBlocked && Harder(Mode, LastUsedKg, SafeKg) ? SafeKg : LastUsedKg;
        public string Id => Hash($"{Key}|{Session.Id:N}|{Session.Version}|{Invariant(Asked.TargetLoadKg)}");
    }

    // ---------------------------------------------------------------- what holds an increase back

    private sealed record Protections(
        List<WorkoutLog> Logs, PainState Pain, IReadOnlySet<string> Held, bool AllHeld, DateTimeOffset? HealthConsentAt)
    {
        private static bool Painful(WorkoutLog log, string exercise) =>
            log.PainReported || PainState.PainfulExercises(log).Contains(exercise) || IncreaseGuard.ToldStrong(log.ExerciseFeedbackJson).Contains(exercise);

        /// <summary>The hardest weight of the exercise in a workout: the heaviest, or the least help.</summary>
        private static decimal? Hardest(WorkoutLog log, string exercise, TrainingLoadMode mode)
        {
            var done = log.Sets.Where(s => s.Completed && s.WeightKg is > 0 && string.Equals(s.ExerciseId, exercise, StringComparison.OrdinalIgnoreCase));
            return mode == TrainingLoadMode.Assisted ? done.Min(s => s.WeightKg) : done.Max(s => s.WeightKg);
        }

        /// <summary>
        /// The hardest value known to be fine: what was done the latest time, and never harder than in the latest time done
        /// without pain or a strong discomfort. Null when it was never done with a weight.
        /// </summary>
        public decimal? SafeLoad(string exercise, TrainingLoadMode mode)
        {
            var done = Logs.Where(l => Hardest(l, exercise, mode) is not null).ToList(); // newest first
            if (done.Count == 0) return null;
            var latest = Hardest(done[0], exercise, mode)!.Value;
            return done.FirstOrDefault(l => !Painful(l, exercise)) is { } clean && Harder(mode, latest, Hardest(clean, exercise, mode))
                ? Hardest(clean, exercise, mode)
                : latest;
        }

        /// <summary>Pain or a strong discomfort told after <paramref name="since"/> with no clean time of the exercise after it.</summary>
        public bool PainSince(string exercise, DateTimeOffset since)
        {
            foreach (var log in Logs)
            {
                if (log.LoggedAt <= since) continue;
                if (Painful(log, exercise)) return true;
                if (Hardest(log, exercise, TrainingLoadMode.External) is not null) return false;
            }
            return false;
        }

        /// <summary>
        /// Without the consent a pain cannot be told, and what was registered before it was given says nothing about pain either:
        /// neither may be read as "no pain".
        /// </summary>
        public bool HealthUnknown(string exercise) =>
            HealthConsentAt is not { } given
            || Logs.Where(l => l.Sets.Any(s => string.Equals(s.ExerciseId, exercise, StringComparison.OrdinalIgnoreCase)))
                .Take(IncreaseGuard.ExerciseWindow).Any(l => l.LoggedAt < given);
    }

    private async Task<Protections> ProtectionsAsync(Guid userId, CancellationToken ct)
    {
        await EnsureLoadModesAsync(ct);
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.UserId == userId)
            .OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt).Take(LoadReferenceLogs).ToListAsync(ct);
        var pain = await PainStateAsync(userId, ct);
        var hold = TrainingAutoAdaptationPolicy.DescribeKind(TrainingAutoAdaptationKind.HoldProgression);
        var deload = TrainingAutoAdaptationPolicy.DescribeKind(TrainingAutoAdaptationKind.Deload);
        var since = clock.GetUtcNow().AddDays(-AdaptationPlanner.ProgressionHoldDays);
        // Compared in memory: SQLite cannot filter by a DateTimeOffset, and these rows are few.
        var paused = (await db.PlanAdaptations.AsNoTracking()
                .Where(a => (a.Kind == hold || a.Kind == deload) && db.TrainingPlans.Any(p => p.Id == a.PlanId && p.UserId == userId))
                .Select(a => new { a.EvidenceAt, a.AppliedAt }).ToListAsync(ct))
            .Any(a => (a.EvidenceAt ?? a.AppliedAt) > since)
            // A plan the user wrote has no row for it: the same pause is read from its workouts.
            || (await ManualPlanPausesAsync(userId, logs, pain, ct)).Any(at => at > since);
        var consent = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.HealthConsentAt).FirstOrDefaultAsync(ct);
        return new(logs, pain, IncreaseGuard.HeldExercises(logs, pain), paused || IncreaseGuard.SessionPain(logs, pain), consent);
    }

    // ---------------------------------------------------------------- the reading

    /// <summary>
    /// One reading for each exercise and repetition range of the sessions still ahead. Everything that shows a load of a manual plan
    /// takes it from here, so no two screens say different things.
    /// </summary>
    private async Task<Dictionary<RangeKey, LoadReading>> LoadReadingsAsync(TrainingPlan plan, Protections protections, CancellationToken ct)
    {
        var result = new Dictionary<RangeKey, LoadReading>();
        var latest = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.PlanId == plan.Id)
            .OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt).FirstOrDefaultAsync(ct);
        if (latest is null) return result;
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id).OrderBy(s => s.SequenceIndex).ToListAsync(ct);
        var headSession = sessions.FirstOrDefault(s => s.Id == latest.PlannedSessionId);
        if (headSession is null) return result;
        var evidence = await ReadEvidenceAsync(plan, latest, headSession, ct, sessions, protections.Pain);
        var outcome = Evaluate(evidence, []);
        var planHeld = IncreaseGuard.HeldExercises(evidence.Logs.AsEnumerable().Reverse(), evidence.Pain);
        var dismissed = (await db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId == plan.Id && a.Kind == DismissedLoadKind).ToListAsync(ct))
            .Select(a => (string?)Recommendation(a.ChangesJson)?["key"]).ToHashSet(StringComparer.Ordinal);
        var deloadBlocks = evidence.Mesocycles.Values.Where(m => m.IsDeload).Select(m => m.Id).ToHashSet();

        var resolvedUpTo = sessions.Where(s => s.Status != PlannedSessionStatus.Planned).Select(s => (int?)s.SequenceIndex).Max() ?? 0;
        var now = clock.GetUtcNow();
        foreach (var session in sessions.Where(s => s.Status == PlannedSessionStatus.Planned && s.SequenceIndex > resolvedUpTo))
            foreach (var asked in PrescriptionJson.Read(session.PrescriptionJson).Select(e => AsAccepted(session.PrescriptionJson, e)))
            {
                var key = new RangeKey(asked.ExerciseId, asked.MinRepetitions, asked.MaxRepetitions);
                if (result.ContainsKey(key)) continue; // the next session that asks it is the first one met
                var history = evidence.Exposures.Where(e => string.Equals(e.ExerciseId, asked.ExerciseId, StringComparison.Ordinal))
                    .OrderBy(e => e.At).ToList();
                var deciding = history.FindLastIndex(e => e.MinRepetitions == asked.MinRepetitions && e.MaxRepetitions == asked.MaxRepetitions
                                                          && e.Sets.Any(s => s.Completed));
                if (deciding < 0) continue;
                history = history.Take(deciding + 1).ToList();
                var exposure = history[^1];
                // Too long ago to say what to lift now.
                if (exposure.LoadMode == TrainingLoadMode.Bodyweight || StaleHistory.IsStale(exposure.At, now)) continue;
                var source = evidence.Logs.Last(l => l.PerformedAt == exposure.At && l.Sets.Any(s => s.ExerciseId == asked.ExerciseId));

                var advice = AdaptationPlanner.Advise(
                    history, outcome.ProgressionHeld || planHeld.Contains(asked.ExerciseId), outcome.PainReviewPending);
                var lastUsed = TrainingExerciseProgressionEngine.MainLoad(exposure.Sets.Select(s =>
                    new TrainingExecutedSet("working", s.WeightKg, s.Repetitions, s.Rir, s.Completed, s.SkippedReason)));
                var mode = exposure.LoadMode;
                var safe = protections.SafeLoad(asked.ExerciseId, mode);
                var healthUnknown = protections.HealthUnknown(asked.ExerciseId);
                var blocked = healthUnknown || protections.AllHeld || protections.Held.Contains(asked.ExerciseId)
                              || deloadBlocks.Contains(session.MesocycleId) || PrescriptionJson.IsAdaptationDeload(session.PrescriptionJson);
                var action = advice.Action;
                var explanation = advice.Explanation;
                var next = advice.NextLoadKg;
                var repetitions = advice.SuggestedRepetitions;
                var guide = advice.LoadGuidance;
                // Progressing is adding weight or, with assistance, taking help away.
                var progresses = action == (mode == TrainingLoadMode.Assisted
                    ? nameof(TrainingExerciseProgressionAction.ReduceLoad)
                    : nameof(TrainingExerciseProgressionAction.IncreaseLoad));
                if (blocked && (progresses || Harder(mode, next, safe)))
                {
                    if (progresses)
                    {
                        action = nameof(TrainingExerciseProgressionAction.HoldAndReview);
                        explanation = healthUnknown ? HealthUnknownText : HeldText;
                        next = lastUsed;
                        repetitions = null;
                        guide = null;
                    }
                    if (Harder(mode, next, safe)) next = safe;
                }

                // A change is one against what the session asks for or, with nothing written in it, against the load last used.
                var current = asked.TargetLoadKg ?? lastUsed;
                // A load that is not known to be available is not offered.
                if (guide is not null) next = null;
                var change = next is not > 0 ? null
                    : action == nameof(TrainingExerciseProgressionAction.IncreaseLoad) && !(next <= current) ? Increase
                    : action == nameof(TrainingExerciseProgressionAction.ReduceLoad) && !(next >= current) ? Decrease
                    : null;
                var basis = Hash($"{plan.Id:N}|{asked.ExerciseId}|{asked.MinRepetitions}|{asked.MaxRepetitions}|{source.Id:N}|{change}|{Invariant(next)}");
                var decided = dismissed.Contains(basis) || AcceptedLoad.Read(session.PrescriptionJson, asked.ExerciseId)?.Key == basis;
                result[key] = new(session, asked, mode, action, explanation, next, repetitions, lastUsed, safe, blocked, change, basis,
                    source.Id, exposure.At, source.LoggedAt, source.PerformedOn, decided,
                    mode == TrainingLoadMode.Assisted ? HelpFoundTooLittle(history, asked) : null, guide);
            }
        return result;
    }

    /// <summary>
    /// With assistance the progression never proposes more help, so what says it is needed is read apart: the help the repetition range
    /// was missed with time after time (the same rule that takes weight off a load that is moved), or the help of the time before when
    /// the latest one needed more. Null when neither happened.
    /// </summary>
    private static decimal? HelpFoundTooLittle(IReadOnlyList<ExerciseExposureRecord> history, TrainingExercisePrescription asked)
    {
        var done = history.Where(e => e.MinRepetitions == asked.MinRepetitions && e.MaxRepetitions == asked.MaxRepetitions
                                      && e.Sets.Any(s => s.Completed && s.WeightKg is > 0)).ToList();
        if (done.Count == 0) return null;
        static decimal? Help(ExerciseExposureRecord e) => TrainingExerciseProgressionEngine.MainLoad(e.Sets.Select(s =>
            new TrainingExecutedSet("working", s.WeightKg, s.Repetitions, s.Rir, s.Completed, s.SkippedReason)));
        var missed = AdaptationPlanner.Advise(
            history.Select(e => e with { LoadMode = TrainingLoadMode.External }).ToList(), holdActive: false, painPending: false)
            .Action == nameof(TrainingExerciseProgressionAction.ReduceLoad);
        if (missed) return Help(done[^1]);
        return done.Count > 1 && Help(done[^1]) > Help(done[^2]) ? Help(done[^2]) : null;
    }

    public async Task<LoadRecommendationsView?> GetLoadRecommendationsAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        if (plan.Origin != TrainingPlanOrigin.Manual) return new([]);
        if (!await subscriptions.HasPremiumAsync(userId, ct)) return new([], Locked: true);
        var readings = await LoadReadingsAsync(plan, await ProtectionsAsync(userId, ct), ct);
        return new(readings.Values.Where(r => r.Offered)
            .OrderBy(r => r.Session.SequenceIndex).ThenBy(r => r.Asked.Order)
            .Select(r => new LoadRecommendationView(
                r.Id, r.Session.Id, TitleOf(r.Session.Title), r.Session.Date, r.Asked.ExerciseId,
                NameOf(r.Asked.ExerciseId, r.Asked.ExerciseNameSnapshot), LoadModeOf(r.Asked.ExerciseId), r.Asked.MinRepetitions,
                r.Asked.MaxRepetitions, r.Asked.TargetRepetitionsInReserve, r.Asked.TargetLoadKg, r.LastUsedKg, r.NextKg!.Value,
                r.Change!, Tn(r.Explanation) ?? r.Explanation, r.SourceDate, r.LimitKg, DumbbellCountOf(r.Asked.ExerciseId)))
            .ToList());
    }

    // ---------------------------------------------------------------- accept and dismiss

    public Task<PlanResult<LoadAcceptedView>> AcceptLoadRecommendationAsync(
        Guid userId, string recommendationId, Guid clientRequestId, Guid sessionId, string exerciseId, decimal loadKg, CancellationToken ct) =>
        UserWriteLock.RunAsync(db, userId,
            () => AcceptUnderLockAsync(userId, recommendationId, clientRequestId, sessionId, exerciseId, loadKg, ct), ct);

    private async Task<PlanResult<LoadAcceptedView>> AcceptUnderLockAsync(
        Guid userId, string recommendationId, Guid clientRequestId, Guid sessionId, string exerciseId, decimal loadKg, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        // A retry of a request that already succeeded is answered before anything else is looked at: whatever changed since, it was done.
        var done = await db.PlanAdaptations.AsNoTracking().FirstOrDefaultAsync(a => a.Id == clientRequestId, ct);
        if (done is not null) return await ReplayAcceptedAsync(userId, done, recommendationId, sessionId, exerciseId, loadKg, ct);

        var context = await AnswerContextAsync(userId, recommendationId, sessionId, exerciseId, ct);
        if (context.Failure is { } failure) return PlanResult<LoadAcceptedView>.Fail(failure, context.Message!);
        var (plan, reading) = (context.Plan!, context.Reading!);

        if (loadKg <= 0 || loadKg > MaximumLoadKg || decimal.Round(loadKg, 2) != loadKg)
            return InvalidLoad("La carga debe estar entre 0 y 1000 kg, con dos decimales como máximo.");
        if (reading.IncreaseBlocked && (reading.SafeKg is null || Harder(reading.Mode, loadKg, reading.SafeKg)))
            return InvalidLoad("Ahora no se puede pedir más que la última vez sin molestias.");
        if (loadKg == reading.Asked.TargetLoadKg)
            return InvalidLoad("Esa ya es la carga de tu plan.");

        var session = await db.PlannedSessions.FirstAsync(s => s.Id == reading.Session.Id, ct);
        var now = clock.GetUtcNow();
        var before = session.PrescriptionJson;
        // Only the load is written: sets, repetitions, reserve, rest and approach sets stay as the user wrote them.
        var after = AcceptedLoad.Write(before, new AcceptedLoadMark(reading.Asked.ExerciseId, loadKg, now, reading.Key));
        if (after is null) return PlanResult<LoadAcceptedView>.Fail(PlanFailure.RecommendationOutdated, OutdatedMessage);
        session.PrescriptionJson = after;
        session.UpdatedAt = now;

        var row = Traced(new PlanAdaptation
        {
            // The request's own identifier: the primary key itself refuses a second write of the same request.
            Id = clientRequestId, PlanId = plan.Id, Kind = AcceptedLoadKind, ExerciseIds = [reading.Asked.ExerciseId],
            SessionsChanged = 1, AppliedAt = now, Explanation = AcceptedExplanation
        }, PrescriptionSources.User, [Modified(session, before, after)]);
        row.ChangesJson = WithRecommendation(row.ChangesJson!, new JsonObject
        {
            ["id"] = recommendationId, ["key"] = reading.Key, ["sessionId"] = session.Id.ToString(), ["action"] = reading.Change,
            ["proposedKg"] = reading.NextKg, ["acceptedKg"] = loadKg, ["previousKg"] = reading.Asked.TargetLoadKg,
            ["lastUsedKg"] = reading.LastUsedKg, ["sourceWorkoutLogId"] = reading.SourceLogId.ToString(),
            ["engineVersion"] = TrainingProgramGenerator.EngineVersion
        });
        row.SchemaVersion = RecommendationSchemaVersion;
        db.PlanAdaptations.Add(row);
        if (!await SaveUnlessConflictAsync(ct))
            return PlanResult<LoadAcceptedView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<LoadAcceptedView>.Ok(new(await PendingViewAsync(session, userId, ct), reading.Asked.TargetLoadKg, loadKg, 1));

        static PlanResult<LoadAcceptedView> InvalidLoad(string message) => PlanResult<LoadAcceptedView>.Fail(
            PlanFailure.InvalidRequest, message, new Dictionary<string, string[]> { ["loadKg"] = [message] });
    }

    private async Task<PlanResult<LoadAcceptedView>> ReplayAcceptedAsync(
        Guid userId, PlanAdaptation done, string recommendationId, Guid sessionId, string exerciseId, decimal loadKg, CancellationToken ct)
    {
        var mine = done.Kind == AcceptedLoadKind
                   && await db.TrainingPlans.AsNoTracking().AnyAsync(p => p.Id == done.PlanId && p.UserId == userId, ct);
        var stored = mine ? Recommendation(done.ChangesJson) : null;
        if (stored is null || (string?)stored["id"] != recommendationId || (string?)stored["sessionId"] != sessionId.ToString()
            || !done.ExerciseIds.Contains(exerciseId, StringComparer.OrdinalIgnoreCase) || (decimal?)stored["acceptedKg"] != loadKg)
            return PlanResult<LoadAcceptedView>.Fail(PlanFailure.RequestIdReused, "Ese identificador de petición ya se usó para otra operación.");
        var session = await GetSessionAsync(userId, sessionId, ct);
        return session.Succeeded
            ? PlanResult<LoadAcceptedView>.Ok(new(session.Value!, (decimal?)stored["previousKg"], loadKg, done.SessionsChanged, Replayed: true))
            // The session was later rewritten by the user's own edit: what was asked was done, and that edit stays.
            : PlanResult<LoadAcceptedView>.Fail(PlanFailure.RecommendationOutdated, OutdatedMessage);
    }

    public Task<PlanResult<bool>> DismissLoadRecommendationAsync(
        Guid userId, string recommendationId, Guid sessionId, string exerciseId, CancellationToken ct) =>
        UserWriteLock.RunAsync(db, userId, () => DismissUnderLockAsync(userId, recommendationId, sessionId, exerciseId, ct), ct);

    private async Task<PlanResult<bool>> DismissUnderLockAsync(
        Guid userId, string recommendationId, Guid sessionId, string exerciseId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var repeated = (await db.PlanAdaptations.AsNoTracking()
                .Where(a => a.Kind == DismissedLoadKind && db.TrainingPlans.Any(p => p.Id == a.PlanId && p.UserId == userId)).ToListAsync(ct))
            .Any(a => (string?)Recommendation(a.ChangesJson)?["id"] == recommendationId);
        if (repeated) return PlanResult<bool>.Ok(true);

        var context = await AnswerContextAsync(userId, recommendationId, sessionId, exerciseId, ct);
        if (context.Failure is { } failure) return PlanResult<bool>.Fail(failure, context.Message!);
        var reading = context.Reading!;
        var now = clock.GetUtcNow();
        db.PlanAdaptations.Add(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = context.Plan!.Id, Kind = DismissedLoadKind, ExerciseIds = [reading.Asked.ExerciseId],
            SessionsChanged = 0, AppliedAt = now, Explanation = DismissedExplanation, Source = PrescriptionSources.User,
            SchemaVersion = RecommendationSchemaVersion,
            ChangesJson = WithRecommendation(PrescriptionChangeTrace.Serialize([]), new JsonObject
            {
                ["id"] = recommendationId, ["key"] = reading.Key, ["sessionId"] = sessionId.ToString(), ["action"] = reading.Change,
                ["proposedKg"] = reading.NextKg
            })
        });
        await db.SaveChangesAsync(ct);
        return PlanResult<bool>.Ok(true);
    }

    private sealed record AnswerContext(PlanFailure? Failure, string? Message, TrainingPlan? Plan = null, LoadReading? Reading = null);

    /// <summary>Who may answer which recommendation, with the recommendation read again from the data as it is now.</summary>
    private async Task<AnswerContext> AnswerContextAsync(
        Guid userId, string recommendationId, Guid sessionId, string exerciseId, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return new(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (plan.Origin != TrainingPlanOrigin.Manual) return new(PlanFailure.NotAllowed, ManualOnlyMessage);
        if (!await subscriptions.HasPremiumAsync(userId, ct)) return new(PlanFailure.PremiumRequired, LockedMessage);
        var session = await db.PlannedSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return new(PlanFailure.SessionNotFound, "La sesión no existe.");
        var readings = await LoadReadingsAsync(plan, await ProtectionsAsync(userId, ct), ct);
        var reading = readings.Values.FirstOrDefault(r => r.Offered && r.Session.Id == sessionId
            && string.Equals(r.Asked.ExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase) && r.Id == recommendationId);
        return reading is null ? new(PlanFailure.RecommendationOutdated, OutdatedMessage) : new(null, null, plan, reading);
    }

    // ---------------------------------------------------------------- what the other screens take from the reading

    /// <summary>
    /// The report of a workout of a manual plan says, for each exercise, what the session and the recommendations say: one reading
    /// of the data as it is once the workout is saved.
    /// </summary>
    private async Task<PlanResult<LogResult>> WithCurrentLoadsAsync(Guid userId, PlanResult<LogResult> result, CancellationToken ct)
    {
        var value = result.Value!;
        var report = value.Adaptation;
        if (!report.Manual || report.Locked || report.Exercises.Count == 0) return result;
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return result;
        var readings = await LoadReadingsAsync(plan, await ProtectionsAsync(userId, ct), ct);
        var exercises = report.Exercises.Select(advice =>
        {
            var asked = value.Session.Exercises.FirstOrDefault(e => e.ExerciseId == advice.ExerciseId);
            if (asked is not null && readings.TryGetValue(new(advice.ExerciseId, asked.MinRepetitions, asked.MaxRepetitions), out var reading))
                return advice with
                {
                    Action = reading.Action, Explanation = T(reading.Explanation), NextLoadKg = reading.NextKg,
                    SuggestedRepetitions = reading.Repetitions
                };
            // No session ahead to take it to: nothing heavier is proposed.
            return advice.Action == nameof(TrainingExerciseProgressionAction.IncreaseLoad) ? advice with { NextLoadKg = null } : advice;
        }).ToList();
        return PlanResult<LogResult>.Ok(value with { Adaptation = report with { Exercises = exercises } });
    }

    // ---------------------------------------------------------------- stored form

    /// <summary>The history line of an accepted load: the value before and the value saved.</summary>
    private string AcceptedSummary(PlanAdaptation row, string names)
    {
        var stored = Recommendation(row.ChangesJson);
        var saved = Weight((decimal?)stored?["acceptedKg"]);
        return (decimal?)stored?["previousKg"] is { } previous
            ? string.Format(T("Guardaste {1} kg en {0} (antes: {2} kg)."), names, saved, Weight(previous))
            : string.Format(T("Guardaste {1} kg en {0} (antes no había carga fijada)."), names, saved);
    }

    private static string WithRecommendation(string changesJson, JsonObject recommendation)
    {
        var root = JsonNode.Parse(changesJson)!.AsObject();
        root["schemaVersion"] = RecommendationSchemaVersion;
        root["recommendation"] = recommendation;
        return root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private static JsonObject? Recommendation(string? changesJson)
    {
        if (string.IsNullOrWhiteSpace(changesJson)) return null;
        try { return (JsonNode.Parse(changesJson) as JsonObject)?["recommendation"] as JsonObject; }
        catch (JsonException) { return null; }
    }

    /// <summary>A weight as the language of the request writes it. <see cref="Invariant"/> is for what is stored and compared.</summary>
    private string Weight(decimal? value) => value?.ToString("0.##", CultureInfo.GetCultureInfo(Lang.Code())) ?? "-";

    private static string Invariant(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-";

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32].ToLowerInvariant();
}

using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// What the progression is read from. The adaptation after a workout and the load recommendations of a plan the user wrote ask the
/// same reading, so both always say the same of the same data. Read-only.
/// </summary>
public sealed partial class TrainingPlanService
{
    private sealed record Evidence(
        Dictionary<Guid, TrainingMesocycle> Mesocycles, List<WorkoutLog> Logs, Dictionary<Guid, PlannedSession> Sessions, PainState Pain,
        List<ExerciseExposureRecord> Exposures, List<SessionRecord> SessionRecords, List<TrainingAutoAdaptationRecord> Recent,
        DateTimeOffset At);

    /// <param name="plan">The plan whose history is read.</param>
    /// <param name="head">The workout being read: the one just logged (saved or not), or the latest stored one.</param>
    /// <param name="headSession">The session <paramref name="head"/> was done in, as it is now.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="planSessions">The sessions of the plan when the caller already read them all.</param>
    /// <param name="painState">The pain holds when the caller already read them.</param>
    private async Task<Evidence> ReadEvidenceAsync(
        TrainingPlan plan, WorkoutLog head, PlannedSession headSession, CancellationToken ct,
        IReadOnlyCollection<PlannedSession>? planSessions = null, PainState? painState = null)
    {
        var mesocycles = await db.TrainingMesocycles.AsNoTracking().Where(m => m.PlanId == plan.Id).ToDictionaryAsync(m => m.Id, ct);
        var pastLogs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets)
            .Where(l => l.PlanId == plan.Id && l.Id != head.Id).OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt)
            .Take(RecentLogsForHistory).ToListAsync(ct);
        // The chronology of the evidence is when the workouts HAPPENED, not when they were registered.
        var logs = pastLogs.Append(head).OrderBy(l => l.PerformedAt).ThenBy(l => l.LoggedAt).ToList();
        var evidenceNow = logs[^1].PerformedAt;
        var sessionIds = logs.Select(l => l.PlannedSessionId).ToList();
        var sessions = planSessions is null
            ? await db.PlannedSessions.AsNoTracking().Where(s => sessionIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct)
            : planSessions.ToDictionary(s => s.Id);
        sessions[headSession.Id] = headSession;
        var pain = painState ?? await PainStateAsync(plan.UserId, ct);

        var loads = await loadSource.ReadAsync(plan.UserId, ct);
        var exposures = new List<ExerciseExposureRecord>();
        var sessionRecords = new List<SessionRecord>();
        var sessionRecordLogs = new List<Guid>();
        foreach (var log in logs)
        {
            if (!sessions.TryGetValue(log.PlannedSessionId, out var session)) continue;
            var exercises = PrescriptionJson.Read(session.PrescriptionJson);
            var original = PrescriptionJson.OriginalSets(session.PrescriptionJson);
            var eligible = !(mesocycles.TryGetValue(session.MesocycleId, out var meso) && meso.IsDeload)
                           && !PrescriptionJson.IsAdaptationDeload(session.PrescriptionJson);
            var answers = MuscleAnswers.Read(log.MuscleFeedbackJson);
            foreach (var exercise in exercises)
                exposures.Add(ExposureOf(log, answers, session.MesocycleId, exercise, eligible, original, pain, loads));
            sessionRecords.Add(SessionRecordOf(log, exercises, answers, pain));
            sessionRecordLogs.Add(log.Id);
        }

        // Cooldowns run on the timeline of the evidence (EvidenceAt), so a late registration cannot start or skip one.
        var recent = (await EngineVisible(db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId == plan.Id)).ToListAsync(ct))
            .Where(a => (a.EvidenceAt ?? a.AppliedAt) > evidenceNow.AddDays(-30))
            .Where(a => !a.Kind.StartsWith(MuscleKindPrefix, StringComparison.Ordinal))
            .Select(a => new TrainingAutoAdaptationRecord(KindOf(a.Kind), a.EvidenceAt ?? a.AppliedAt)).ToList();
        // The engine writes nothing in a plan the user wrote, so no row records the pause of the progression its sessions called for:
        // it is read from the sessions logged before this one (pure, nothing stored), and the load advice still respects it.
        if (plan.Origin == TrainingPlanOrigin.Manual)
            recent.AddRange(AdaptationPlanner.ReadPauses(sessionRecords.Where((_, i) => sessionRecordLogs[i] != head.Id).ToList())
                .Where(p => p.AppliedAt > evidenceNow.AddDays(-30)));

        return new(mesocycles, logs, sessions, pain, exposures, sessionRecords, recent, evidenceNow);
    }

    private static AdaptationOutcome Evaluate(Evidence evidence, IReadOnlyCollection<string> exercises) =>
        AdaptationPlanner.Evaluate(new AdaptationInput(
            evidence.Exposures, evidence.SessionRecords, exercises, evidence.Recent, evidence.At,
            IncreaseGuard.HeldExercises(evidence.Logs.AsEnumerable().Reverse(), evidence.Pain), evidence.Pain.SessionOpen));
}

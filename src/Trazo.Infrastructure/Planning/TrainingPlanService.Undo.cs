using Microsoft.EntityFrameworkCore;
using System.Text.Json.Nodes;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;

namespace Trazo.Infrastructure.Planning;

public sealed partial class TrainingPlanService
{
    private const string UndoNotAllowedMessage = "Solo se puede deshacer el último entrenamiento registrado, antes de que empiece el siguiente bloque.";

    /// <summary>
    /// Undoes a workout so it can be recorded again (a mistyped load, the wrong session). Only the last one registered, and only
    /// while no later block was generated from it: nothing else can then rest on it. Each change the log made to a pending
    /// session is taken back while that session still reads as the change left it; one rewritten since keeps what it has.
    /// The audit rows of the log go with it, so their cooldowns do not outlive the evidence.
    /// </summary>
    public async Task<PlanResult<SessionView>> UndoLogAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<SessionView>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        var session = await db.PlannedSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return PlanResult<SessionView>.Fail(PlanFailure.SessionNotFound, "La sesión no existe.");
        var workout = await db.WorkoutLogs.Include(l => l.Sets).FirstOrDefaultAsync(l => l.PlannedSessionId == session.Id, ct);
        // Already undone (the client lost the answer): the session is as the caller wants it.
        if (workout is null) return await GetSessionAsync(userId, sessionId, ct);
        if (await IsLockedAsync(plan, ct)) return PlanResult<SessionView>.Fail(PlanFailure.PremiumRequired, LockedMessage);

        // Instants are compared in memory: not every provider can order them in the query.
        var others = await db.WorkoutLogs.AsNoTracking().Where(l => l.PlanId == plan.Id && l.Id != workout.Id).Select(l => l.LoggedAt).ToListAsync(ct);
        var blocks = await db.TrainingMesocycles.AsNoTracking().Where(m => m.PlanId == plan.Id).Select(m => m.CreatedAt).ToListAsync(ct);
        if (others.Any(at => at >= workout.LoggedAt) || blocks.Any(at => at > workout.LoggedAt))
            return PlanResult<SessionView>.Fail(PlanFailure.UndoNotAllowed, UndoNotAllowedMessage);

        var now = clock.GetUtcNow();
        var rows = await db.PlanAdaptations.Where(a => a.PlanId == plan.Id && a.WorkoutLogId == workout.Id).ToListAsync(ct);
        var changes = rows.Where(r => r.ChangesJson is not null).SelectMany(r => PrescriptionChangeTrace.Read(r.ChangesJson!))
            .Where(c => c.Before is not null && c.After is not null).ToList();
        var ids = changes.Select(c => c.SessionId).Distinct().ToList();
        var touched = await db.PlannedSessions
            .Where(s => s.PlanId == plan.Id && s.Status == PlannedSessionStatus.Planned && ids.Contains(s.Id)).ToListAsync(ct);
        foreach (var pending in touched)
        {
            // Several changes of one log can have touched a session one on top of another: they are peeled off in turn,
            // always the one that left the session as it reads now.
            var left = changes.Where(c => c.SessionId == pending.Id).ToList();
            while (left.FindIndex(c => SamePrescription(pending.PrescriptionJson, c.After!)) is var index and >= 0)
            {
                pending.PrescriptionJson = left[index].Before!;
                pending.UpdatedAt = now;
                left.RemoveAt(index);
            }
        }
        // What comes back may be older than a limitation, or than a fix of its protection: it holds all the same.
        if (LimitationRules.ProtectsPresses(plan.Limitations) && touched.Count > 0)
        {
            var presses = LimitationRules.PressIds((await LoadCandidatesAsync(ct)).Candidates);
            foreach (var pending in touched)
                pending.PrescriptionJson = LimitationRules.ProtectStored(pending.PrescriptionJson, plan.Limitations, presses);
        }
        // The pain this workout reported goes with it.
        // What was taken back is closed again, so the minutes and the approach sets read what the prescription now says.
        if (touched.Count > 0)
        {
            var demanding = await DemandingAsync(ct);
            foreach (var pending in touched) Store(pending, Closed(plan, pending.PrescriptionJson, demanding));
        }
        db.PainHolds.RemoveRange(await db.PainHolds.Where(h => h.UserId == userId && h.SourceWorkoutLogId == workout.Id).ToListAsync(ct));
        db.PlanAdaptations.RemoveRange(rows);
        db.WorkoutLogs.Remove(workout);
        session.Status = PlannedSessionStatus.Planned;
        session.UpdatedAt = now;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return PlanResult<SessionView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        }
        await TryRefreshFrequencyProposalAsync(userId, ct);
        return await GetSessionAsync(userId, sessionId, ct);
    }

    private static bool SamePrescription(string left, string right) =>
        JsonNode.DeepEquals(JsonNode.Parse(left), JsonNode.Parse(right));
}

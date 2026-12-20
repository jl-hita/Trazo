using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// Applies the shoulder press protection to pending sessions that were stored without it (a press left one repetition from failure
/// in the peak week). It runs at start-up, changes only sessions still to be done of active plans with that limitation, and finds
/// nothing the second time. What was already done is history and is not touched.
/// </summary>
public static class ShoulderPressRepair
{
    public static async Task<int> RunAsync(TrazoDbContext db)
    {
        // The limitation list is filtered in memory: not every provider can search inside it.
        var limits = (await db.TrainingPlans.AsNoTracking().Where(p => p.Status == TrainingPlanStatus.Active)
                .Select(p => new { p.Id, p.Limitations, p.Origin }).ToListAsync())
            .Where(p => LimitationRules.ProtectsPresses(p.Limitations)).ToList();
        var models = limits.ToDictionary(p => p.Id, p => p.Origin == TrainingPlanOrigin.Manual ? SessionModel.Manual : SessionModel.Generated);
        var plans = limits.ToDictionary(p => p.Id, p => p.Limitations);
        if (plans.Count == 0) return 0;

        // Also hidden exercises: a session stored earlier may still hold one.
        string[] patterns = [nameof(TrainingMovementPattern.HorizontalPush), nameof(TrainingMovementPattern.VerticalPush)];
        var presses = (await db.ExerciseCatalog.AsNoTracking().Where(x => patterns.Contains(x.MovementPattern)).Select(x => x.Id).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Facts about the exercises (demanding and one-sided lifts), not coefficients or priorities: the named catalog-facts mode, which does not
        // depend on the engine configuration (and so also covers exercises a configuration does not know yet).
        var facts = ExerciseFacts.From(ExerciseCandidateMapper.MapCatalogFacts(await db.ExerciseCatalog.AsNoTracking().ToListAsync()).Candidates);
        var ids = plans.Keys.ToList();
        var sessions = await db.PlannedSessions.Where(s => ids.Contains(s.PlanId) && s.Status == PlannedSessionStatus.Planned).ToListAsync();
        var wrong = sessions.Where(s => LimitationRules.ProtectStored(s.PrescriptionJson, plans[s.PlanId], presses) != s.PrescriptionJson)
            .Select(s => s.Id).ToList();
        var repaired = 0;
        // One by one and read again: another process repairing, or the person editing, at the same time never stops the start-up.
        foreach (var id in wrong)
            for (var attempt = 0; ; attempt++)
            {
                db.ChangeTracker.Clear();
                var session = await db.PlannedSessions.FirstAsync(s => s.Id == id);
                var safe = LimitationRules.ProtectStored(session.PrescriptionJson, plans[session.PlanId], presses);
                if (safe == session.PrescriptionJson || session.Status != PlannedSessionStatus.Planned) break;
                var closed = SessionClosure.Close(safe, models[session.PlanId], facts);
                session.PrescriptionJson = closed.Json;
                session.EstimatedDurationMinutes = closed.Minutes;
                session.UpdatedAt = DateTimeOffset.UtcNow;
                try
                {
                    await db.SaveChangesAsync();
                    repaired++;
                    break;
                }
                catch (DbUpdateConcurrencyException) when (attempt < 2) { }
            }
        db.ChangeTracker.Clear();
        return repaired;
    }
}

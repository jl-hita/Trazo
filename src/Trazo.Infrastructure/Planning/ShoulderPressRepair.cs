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
        var plans = (await db.TrainingPlans.AsNoTracking().Where(p => p.Status == TrainingPlanStatus.Active)
                .Select(p => new { p.Id, p.Limitations }).ToListAsync())
            .Where(p => LimitationRules.ProtectsPresses(p.Limitations)).ToDictionary(p => p.Id, p => p.Limitations);
        if (plans.Count == 0) return 0;

        // Also hidden exercises: a session stored earlier may still hold one.
        string[] patterns = [nameof(TrainingMovementPattern.HorizontalPush), nameof(TrainingMovementPattern.VerticalPush)];
        var presses = (await db.ExerciseCatalog.AsNoTracking().Where(x => patterns.Contains(x.MovementPattern)).Select(x => x.Id).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ids = plans.Keys.ToList();
        var sessions = await db.PlannedSessions.Where(s => ids.Contains(s.PlanId) && s.Status == PlannedSessionStatus.Planned).ToListAsync();
        var repaired = 0;
        foreach (var session in sessions)
        {
            var safe = LimitationRules.ProtectStored(session.PrescriptionJson, plans[session.PlanId], presses);
            if (safe == session.PrescriptionJson) continue;
            session.PrescriptionJson = safe;
            session.UpdatedAt = DateTimeOffset.UtcNow;
            repaired++;
        }
        if (repaired > 0) await db.SaveChangesAsync();
        return repaired;
    }
}

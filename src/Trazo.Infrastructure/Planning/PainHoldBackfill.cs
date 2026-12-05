using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// Opens holds for what pain was already holding back when holds were introduced: pain about a session among the latest workouts,
/// and pain on an exercise among its latest exposures. Older pain is not brought back and no logged session is changed. Something
/// that has ever had a hold is left alone, so running it again opens nothing and never reopens what the person closed. The id of
/// each hold it opens is derived from the person and what hurt, so processes starting at once cannot open it twice.
/// </summary>
public static class PainHoldBackfill
{
    private const int LogsRead = 40;

    public static async Task<int> RunAsync(TrazoDbContext db)
    {
        var users = await db.Users.AsNoTracking()
            .Where(u => u.HealthConsentAt != null && db.WorkoutLogs.Any(l => l.UserId == u.Id
                && (l.PainReported || l.ExerciseFeedbackJson != null || l.Sets.Any(s => s.PainReported || s.SkippedReason == "pain"))))
            .Select(u => u.Id).ToListAsync();
        var opened = 0;
        foreach (var userId in users)
        {
            // Ordered in memory: not every provider can order instants in the query.
            var logs = (await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.UserId == userId).ToListAsync())
                .OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt).Take(LogsRead).ToList();
            var known = (await db.PainHolds.AsNoTracking().Where(h => h.UserId == userId).Select(h => h.ExerciseId).ToListAsync())
                .Select(id => id?.ToLowerInvariant()).ToHashSet();
            var found = new List<PainHold>();
            // No source workout: older reports may hold the same thing, so taking one workout back never lifts it.
            void Open(string? exerciseId, WorkoutLog source)
            {
                if (known.Add(exerciseId?.ToLowerInvariant()))
                    found.Add(new PainHold { Id = IdOf(userId, exerciseId), UserId = userId, ExerciseId = exerciseId, OpenedAt = source.LoggedAt });
            }

            if (logs.Take(IncreaseGuard.SessionPainWindow).FirstOrDefault(l => l.PainReported) is { } session) Open(null, session);
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var log in logs)
            {
                var painful = PainState.PainfulExercises(log);
                foreach (var exercise in log.Sets.Select(s => s.ExerciseId).Concat(IncreaseGuard.Marked(log.ExerciseFeedbackJson))
                             .Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var exposure = seen.GetValueOrDefault(exercise);
                    if (exposure >= IncreaseGuard.ExerciseWindow) continue;
                    seen[exercise] = exposure + 1;
                    if (painful.Contains(exercise)) Open(exercise, log);
                }
            }

            // One by one: a hold another process opened in the meantime is simply not opened again.
            foreach (var hold in found)
            {
                db.PainHolds.Add(hold);
                try
                {
                    await db.SaveChangesAsync();
                    opened++;
                }
                catch (DbUpdateException)
                {
                    db.ChangeTracker.Clear();
                    if (!await db.PainHolds.AsNoTracking().AnyAsync(h => h.Id == hold.Id)) throw;
                }
            }
        }
        return opened;
    }

    /// <summary>The same hold has the same id in every process.</summary>
    private static Guid IdOf(Guid userId, string? exerciseId) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"pain-backfill|{userId:N}|{exerciseId?.ToLowerInvariant()}")).AsSpan(0, 16));
}

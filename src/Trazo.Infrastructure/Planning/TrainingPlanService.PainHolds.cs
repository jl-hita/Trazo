using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// Pain holds: opened by a workout that reports pain and closed only when the person says it is gone. Listing and closing them
/// never needs Premium or an active plan: it is the person's own safety record.
/// </summary>
public sealed partial class TrainingPlanService
{
    private async Task<PainState> PainStateAsync(Guid userId, CancellationToken ct) =>
        new(await db.PainHolds.AsNoTracking().Where(h => h.UserId == userId).ToListAsync(ct));

    /// <summary>Adds the holds a workout about to be saved opens. A report on something already held adds nothing.</summary>
    private async Task OpenPainHoldsAsync(WorkoutLog workout, CancellationToken ct)
    {
        var reported = PainState.PainfulExercises(workout).Select(id => (string?)id).ToList();
        if (workout.PainReported) reported.Add(null);
        if (reported.Count == 0) return;
        var open = await db.PainHolds.AsNoTracking().Where(h => h.UserId == workout.UserId && h.ResolvedAt == null).ToListAsync(ct);
        foreach (var exerciseId in reported)
            if (!open.Any(h => string.Equals(h.ExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase)))
                db.PainHolds.Add(new PainHold
                {
                    Id = Guid.NewGuid(), UserId = workout.UserId, ExerciseId = exerciseId, OpenedAt = workout.LoggedAt,
                    SourceWorkoutLogId = workout.Id
                });
    }

    public async Task<IReadOnlyList<PainHoldView>> GetPainHoldsAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var open = await db.PainHolds.AsNoTracking().Where(h => h.UserId == userId && h.ResolvedAt == null).ToListAsync(ct);
        if (open.Count == 0) return [];
        var ids = open.Where(h => h.ExerciseId != null).Select(h => h.ExerciseId!).ToList();
        var spanish = await db.ExerciseCatalog.AsNoTracking().Where(e => ids.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.NameEs, StringComparer.OrdinalIgnoreCase, ct);
        // One per thing held, however many reports opened it; ordered in memory, as not every provider orders instants.
        return open.GroupBy(h => h.ExerciseId?.ToLowerInvariant()).Select(g => g.OrderBy(h => h.OpenedAt).First())
            .OrderBy(h => h.OpenedAt).ThenBy(h => h.ExerciseId, StringComparer.Ordinal)
            .Select(h => new PainHoldView(h.Id, h.ExerciseId,
                h.ExerciseId is { } id ? NameOf(id, spanish.GetValueOrDefault(id) ?? T(UnknownExerciseName)) : null, h.OpenedAt))
            .ToList();
    }

    /// <summary>
    /// The person says this pain is gone. It closes that hold and nothing else: another pain, a strong discomfort, a deload or a
    /// pause of the progression stay as they are. Closing it again is harmless. False when the hold is not theirs.
    /// </summary>
    private async Task<bool> ResolvePainHoldUnderLockAsync(Guid userId, Guid holdId, CancellationToken ct)
    {
        var hold = await db.PainHolds.AsNoTracking().FirstOrDefaultAsync(h => h.Id == holdId && h.UserId == userId, ct);
        if (hold is null) return false;
        if (hold.ResolvedAt is not null) return true;
        var now = clock.GetUtcNow();
        var same = (await db.PainHolds.Where(h => h.UserId == userId && h.ResolvedAt == null).ToListAsync(ct))
            .Where(h => string.Equals(h.ExerciseId, hold.ExerciseId, StringComparison.OrdinalIgnoreCase));
        foreach (var row in same) row.ResolvedAt = now;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

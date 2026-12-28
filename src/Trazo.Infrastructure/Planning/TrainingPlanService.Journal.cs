using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>The training journal, period statistics and achievements (docs/training-journal.md). Read-only.</summary>
public sealed partial class TrainingPlanService
{
    public async Task<JournalView> GetJournalAsync(Guid userId, int take, string? cursor, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var history = await JournalHistoryAsync(userId, ct);
        return TrainingJournalCalculator.Journal(history, Today, take, cursor, from, to);
    }

    public async Task<JournalDetailView?> GetJournalWorkoutAsync(Guid userId, Guid workoutId, CancellationToken ct) =>
        TrainingJournalCalculator.Detail(await JournalHistoryAsync(userId, ct), workoutId);

    public async Task<AchievementsView> GetAchievementsAsync(Guid userId, CancellationToken ct) =>
        TrainingJournalCalculator.Achievements(await JournalHistoryAsync(userId, ct));

    /// <returns>Null for an unknown period.</returns>
    public async Task<PeriodStatsView?> GetPeriodStatsAsync(Guid userId, string period, DateOnly? anchor, CancellationToken ct)
    {
        var history = await JournalHistoryAsync(userId, ct);
        if (PeriodWindow.Of(period, Today, anchor, history.FirstWorkout) is not { } window) return null;

        // Only the workouts of the two windows need their muscles; each one is read with its own engine configuration (F10).
        var needed = history.Workouts
            .Where(w => (w.Day >= window.From && w.Day <= window.To) || (w.Day >= window.PreviousFrom && w.Day <= window.PreviousTo))
            .ToList();
        var exerciseIds = needed.SelectMany(w => w.Sets).Select(s => s.ExerciseId).Distinct().ToList();
        var info = await HistoricalInfoAsync(needed.Select(w => (w.Id, w.PerformedAt)).ToList(), exerciseIds, ct);

        return TrainingJournalCalculator.Stats(history, window, workout =>
            info.TryGetValue(workout.Id, out var known) && known.Count > 0 ? EffectiveSetsOf(workout.Sets, known) : null);
    }

    /// <summary>Everything the user logged, whatever plan it belongs to.</summary>
    private async Task<TrainingJournalCalculator.History> JournalHistoryAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var zone = await zones.ResolveAsync(userId, ct);
        var logs = await db.WorkoutLogs.AsNoTracking().Where(l => l.UserId == userId)
            .Select(l => new { l.Id, l.PlannedSessionId, l.PlanId, l.PerformedAt, l.Outcome, l.SessionRpe, l.Notes }).ToListAsync(ct);
        var sets = (await (from set in db.WorkoutSetLogs.AsNoTracking()
                           join log in db.WorkoutLogs.AsNoTracking() on set.WorkoutLogId equals log.Id
                           where log.UserId == userId
                           select new { set.WorkoutLogId, set.ExerciseId, set.SetNumber, set.SegmentIndex, set.WeightKg, set.Repetitions, set.Rir, set.Completed, set.SkippedReason, set.PainReported })
                .ToListAsync(ct))
            .ToLookup(s => s.WorkoutLogId,
                s => new JournalSet(s.ExerciseId, s.SetNumber, s.SegmentIndex, s.WeightKg, s.Repetitions, s.Rir, s.Completed, s.SkippedReason, s.PainReported));
        var sessionTitles = await (from session in db.PlannedSessions.AsNoTracking()
                                   join log in db.WorkoutLogs.AsNoTracking() on session.Id equals log.PlannedSessionId
                                   where log.UserId == userId
                                   select new { session.Id, session.Title }).ToDictionaryAsync(s => s.Id, s => s.Title, ct);
        // The titles of a generated plan are the engine's texts and are translated; those of a manual plan are the user's words.
        var generated = (await db.TrainingPlans.AsNoTracking().Where(p => p.UserId == userId && p.Origin == TrainingPlanOrigin.Generated)
            .Select(p => p.Id).ToListAsync(ct)).ToHashSet();

        var ids = sets.SelectMany(g => g).Select(s => s.ExerciseId).Distinct().ToList();
        var catalog = await db.ExerciseCatalog.AsNoTracking().Where(e => ids.Contains(e.Id))
            .Select(e => new { e.Id, e.NameEs, e.LoadMode, e.DumbbellCount }).ToListAsync(ct);
        var exercises = ids.ToDictionary(id => id, id =>
        {
            var item = catalog.FirstOrDefault(e => e.Id == id);
            return new JournalExercise(
                NameOf(id, item?.NameEs ?? T(UnknownExerciseName)),
                item is null || item.LoadMode == nameof(TrainingLoadMode.External), item?.DumbbellCount);
        });

        var workouts = logs.Select(l =>
        {
            var title = sessionTitles.GetValueOrDefault(l.PlannedSessionId) ?? string.Empty;
            return new JournalWorkout(
                l.Id, l.PerformedAt, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(l.PerformedAt, zone).DateTime),
                generated.Contains(l.PlanId) ? T(title) : title, l.Outcome.ToString(), l.SessionRpe, l.Notes, sets[l.Id].ToList());
        }).ToList();
        return TrainingJournalCalculator.Build(workouts, exercises);
    }
}

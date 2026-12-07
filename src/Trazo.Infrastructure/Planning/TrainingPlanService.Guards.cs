using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>What is shown with a session still to be done: it never asks for more than the rest of the plan allows.</summary>
public sealed partial class TrainingPlanService
{
    /// <summary>The last time of each exercise, and what holds an increase or a load back in the sessions being shown.</summary>
    private sealed class SessionGuidance
    {
        public Dictionary<LastKey, LastPerformanceView> Last { get; } = [];
        /// <summary>Exercises not done for so long that a target written back then no longer applies.</summary>
        public HashSet<string> Stale { get; } = new(StringComparer.Ordinal);
        /// <summary>The heaviest load of the latest workout of each exercise, sets with pain included.</summary>
        public Dictionary<string, decimal> Lifted { get; } = new(StringComparer.Ordinal);
        /// <summary>A pain report on a whole session, or a pause or deload of the progression, holds every exercise.</summary>
        public bool AllHeld { get; set; }
        public IReadOnlySet<string> Held { get; set; } = new HashSet<string>();
        public HashSet<Guid> PlannedDeloadSessions { get; } = [];
        public HashSet<Guid> AdaptationDeloadSessions { get; } = [];
        /// <summary>Plans written by the user: their loads are shown as written.</summary>
        public HashSet<Guid> ManualPlans { get; } = [];
        public bool Premium { get; init; }
        /// <summary>
        /// Whether the view says what was done the last time. The week and the next session do; the block and a single session only
        /// need the guards on their targets.
        /// </summary>
        public bool ShowLast { get; set; } = true;
    }

    /// <summary>An exercise as a session asks for it.</summary>
    private readonly record struct LastKey(string ExerciseId, int Min, int Max, decimal? Rir)
    {
        public static LastKey Of(string exerciseId, TrainingExercisePrescription asked) =>
            new(exerciseId, asked.MinRepetitions, asked.MaxRepetitions, asked.TargetRepetitionsInReserve);
    }

    private async Task<SessionGuidance> GuidanceAsync(
        Guid userId, IReadOnlyList<PlannedSession> sessions, bool premium, CancellationToken ct)
    {
        var guidance = new SessionGuidance { Premium = premium };
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.UserId == userId)
            .OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt).Take(LoadReferenceLogs).ToListAsync(ct);
        var pain = await PainStateAsync(userId, ct);
        guidance.Held = IncreaseGuard.HeldExercises(logs, pain);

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
        guidance.AllHeld = paused || IncreaseGuard.SessionPain(logs, pain);

        var blocks = sessions.Select(s => s.MesocycleId).Distinct().ToList();
        var deloadBlocks = (await db.TrainingMesocycles.AsNoTracking().Where(m => m.IsDeload && blocks.Contains(m.Id)).Select(m => m.Id).ToListAsync(ct)).ToHashSet();
        foreach (var session in sessions)
        {
            if (deloadBlocks.Contains(session.MesocycleId)) guidance.PlannedDeloadSessions.Add(session.Id);
            if (PrescriptionJson.IsAdaptationDeload(session.PrescriptionJson)) guidance.AdaptationDeloadSessions.Add(session.Id);
        }

        var planIds = sessions.Select(s => s.PlanId).Distinct().ToList();
        guidance.ManualPlans.UnionWith(await db.TrainingPlans.AsNoTracking()
            .Where(p => planIds.Contains(p.Id) && p.Origin == TrainingPlanOrigin.Manual).Select(p => p.Id).ToListAsync(ct));

        await LoadLastPerformanceAsync(userId, sessions, premium, guidance, ct);
        return guidance;
    }

    /// <summary>
    /// One exercise of a session still to be done, as it is shown. The app starts from the target and, without one, from the
    /// proposal, so only one of the two is given and neither exceeds what the guards allow. The stored prescription is not changed.
    /// </summary>
    private (TrainingExercisePrescription Exercise, LastPerformanceView? Last, bool Held) Guard(
        PlannedSession session, TrainingExercisePrescription exercise, SessionGuidance guidance)
    {
        var last = guidance.Last.GetValueOrDefault(LastKey.Of(exercise.ExerciseId, exercise));
        var held = guidance.AllHeld || guidance.Held.Contains(exercise.ExerciseId);
        var adaptationDeload = guidance.AdaptationDeloadSessions.Contains(session.Id);
        var noIncrease = held || adaptationDeload || guidance.PlannedDeloadSessions.Contains(session.Id);
        var heaviest = last?.Sets.Max(s => s.WeightKg);
        if (guidance.Lifted.TryGetValue(exercise.ExerciseId, out var lifted) && !(heaviest <= lifted)) heaviest = lifted;

        // A target written before a long break is not shown for a session still to be done.
        if (guidance.Stale.Contains(exercise.ExerciseId))
            exercise = exercise with { TargetLoadKg = null, LoadBasis = null };

        if (noIncrease && last?.SuggestedLoadKg > heaviest)
            last = last with { SuggestedLoadKg = heaviest, SuggestionBasis = "repeat", BasedOnSessions = null };
        // A load already written above the last one is not asked for while it is held. A planned deload block keeps what it was
        // generated with, and a plan the user wrote keeps what they wrote.
        if ((held || adaptationDeload) && !guidance.ManualPlans.Contains(session.PlanId) && exercise.TargetLoadKg > heaviest)
            exercise = exercise with { TargetLoadKg = null, LoadBasis = null };

        if (exercise.TargetLoadKg is not null && last is not null)
            last = last with { SuggestedLoadKg = null, SuggestionBasis = null, BasedOnSessions = null };
        // In a plan the user wrote, any proposal for the next session (repeating the load too) is Premium: only what was done is
        // given. "recalibrate" stays after a long break, so that no app puts an old load in the fields.
        if (last is not null && !guidance.Premium && guidance.ManualPlans.Contains(session.PlanId))
            last = last with
            {
                SuggestedLoadKg = null, BasedOnSessions = null, AdviceWithheld = true,
                SuggestionBasis = last.SuggestionBasis == RecalibrateBasis ? RecalibrateBasis : null
            };
        return (exercise, last, noIncrease);
    }

    private async Task<SessionView> PendingViewAsync(PlannedSession session, Guid userId, CancellationToken ct)
    {
        var guidance = await GuidanceAsync(userId, [session], await subscriptions.HasPremiumAsync(userId, ct), ct);
        guidance.ShowLast = false;
        return ToSessionView(session, null, guidance);
    }
}

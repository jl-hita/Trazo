using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Analytics;

public sealed record IntelligencePeriod(DateTimeOffset From, DateTimeOffset To)
{
    public static IntelligencePeriod Resolve(DateTimeOffset? from, DateTimeOffset? to, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var end = to ?? clock.GetUtcNow();
        var start = from ?? end.AddDays(-90);
        if (start >= end || end - start > TimeSpan.FromDays(731))
            throw new ArgumentException("El periodo debe ser válido y no superar dos años.");
        return new IntelligencePeriod(start, end);
    }
}

public sealed record IntelligencePlanSummary(int Total, int Generated, int Manual, string[] EngineVersions);
public sealed record IntelligencePrescriptionSummary(int Sessions, int WithOriginalSnapshot, int WithoutOriginalSnapshot);
public sealed record IntelligenceWorkoutSummary(int Total, int Completed, int Partial, int NotCompleted);
public sealed record IntelligenceAdaptationSummary(string Kind, string? Source, int Count);
public sealed record IntelligenceObservationSummary(
    string Muscle, string Quality, int Count, decimal PrescribedSets, decimal PerformedSets,
    int PerformanceSamples, int FatigueSignals, double? AveragePerformanceChange);
public sealed record IntelligenceDecisionSummary(string Action, string PolicyVersion, int Count);

public sealed record IntelligenceSummary(
    DateTimeOffset From,
    DateTimeOffset To,
    DateTimeOffset GeneratedAt,
    IntelligencePlanSummary Plans,
    IntelligencePrescriptionSummary Prescriptions,
    IntelligenceWorkoutSummary Workouts,
    IReadOnlyList<IntelligenceAdaptationSummary> Adaptations,
    IReadOnlyList<IntelligenceObservationSummary> Observations,
    IReadOnlyList<IntelligenceDecisionSummary> Decisions,
    IReadOnlyList<IntelligenceEngineComparison>? EngineComparison = null,
    IReadOnlyList<IntelligenceCorrectionSignals>? Corrections = null,
    IReadOnlyList<IntelligenceArchiveReason>? ArchiveReasons = null);

/// <summary>
/// What people did with the blocks of one engine version, aggregated, from consenting users only; a version with too few of
/// them is not shown. Descriptive: the groups differ in more than the version, so a difference is not an effect.
/// </summary>
public sealed record IntelligenceEngineComparison(
    string EngineVersion, int Users, int SessionsPlanned, int Workouts, decimal CompletedShare, decimal PainShare, decimal UserChangedShare);

/// <summary>
/// How often people did something other than what the engine prescribed, per engine version and experience, from consenting users
/// and generated plans only; a group with too few of them is not shown. Every share is of what could have shown the signal. It says
/// where to look, not why: somebody may change a weight because the engine was wrong, or because the gym has other plates.
/// </summary>
/// <param name="Exercises">Exercises of the logged sessions.</param>
/// <param name="SwappedShare">Exercises the user replaced.</param>
/// <param name="AddedShare">Exercises the user added.</param>
/// <param name="LoadTargets">Exercises that had a target load and were logged with a weight.</param>
/// <param name="LoadLowerShare">Of those, done more than 5 % under the target.</param>
/// <param name="LoadHigherShare">Of those, done more than 5 % over it.</param>
/// <param name="SkippedSetShare">Logged main sets that were not done.</param>
public sealed record IntelligenceCorrectionSignals(
    string EngineVersion, string Experience, int Users, int Workouts, int Exercises, decimal SwappedShare, decimal AddedShare,
    int LoadTargets, decimal LoadLowerShare, decimal LoadHigherShare, decimal SkippedSetShare, decimal SkippedFatigueShare,
    decimal SkippedPainShare, decimal NotCompletedShare, decimal PainShare);

/// <summary>Why consenting users archived generated plans; a reason given by too few people is not shown.</summary>
public sealed record IntelligenceArchiveReason(string Reason, int Users, int Plans);

public interface IIntelligenceSummaryService
{
    Task<IntelligenceSummary> GetSummaryAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken cancellationToken);
}

/// <summary>
/// Owns the Intelligence summary query and its aggregation rules. API endpoints remain transport adapters only.
/// </summary>
public sealed class IntelligenceSummaryService(TrazoDbContext db, TimeProvider clock) : IIntelligenceSummaryService
{
    /// <summary>The fewest people a group needs to be shown.</summary>
    public const int MinimumUsersPerGroup = 5;

    public async Task<IntelligenceSummary> GetSummaryAsync(
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken cancellationToken)
    {
        var period = IntelligencePeriod.Resolve(from, to, clock);
        var start = period.From;
        var end = period.To;

        var planOriginCounts = await db.TrainingPlans.AsNoTracking()
            .Where(x => x.CreatedAt >= start && x.CreatedAt < end)
            .GroupBy(x => x.Origin)
            .Select(g => new { Origin = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var engineVersions = await db.TrainingPlans.AsNoTracking()
            .Where(x => x.CreatedAt >= start && x.CreatedAt < end && x.EngineVersion != null && x.EngineVersion != "")
            .Select(x => x.EngineVersion!)
            .Distinct()
            .OrderBy(x => x)
            .ToArrayAsync(cancellationToken);

        // PlannedSession has no immutable creation timestamp. Use a defensible period cohort:
        // sessions from plans created in-range, plus sessions actually trained in-range.
        var createdPlanIds = db.TrainingPlans.AsNoTracking()
            .Where(x => x.CreatedAt >= start && x.CreatedAt < end)
            .Select(x => x.Id);
        var trainedSessionIds = db.WorkoutLogs.AsNoTracking()
            .Where(x => x.PerformedAt >= start && x.PerformedAt < end)
            .Select(x => x.PlannedSessionId)
            .Distinct();
        var prescriptionCounts = await db.PlannedSessions.AsNoTracking()
            .Where(x => createdPlanIds.Contains(x.PlanId) || trainedSessionIds.Contains(x.Id))
            .GroupBy(x => x.OriginalPrescriptionJson != null)
            .Select(g => new { HasOriginalSnapshot = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var workoutCounts = await db.WorkoutLogs.AsNoTracking()
            .Where(x => x.PerformedAt >= start && x.PerformedAt < end)
            .GroupBy(x => x.Outcome)
            .Select(g => new { Outcome = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var adaptations = await db.PlanAdaptations.AsNoTracking()
            .Where(x => x.AppliedAt >= start && x.AppliedAt < end && x.Kind != Planning.TrainingPlanService.LoadCarryKind)
            .GroupBy(x => new { x.Kind, x.Source })
            .Select(g => new IntelligenceAdaptationSummary(g.Key.Kind, g.Key.Source, g.Count()))
            .ToListAsync(cancellationToken);

        var observations = await db.MuscleWeekObservations.AsNoTracking()
            .Where(x => x.UpdatedAt >= start && x.UpdatedAt < end)
            .GroupBy(x => new { x.Muscle, x.Quality })
            .Select(g => new IntelligenceObservationSummary(
                g.Key.Muscle,
                g.Key.Quality,
                g.Count(),
                g.Sum(x => x.PrescribedSets),
                g.Sum(x => x.PerformedSets),
                g.Sum(x => x.PerformanceSamples),
                g.Sum(x => x.FatigueSignals),
                g.Where(x => x.PerformanceChangePercent != null)
                    .Average(x => (double?)x.PerformanceChangePercent)))
            .ToListAsync(cancellationToken);

        var decisions = await db.LongitudinalDecisions.AsNoTracking()
            .Where(x => x.CreatedAt >= start && x.CreatedAt < end)
            .GroupBy(x => new { x.Action, x.PolicyVersion })
            .Select(g => new IntelligenceDecisionSummary(g.Key.Action, g.Key.PolicyVersion, g.Count()))
            .ToListAsync(cancellationToken);

        return new IntelligenceSummary(
            start,
            end,
            clock.GetUtcNow(),
            new IntelligencePlanSummary(
                planOriginCounts.Sum(x => x.Count),
                planOriginCounts.Where(x => x.Origin == TrainingPlanOrigin.Generated).Sum(x => x.Count),
                planOriginCounts.Where(x => x.Origin == TrainingPlanOrigin.Manual).Sum(x => x.Count),
                engineVersions),
            new IntelligencePrescriptionSummary(
                prescriptionCounts.Sum(x => x.Count),
                prescriptionCounts.Where(x => x.HasOriginalSnapshot).Sum(x => x.Count),
                prescriptionCounts.Where(x => !x.HasOriginalSnapshot).Sum(x => x.Count)),
            new IntelligenceWorkoutSummary(
                workoutCounts.Sum(x => x.Count),
                workoutCounts.Where(x => x.Outcome == WorkoutOutcome.Completed).Sum(x => x.Count),
                workoutCounts.Where(x => x.Outcome == WorkoutOutcome.Partial).Sum(x => x.Count),
                workoutCounts.Where(x => x.Outcome == WorkoutOutcome.NotCompleted).Sum(x => x.Count)),
            adaptations,
            observations,
            decisions,
            await CompareEnginesAsync(start, end, cancellationToken),
            await CorrectionsAsync(start, end, cancellationToken),
            await ArchiveReasonsAsync(start, end, cancellationToken));
    }

    /// <summary>Beyond this proportion a weight is read as changed on purpose and not as rounding to the plates at hand.</summary>
    private const decimal LoadTolerance = 0.05m;

    private async Task<IReadOnlyList<IntelligenceCorrectionSignals>> CorrectionsAsync(
        DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var rows = await (from log in db.WorkoutLogs.AsNoTracking()
                          join session in db.PlannedSessions.AsNoTracking() on log.PlannedSessionId equals session.Id
                          join block in db.TrainingMesocycles.AsNoTracking() on session.MesocycleId equals block.Id
                          join plan in db.TrainingPlans.AsNoTracking() on log.PlanId equals plan.Id
                          join user in db.Users.AsNoTracking() on plan.UserId equals user.Id
                          where user.ResearchConsent && plan.Origin == TrainingPlanOrigin.Generated && block.EngineVersion != null
                              && log.PerformedAt >= start && log.PerformedAt < end
                          select new
                          {
                              Version = block.EngineVersion!, Experience = plan.Experience!, plan.UserId, LogId = log.Id, log.Outcome, log.PainReported,
                              session.PrescriptionJson
                          }).ToListAsync(ct);
        var logIds = rows.Select(r => r.LogId).ToList();
        var sets = (await db.WorkoutSetLogs.AsNoTracking().Where(s => logIds.Contains(s.WorkoutLogId) && s.SegmentIndex == 0)
            .ToListAsync(ct)).ToLookup(s => s.WorkoutLogId);

        static decimal Share(int part, int whole) => whole == 0 ? 0m : Math.Round(part / (decimal)whole, 3);
        return rows.GroupBy(r => (r.Version, r.Experience))
            .Where(g => g.Select(r => r.UserId).Distinct().Count() >= MinimumUsersPerGroup)
            .Select(g =>
            {
                int exercises = 0, swapped = 0, added = 0, targets = 0, lower = 0, higher = 0, all = 0, skipped = 0, tired = 0, hurt = 0;
                foreach (var row in g)
                {
                    var done = sets[row.LogId].ToList();
                    all += done.Count;
                    skipped += done.Count(s => !s.Completed);
                    tired += done.Count(s => !s.Completed && string.Equals(s.SkippedReason, "fatigue", StringComparison.OrdinalIgnoreCase));
                    hurt += done.Count(s => !s.Completed && string.Equals(s.SkippedReason, "pain", StringComparison.OrdinalIgnoreCase));
                    foreach (var exercise in PrescriptionJson.Read(row.PrescriptionJson))
                    {
                        exercises++;
                        if (PrescriptionJson.SwappedFrom(row.PrescriptionJson, exercise.ExerciseId) is not null) swapped++;
                        if (PrescriptionJson.IsExtra(row.PrescriptionJson, exercise.ExerciseId)) added++;
                        if (exercise.TargetLoadKg is not > 0) continue;
                        var used = TrainingExerciseProgressionEngine.MainLoad(done
                            .Where(s => s.Completed && s.WeightKg is > 0 && string.Equals(s.ExerciseId, exercise.ExerciseId, StringComparison.OrdinalIgnoreCase))
                            .Select(s => new TrainingExecutedSet("working", s.WeightKg, s.Repetitions, s.Rir, true)));
                        if (used is not > 0) continue;
                        targets++;
                        if (used < exercise.TargetLoadKg * (1 - LoadTolerance)) lower++;
                        else if (used > exercise.TargetLoadKg * (1 + LoadTolerance)) higher++;
                    }
                }
                return new IntelligenceCorrectionSignals(
                    g.Key.Version, g.Key.Experience, g.Select(r => r.UserId).Distinct().Count(), g.Count(), exercises,
                    Share(swapped, exercises), Share(added, exercises), targets, Share(lower, targets), Share(higher, targets),
                    Share(skipped, all), Share(tired, all), Share(hurt, all),
                    Share(g.Count(r => r.Outcome == WorkoutOutcome.NotCompleted), g.Count()), Share(g.Count(r => r.PainReported), g.Count()));
            })
            .OrderBy(s => s.EngineVersion, StringComparer.Ordinal).ThenBy(s => s.Experience, StringComparer.Ordinal).ToList();
    }

    private async Task<IReadOnlyList<IntelligenceArchiveReason>> ArchiveReasonsAsync(
        DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var rows = await (from plan in db.TrainingPlans.AsNoTracking()
                          join user in db.Users.AsNoTracking() on plan.UserId equals user.Id
                          where user.ResearchConsent && plan.Origin == TrainingPlanOrigin.Generated && plan.ArchiveReason != null
                              && plan.UpdatedAt >= start && plan.UpdatedAt < end
                          select new { plan.ArchiveReason, plan.UserId }).ToListAsync(ct);
        return rows.GroupBy(r => r.ArchiveReason!.Value)
            .Select(g => new IntelligenceArchiveReason(g.Key.ToString(), g.Select(r => r.UserId).Distinct().Count(), g.Count()))
            .Where(r => r.Users >= MinimumUsersPerGroup)
            .OrderByDescending(r => r.Plans).ThenBy(r => r.Reason, StringComparer.Ordinal).ToList();
    }

    private async Task<IReadOnlyList<IntelligenceEngineComparison>> CompareEnginesAsync(
        DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var rows = await (from block in db.TrainingMesocycles.AsNoTracking()
                          join plan in db.TrainingPlans.AsNoTracking() on block.PlanId equals plan.Id
                          join user in db.Users.AsNoTracking() on plan.UserId equals user.Id
                          join session in db.PlannedSessions.AsNoTracking() on block.Id equals session.MesocycleId
                          where user.ResearchConsent && block.EngineVersion != null && block.CreatedAt >= start && block.CreatedAt < end
                          select new
                          {
                              Version = block.EngineVersion!, plan.UserId, SessionId = session.Id,
                              Changed = session.PrescriptionJson.Contains(Trazo.Application.Planning.UserAdjustments.FixedMark)
                          }).ToListAsync(ct);
        var sessionIds = rows.Select(r => r.SessionId).ToList();
        var logs = (await db.WorkoutLogs.AsNoTracking().Where(l => sessionIds.Contains(l.PlannedSessionId))
                .Select(l => new { l.PlannedSessionId, l.Outcome, l.PainReported }).ToListAsync(ct))
            .ToDictionary(l => l.PlannedSessionId);
        return rows.GroupBy(r => r.Version)
            .Where(g => g.Select(r => r.UserId).Distinct().Count() >= MinimumUsersPerGroup)
            .Select(g =>
            {
                var done = g.Where(r => logs.ContainsKey(r.SessionId)).Select(r => logs[r.SessionId]).ToList();
                static decimal Share(int part, int whole) => whole == 0 ? 0m : Math.Round(part / (decimal)whole, 3);
                return new IntelligenceEngineComparison(
                    g.Key, g.Select(r => r.UserId).Distinct().Count(), g.Count(), done.Count,
                    Share(done.Count(l => l.Outcome == WorkoutOutcome.Completed), done.Count),
                    Share(done.Count(l => l.PainReported), done.Count), Share(g.Count(r => r.Changed), g.Count()));
            }).OrderBy(c => c.EngineVersion, StringComparer.Ordinal).ToList();
    }
}

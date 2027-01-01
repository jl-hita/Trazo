using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>Progress per muscle and per block (docs/progress-statistics.md). Read-only.</summary>
public sealed partial class TrainingPlanService
{
    public async Task<ProgressView> GetProgressAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var zone = await zones.ResolveAsync(userId, ct);
        var rows = await (from set in db.WorkoutSetLogs.AsNoTracking()
                          join log in db.WorkoutLogs.AsNoTracking() on set.WorkoutLogId equals log.Id
                          where log.UserId == userId && set.Completed
                          select new { set.ExerciseId, LogId = log.Id, LoggedAt = log.PerformedAt, set.WeightKg, set.Repetitions, set.SetNumber, set.SegmentIndex, log.RepetitionConvention }).ToListAsync(ct);
        // Imported history counts here too; a set that was not matched to the catalog is only in the journal.
        var imported = await (from set in db.ImportedSets.AsNoTracking()
                              join w in db.ImportedWorkouts.AsNoTracking() on set.ImportedWorkoutId equals w.Id
                              where w.UserId == userId && set.ExerciseId != null
                              select new { ExerciseId = set.ExerciseId!, LogId = w.Id, LoggedAt = w.PerformedAt, set.WeightKg, set.Repetitions, set.SetNumber }).ToListAsync(ct);
        rows.AddRange(imported.Select(r => new { r.ExerciseId, r.LogId, r.LoggedAt, r.WeightKg, Repetitions = (int?)r.Repetitions, r.SetNumber, SegmentIndex = 0, RepetitionConvention = 0 }));
        var ids = rows.Select(r => r.ExerciseId).Distinct().ToList();
        var context = await CurrentEngineContextAsync(ct);
        // The exercise list of the progress tab shows what was DONE, with the catalog name: nothing in it depends on a muscle model, so every performed exercise is listed
        // whichever configuration is in force today. The muscle volumes do depend on the model, and they are resolved per workout below (F10), never from this dictionary:
        // the contributions carried here are only used when no per-workout resolution is supplied, and an exercise the configuration in force does not cover carries none.
        var catalog = await db.ExerciseCatalog.AsNoTracking().Where(e => ids.Contains(e.Id))
            .Select(e => new { e.Id, e.NameEs, e.PrimaryMuscles, e.EffectiveSecondaryMuscles, e.MuscleContributions, e.DumbbellCount, e.IsUnilateral, e.LoadMode }).ToListAsync(ct);
        var info = catalog.ToDictionary(e => e.Id, e =>
        {
            var covered = context.Contributions.Covers(e.Id);
            return new ProgressExerciseInfo(e.NameEs, e.PrimaryMuscles, e.EffectiveSecondaryMuscles,
                covered ? context.Contributions.Contributions(e.Id, e.MuscleContributions) : null,
                covered ? NullIfEmpty(context.Contributions.ParticipatingWithoutMagnitude(e.Id)) : null,
                covered ? NullIfEmpty(context.Contributions.ParticipationUnknown(e.Id)) : null, e.DumbbellCount, e.IsUnilateral,
                TrainingLoadModes.Parse(e.LoadMode) == TrainingLoadMode.Assisted);
        });
        var plan = await ActivePlanAsync(userId, ct);
        var historical = await HistoricalInfoAsync(rows.Select(r => (r.LogId, r.LoggedAt)).DistinctBy(r => r.LogId).ToList(), ids, ct);
        return ProgressCalculator.Build(
            rows.Select(r => new ProgressSetRow(r.ExerciseId, r.LogId, r.LoggedAt, r.WeightKg, r.Repetitions, r.SetNumber, r.SegmentIndex, r.RepetitionConvention)).ToList(),
            info, zone, Today, plan?.SessionsPerPeriod ?? 0, plan is null ? null : await ProgramOfAsync(plan, ct), logId => historical.GetValueOrDefault(logId) ?? new Dictionary<string, ProgressExerciseInfo>());
    }

    /// <summary>
    /// F10: for each workout, what its own configuration says about the exercises it holds. The configuration is the one stamped on the block the workout belongs to; with no
    /// stamp, the one in force when the workout was done; with neither, the workout counts for nothing in the muscle volumes (unknown, never zero and never today's values).
    /// Two workouts of the same configuration share one resolution.
    /// </summary>
    private async Task<Dictionary<Guid, IReadOnlyDictionary<string, ProgressExerciseInfo>>> HistoricalInfoAsync(
        IReadOnlyList<(Guid LogId, DateTimeOffset LoggedAt)> workouts, IReadOnlyList<string> exerciseIds, CancellationToken ct)
    {
        var logIds = workouts.Select(w => w.LogId).ToList();
        var stamps = await (from l in db.WorkoutLogs.AsNoTracking()
                            join s in db.PlannedSessions.AsNoTracking() on l.PlannedSessionId equals s.Id
                            join m in db.TrainingMesocycles.AsNoTracking() on s.MesocycleId equals m.Id
                            where logIds.Contains(l.Id)
                            select new { l.Id, m.EngineConfigId }).ToDictionaryAsync(x => x.Id, x => x.EngineConfigId, ct);
        var catalog = await db.ExerciseCatalog.AsNoTracking().Where(e => exerciseIds.Contains(e.Id))
            .Select(e => new { e.Id, e.NameEs, e.PrimaryMuscles, e.EffectiveSecondaryMuscles, e.MuscleContributions }).ToListAsync(ct);
        var perKey = new Dictionary<(int? Stamp, DateOnly? Day), IReadOnlyDictionary<string, ProgressExerciseInfo>>();
        var result = new Dictionary<Guid, IReadOnlyDictionary<string, ProgressExerciseInfo>>();
        foreach (var (logId, loggedAt) in workouts)
        {
            var stamp = stamps.GetValueOrDefault(logId);
            var key = (stamp, stamp is null ? DateOnly.FromDateTime(loggedAt.UtcDateTime) : (DateOnly?)null);
            if (!perKey.TryGetValue(key, out var info))
            {
                var provider = await engineConfig.ContributionsForRecordAsync(stamp, loggedAt, ct: ct);
                perKey[key] = info = provider is null ? new Dictionary<string, ProgressExerciseInfo>()
                    : catalog.Where(e => provider.Covers(e.Id)).ToDictionary(e => e.Id, e => new ProgressExerciseInfo(
                        e.NameEs, e.PrimaryMuscles, e.EffectiveSecondaryMuscles, provider.Contributions(e.Id, e.MuscleContributions),
                        NullIfEmpty(provider.ParticipatingWithoutMagnitude(e.Id)), NullIfEmpty(provider.ParticipationUnknown(e.Id))));
            }
            result[logId] = info;
        }
        return result;
    }

    /// <summary>Effective sets per muscle of one logged workout, read with what its own configuration says of each exercise (for the period statistics).</summary>
    private static IReadOnlyDictionary<string, decimal> EffectiveSetsOf(IEnumerable<JournalSet> sets, IReadOnlyDictionary<string, ProgressExerciseInfo> known) =>
        LoadMetrics.Effective(sets.Where(s => s.Completed && known.ContainsKey(s.ExerciseId)).GroupBy(s => s.ExerciseId)
            .Select(g => new DoseExercise(
                g.Key, known[g.Key].PrimaryMuscles, known[g.Key].EffectiveSecondaryMuscles,
                g.Count(s => s.Segment == 0) + LoggedSets.SegmentsWeight * g.Where(s => s.Segment > 0).Select(s => s.SetNumber).Distinct().Count(),
                known[g.Key].MuscleContributions, known[g.Key].ParticipatingWithoutMagnitude, known[g.Key].ParticipationUnknown)));

    /// <summary>What the active plan asks of each muscle, to set beside what was done.</summary>
    private async Task<ProgressProgram> ProgramOfAsync(TrainingPlan plan, CancellationToken ct)
    {
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id)
            .Select(s => new { s.Date, s.WeekNumber, s.PrescriptionJson }).ToListAsync(ct);
        var stored = await StoredStimulusAsync(ct);
        var dated = sessions.Where(s => s.Date is not null)
            .Select(s => (Date: s.Date!.Value, Exercises: PrescribedDose(s.PrescriptionJson, stored))).ToList();
        var position = await PositionAsync(plan, ct);
        var slot = SlotsOf(plan).FirstOrDefault(s => s.Contains(position.Week));
        var current = slot is null ? [] : sessions.Where(s => slot.Contains(s.WeekNumber)).ToList();
        var perSevenDays = current.Count == 0 ? []
            : LoadMetrics.PrescribedPerSevenDays(current.Select(s => PrescribedDose(s.PrescriptionJson, stored)), slot!.Weeks);
        return new ProgressProgram(dated, perSevenDays,
            DecodePriorities(plan.MusclePriorities).ToDictionary(p => p.Key.ToString(), p => p.Value.ToString()));
    }

    private static IReadOnlyList<DoseExercise> PrescribedDose(string json, IReadOnlyDictionary<string, IReadOnlyList<string>> stored) =>
        PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(json, stored))
            .Select(e => new DoseExercise(e.ExerciseId, e.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), EffectiveSecondary(e), e.Sets, Coefficients(e), WithoutMagnitude(e), UnknownParticipation(e))).ToList();

    public async Task<BlockSummariesView?> GetBlockSummariesAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        var position = await PositionAsync(plan, ct);
        // A block that has not begun has nothing to summarise, and later weeks are never served.
        var blocks = plan.Mesocycles.Where(m => position.State != PlanTimeline.NotStarted && m.StartWeek <= position.Week)
            .OrderBy(m => m.Sequence).ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id)
            .Select(s => new { s.Id, s.MesocycleId, s.PrescriptionJson }).ToListAsync(ct);
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.PlanId == plan.Id).ToListAsync(ct);
        var logOfSession = logs.ToDictionary(l => l.PlannedSessionId);
        var ids = logs.SelectMany(l => l.Sets).Select(s => s.ExerciseId).Distinct().ToList();
        var stored = await StoredStimulusAsync(ct);
        // F10: each block is read with the contributions of its own configuration (its stamp, else the one in force when it was generated), not today's.
        var catalog = (await db.ExerciseCatalog.AsNoTracking().Where(e => ids.Contains(e.Id))
                .Select(e => new { e.Id, e.NameEs, e.PrimaryMuscles, e.EffectiveSecondaryMuscles, e.MuscleContributions }).ToListAsync(ct)).ToDictionary(e => e.Id);
        var providers = new Dictionary<Guid, Trazo.Application.EngineConfig.IMuscleContributionProvider?>();
        foreach (var block in blocks)
            providers[block.Id] = await engineConfig.ContributionsForRecordAsync(block.EngineConfigId, block.GeneratedAt ?? block.CreatedAt, ct: ct);

        var facts = blocks.Select(block =>
        {
            var own = sessions.Where(s => s.MesocycleId == block.Id).ToList();
            var done = own.Where(s => logOfSession.ContainsKey(s.Id)).Select(s => logOfSession[s.Id])
                .Where(l => l.Sets.Any(s => s.Completed)).ToList();
            var provider = providers[block.Id];
            var performed = done.Select(log => (IReadOnlyList<DoseExercise>)log.Sets.Where(s => s.Completed && catalog.ContainsKey(s.ExerciseId) && provider is not null && provider.Covers(s.ExerciseId))
                .GroupBy(s => s.ExerciseId)
                .Select(g => new DoseExercise(g.Key, catalog[g.Key].PrimaryMuscles, catalog[g.Key].EffectiveSecondaryMuscles, LoggedSets.EffectiveCount(g),
                    provider!.Contributions(g.Key, catalog[g.Key].MuscleContributions),
                    NullIfEmpty(provider.ParticipatingWithoutMagnitude(g.Key)), NullIfEmpty(provider.ParticipationUnknown(g.Key))))
                .ToList()).ToList();
            var sets = done.SelectMany(log => log.Sets.Where(s => s.Completed)
                .Select(s => new ProgressSetRow(s.ExerciseId, log.Id, log.PerformedAt, s.WeightKg, s.Repetitions, s.SetNumber, s.SegmentIndex))).ToList();
            return new BlockFacts(block.Sequence, block.PhaseType, block.IsDeload, block.StartWeek, block.Weeks,
                own.Select(s => PrescribedDose(s.PrescriptionJson, stored)).ToList(), performed, sets);
        }).ToList();
        var assisted = await LongitudinalLearning.AssistedExercisesAsync(db, ct);
        return new BlockSummariesView(plan.Id, BlockSummaries.Build(facts, id => catalog.TryGetValue(id, out var e) ? e.NameEs : id, assisted));
    }
}

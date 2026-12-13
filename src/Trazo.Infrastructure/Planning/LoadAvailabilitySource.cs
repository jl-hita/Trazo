using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>What is known about the loads of one user.</summary>
public sealed class LoadBook(Func<string, LoadAvailability> of, Func<string, decimal, bool, bool>? answered = null)
{
    public static LoadBook Empty { get; } = new(_ => LoadAvailability.Unknown);

    public LoadAvailability For(string exerciseId) => of(exerciseId);

    /// <summary>Whether the question about this load was already answered ("I do not know" too) and the answer still counts.</summary>
    public bool Answered(string exerciseId, decimal fromKg, bool heavier) => answered?.Invoke(exerciseId, fromKg, heavier) ?? false;
}

/// <summary>Which loads a user can really put on an exercise. The single place a next weight may come from.</summary>
public interface ILoadAvailabilitySource
{
    Task<LoadBook> ReadAsync(Guid userId, CancellationToken ct);
}

/// <summary>
/// Only what the user answered when asked for the next weight they have, while the answer still counts (see
/// <see cref="LoadAnswers.Current"/>). TRAZO knows no plates, dumbbells, stacks or gyms.
/// </summary>
public sealed class AnsweredLoadAvailability(TrazoDbContext db, TimeProvider clock) : ILoadAvailabilitySource
{
    public async Task<LoadBook> ReadAsync(Guid userId, CancellationToken ct)
    {
        // The workout being registered is read too: what it says counts for what is decided from it.
        var unsaved = db.ChangeTracker.Entries<WorkoutLog>().Where(e => e.State == EntityState.Added && e.Entity.UserId == userId)
            .Select(e => e.Entity).ToList();
        var stored = await db.WorkoutLogs.AsNoTracking().Where(l => l.UserId == userId && l.LoadAnswersJson != null)
            .Select(l => new { l.PlannedSessionId, l.PerformedAt, l.LoggedAt, l.LoadAnswersJson }).ToListAsync(ct);
        var answers = stored
            .Concat(unsaved.Where(l => l.LoadAnswersJson != null)
                .Select(l => new { l.PlannedSessionId, l.PerformedAt, l.LoggedAt, l.LoadAnswersJson }))
            .SelectMany(l => LoadAnswers.Read(l.LoadAnswersJson)
                .Select(a => (Session: l.PlannedSessionId, Dated: new DatedLoadAnswer(a, l.PerformedAt, l.LoggedAt))))
            .ToList();
        if (answers.Count == 0) return LoadBook.Empty;

        var exercises = answers.Select(a => a.Dated.Answer.ExerciseId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var rows = await (from set in db.WorkoutSetLogs.AsNoTracking()
                          join log in db.WorkoutLogs.AsNoTracking() on set.WorkoutLogId equals log.Id
                          where log.UserId == userId && exercises.Contains(set.ExerciseId) && set.Completed && set.SegmentIndex == 0
                          select new { log.Id, log.PlannedSessionId, log.PerformedAt, set.ExerciseId, set.WeightKg }).ToListAsync(ct);
        rows.AddRange(unsaved.SelectMany(l => l.Sets.Where(s => s.Completed && s.SegmentIndex == 0)
            .Select(s => new { l.Id, l.PlannedSessionId, l.PerformedAt, s.ExerciseId, s.WeightKg })));
        var context = await ContextsAsync(rows.Select(r => r.PlannedSessionId).Concat(answers.Select(a => a.Session)), ct);
        var worked = rows.GroupBy(r => (r.Id, r.ExerciseId))
            .Select(g => (g.Key.ExerciseId, g.First().PlannedSessionId, g.First().PerformedAt,
                Load: TrainingExerciseProgressionEngine.MainLoad(
                    g.Select(r => new TrainingExecutedSet("working", r.WeightKg, null, null, true)))))
            .Where(w => w.Load is > 0)
            .Select(w => new WorkedLoad(w.ExerciseId, w.PerformedAt, w.Load!.Value, context(w.PlannedSessionId, w.ExerciseId)));

        var current = LoadAnswers.Current(
                answers.Select(a => a.Dated with { Context = context(a.Session, a.Dated.Answer.ExerciseId) }), worked, clock.GetUtcNow())
            .ToLookup(a => a.Answer.ExerciseId, a => a.Answer, StringComparer.OrdinalIgnoreCase);
        return new LoadBook(
            exercise => LoadAvailability.Answered(current[exercise].Where(a => a.NextKg is not null)
                .Select(a => new NextLoadAnswer(a.FromKg, a.Heavier, a.NextKg!.Value))),
            (exercise, from, heavier) => current[exercise].Any(a => a.FromKg == from && a.Heavier == heavier));
    }

    /// <summary>What each of those sessions asked of an exercise: its repetition range, or a deload.</summary>
    private async Task<Func<Guid, string, string?>> ContextsAsync(IEnumerable<Guid> sessionIds, CancellationToken ct)
    {
        var ids = sessionIds.Distinct().ToList();
        var sessions = await (from session in db.PlannedSessions.AsNoTracking()
                              join block in db.TrainingMesocycles.AsNoTracking() on session.MesocycleId equals block.Id
                              where ids.Contains(session.Id)
                              select new { session.Id, session.PrescriptionJson, block.IsDeload }).ToListAsync(ct);
        var asked = new Dictionary<(Guid, string), string>();
        foreach (var session in sessions)
        {
            var deload = session.IsDeload || PrescriptionJson.IsAdaptationDeload(session.PrescriptionJson);
            foreach (var e in PrescriptionJson.Read(session.PrescriptionJson))
                asked.TryAdd((session.Id, e.ExerciseId.ToLowerInvariant()),
                    deload ? LoadAnswers.Deload : $"{e.MinRepetitions}-{e.MaxRepetitions}");
        }
        return (session, exercise) => asked.GetValueOrDefault((session, exercise.ToLowerInvariant()));
    }
}

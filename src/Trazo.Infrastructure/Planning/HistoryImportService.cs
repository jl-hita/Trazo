using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Planning;

public sealed record ImportExercise(string Name, int Sets, string? ExerciseId);

public sealed record ImportPreview(
    string Source, int Workouts, int Sets, int SkippedSets, int AlreadyImported, DateOnly? From, DateOnly? To, IReadOnlyList<ImportExercise> Exercises);

public sealed record ImportResult(int Workouts, int Sets, int AlreadyImported);

public sealed record ImportedSummary(int Workouts, int Sets, DateOnly? From, DateOnly? To);

/// <summary>What the person chose for a name of the file: a catalog exercise, or (null) to keep the name as it is.</summary>
public sealed record ImportChoice(string Name, string? ExerciseId);

/// <summary>Brings the history of another app (docs/history-import.md).</summary>
public sealed class HistoryImportService(TrazoDbContext db, TimeProvider clock, IUserTimeZone zones)
{
    public async Task<ImportPreview?> PreviewAsync(Guid userId, string text, bool pounds, CancellationToken ct)
    {
        if (HistoryCsv.Parse(text, pounds) is not { } parsed) return null;
        var matcher = await MatcherAsync(ct);
        var (fresh, known) = await SplitAsync(userId, parsed, ct);
        var exercises = fresh.SelectMany(w => w.Workout.Sets).GroupBy(s => s.Exercise, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ImportExercise(g.Key, g.Count(), matcher.Match(g.Key)))
            .OrderBy(e => e.ExerciseId is not null).ThenByDescending(e => e.Sets).ToList();
        return new ImportPreview(parsed.Source, fresh.Count, fresh.Sum(w => w.Workout.Sets.Count), parsed.SkippedSets, known,
            fresh.Count == 0 ? null : DateOnly.FromDateTime(fresh[0].Workout.StartedAt),
            fresh.Count == 0 ? null : DateOnly.FromDateTime(fresh[^1].Workout.StartedAt), exercises);
    }

    /// <returns>Null when the text cannot be read. A name without a choice takes the certain match, if there is one.</returns>
    /// <exception cref="ArgumentException">A choice names an exercise that is not in the catalog.</exception>
    public async Task<ImportResult?> ImportAsync(Guid userId, string text, bool pounds, IReadOnlyList<ImportChoice> choices, CancellationToken ct)
    {
        if (HistoryCsv.Parse(text, pounds) is not { } parsed) return null;
        var matcher = await MatcherAsync(ct);
        var chosen = choices.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last().ExerciseId, StringComparer.OrdinalIgnoreCase);
        var wanted = chosen.Values.OfType<string>().Distinct().ToList();
        if (await db.ExerciseCatalog.CountAsync(e => wanted.Contains(e.Id), ct) != wanted.Count)
            throw new ArgumentException("unknown exercise", nameof(choices));

        var (fresh, known) = await SplitAsync(userId, parsed, ct);
        var zone = await zones.ResolveAsync(userId, ct);
        var now = clock.GetUtcNow();
        var sets = 0;
        foreach (var (workout, key) in fresh)
        {
            var local = DateTime.SpecifyKind(workout.StartedAt, DateTimeKind.Unspecified);
            var performedAt = new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
            if (performedAt > now) continue;
            db.ImportedWorkouts.Add(new ImportedWorkout
            {
                Id = Guid.NewGuid(), UserId = userId, Source = parsed.Source, Key = key, Title = workout.Title, PerformedAt = performedAt, ImportedAt = now,
                Sets = workout.Sets.Select((s, position) => new ImportedSet
                {
                    Id = Guid.NewGuid(), ExerciseName = s.Exercise, Position = position, SetNumber = s.SetNumber, WeightKg = s.WeightKg, Repetitions = s.Repetitions, Rir = s.Rir,
                    ExerciseId = chosen.TryGetValue(s.Exercise, out var id) ? id : matcher.Match(s.Exercise)
                }).ToList()
            });
            sets += workout.Sets.Count;
        }
        var added = db.ChangeTracker.Entries<ImportedWorkout>().Count(e => e.State == EntityState.Added);
        await db.SaveChangesAsync(ct);
        return new ImportResult(added, sets, known);
    }

    public async Task<ImportedSummary> SummaryAsync(Guid userId, CancellationToken ct)
    {
        var times = await db.ImportedWorkouts.AsNoTracking().Where(w => w.UserId == userId).Select(w => w.PerformedAt).ToListAsync(ct);
        if (times.Count == 0) return new ImportedSummary(0, 0, null, null);
        var zone = await zones.ResolveAsync(userId, ct);
        DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime);
        var sets = await db.ImportedSets.CountAsync(s => db.ImportedWorkouts.Any(w => w.Id == s.ImportedWorkoutId && w.UserId == userId), ct);
        return new ImportedSummary(times.Count, sets, Day(times.Min()), Day(times.Max()));
    }

    /// <summary>Removes everything imported; what was logged in TRAZO is not touched.</summary>
    public async Task DeleteAsync(Guid userId, CancellationToken ct)
    {
        await db.ImportedSets.Where(s => db.ImportedWorkouts.Any(w => w.Id == s.ImportedWorkoutId && w.UserId == userId)).ExecuteDeleteAsync(ct);
        await db.ImportedWorkouts.Where(w => w.UserId == userId).ExecuteDeleteAsync(ct);
    }

    private async Task<ExerciseNameMatcher> MatcherAsync(CancellationToken ct)
    {
        var catalog = await db.ExerciseCatalog.AsNoTracking().OrderBy(e => e.Id).Select(e => new { e.Id, e.NameEn, e.NameEs }).ToListAsync(ct);
        return new ExerciseNameMatcher(catalog.Select(e => (e.Id, (IReadOnlyList<string>)[e.NameEn, e.NameEs])));
    }

    /// <summary>The workouts of the file that are not imported yet, oldest first, each with its key, and how many already are.</summary>
    private async Task<(List<(HistoryWorkout Workout, string Key)> Fresh, int Known)> SplitAsync(Guid userId, ParsedHistory parsed, CancellationToken ct)
    {
        var existing = (await db.ImportedWorkouts.AsNoTracking().Where(w => w.UserId == userId).Select(w => w.Key).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var all = parsed.Workouts.Select(w => (Workout: w, Key: Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes($"{parsed.Source}|{w.StartedAt:yyyy-MM-ddTHH:mm:ss}|{w.Title}"))))).ToList();
        var fresh = all.Where(w => !existing.Contains(w.Key)).ToList();
        return (fresh, all.Count - fresh.Count);
    }
}

namespace Trazo.Application.Planning;

// The training journal, the period statistics and the achievements (docs/training-journal.md). Pure and read-only:
// everything is derived from the completed sets the user logged, so nothing is stored and recalculating can never
// unlock anything twice.

/// <summary>One logged set, as the journal reads it.</summary>
public sealed record JournalSet(
    string ExerciseId, int SetNumber, int Segment, decimal? WeightKg, int? Repetitions, decimal? Rir, bool Completed, string? SkippedReason, bool Pain);

/// <summary>One saved workout. <see cref="Day"/> is its date in the user's time zone.</summary>
public sealed record JournalWorkout(
    Guid Id, DateTimeOffset PerformedAt, DateOnly Day, string Title, string Outcome, decimal? SessionRpe, string? Notes, IReadOnlyList<JournalSet> Sets);

/// <param name="Name">In the language of the request.</param>
/// <param name="CountsLoad">True only when a heavier weight means more work done (external load): records and 1RM estimates are only read then.</param>
public sealed record JournalExercise(string Name, bool CountsLoad, int? DumbbellCount = null);

/// <summary>A workout in which the estimated one-repetition maximum of an exercise beat every earlier one.</summary>
public sealed record JournalRecordView(Guid WorkoutId, DateOnly Date, string ExerciseId, string Name, decimal EstimatedOneRepMaxKg, decimal PreviousKg);

public sealed record JournalCardView(
    Guid Id, DateTimeOffset PerformedAt, DateOnly Date, string Title, string Outcome, IReadOnlyList<string> Exercises, int ExerciseCount,
    int Sets, decimal VolumeKg, int Records);

/// <summary>What one exercise of a workout added up to; used for the workout itself and for the earlier one it is compared with.</summary>
public sealed record JournalExerciseTotals(DateOnly Date, decimal TopWeightKg, int RepsAtTop, decimal? EstimatedOneRepMaxKg, decimal VolumeKg, int Sets);

public sealed record JournalSetView(int SetNumber, int Segment, decimal? WeightKg, int? Repetitions, decimal? Rir, bool Completed, string? SkippedReason, bool Pain);

public sealed record JournalExerciseView(
    string ExerciseId, string Name, int? DumbbellCount, IReadOnlyList<JournalSetView> Sets, JournalExerciseTotals Totals,
    JournalExerciseTotals? Previous, bool Record);

public sealed record JournalDetailView(
    JournalCardView Workout, decimal? SessionRpe, string? Notes, IReadOnlyList<JournalExerciseView> Exercises,
    // The last earlier workout made of exactly the same exercises; null when there is none (nothing else is "equivalent").
    JournalCardView? PreviousSame,
    // Sets per muscle of this workout, counted as the weekly volume; null when no muscle model covers it.
    IReadOnlyList<JournalMuscleView>? Muscles = null);

public sealed record JournalMuscleView(string Muscle, decimal Sets);

/// <summary>An exercise of a workout of long ago beside the last time it was done.</summary>
public sealed record JournalThenNowView(string ExerciseId, string Name, JournalExerciseTotals Then, JournalExerciseTotals Now);

public sealed record JournalMemoryView(int MonthsAgo, JournalCardView Workout, IReadOnlyList<JournalThenNowView> Comparisons);

public sealed record JournalView(IReadOnlyList<JournalCardView> Items, string? NextCursor, DateOnly? FirstWorkout, JournalMemoryView? Memory);

public sealed record PeriodTotalsView(int Workouts, int TrainingDays, int Sets, decimal VolumeKg, int Exercises, int Records);

public sealed record PeriodBucketView(DateOnly Start, int Workouts, int Sets, decimal VolumeKg);

public sealed record PeriodExerciseView(
    string ExerciseId, string Name, int Workouts, int Sets, decimal VolumeKg, decimal? BestEstimatedOneRepMaxKg, decimal? PreviousBestEstimatedOneRepMaxKg);

/// <summary>Effective sets of a muscle in the period and in the one before (null without an earlier period).</summary>
public sealed record PeriodMuscleView(string Muscle, decimal Sets, decimal? PreviousSets);

/// <param name="Previous">Null when there is no earlier period with any record to compare with.</param>
/// <param name="PreviousPartial">The history starts inside the earlier period: the comparison is with less than its whole length.</param>
/// <param name="InProgress">A calendar week, month or year that has not ended: the earlier one is cut to the same number of days.</param>
/// <param name="BucketDays">1 (days), 7 (weeks) or 30 (calendar months).</param>
/// <param name="MuscleWorkoutsNotCounted">Workouts of the period whose engine configuration cannot be resolved: they count nothing per muscle.</param>
public sealed record PeriodStatsView(
    string Period, DateOnly From, DateOnly To, DateOnly? PreviousFrom, DateOnly? PreviousTo, bool InProgress, bool PreviousPartial,
    DateOnly? FirstWorkout, PeriodTotalsView Current, PeriodTotalsView? Previous, int BucketDays, IReadOnlyList<PeriodBucketView> Buckets,
    IReadOnlyList<PeriodMuscleView> Muscles, int MuscleWorkoutsNotCounted, IReadOnlyList<PeriodExerciseView> Exercises,
    IReadOnlyList<JournalRecordView> Records, DateOnly? BusiestMonth);

/// <param name="Current">How far the user is, never more than <see cref="Target"/>.</param>
/// <param name="Detail">The exercise of a mastery achievement.</param>
public sealed record AchievementView(string Id, string Category, decimal Target, decimal Current, DateOnly? UnlockedOn, string? Detail = null);

public sealed record ProfileExerciseView(string ExerciseId, string Name, int Workouts);

public sealed record AchievementsView(
    DateOnly? FirstWorkout, int Workouts, int TrainingDays, int ActiveWeeks, int Sets, decimal VolumeKg, int Records,
    IReadOnlyList<ProfileExerciseView> FavouriteExercises, IReadOnlyList<AchievementView> Achievements);

/// <summary>The window of a statistics request and the one it is compared with.</summary>
public sealed record PeriodWindow(string Period, DateOnly From, DateOnly To, DateOnly? PreviousFrom, DateOnly? PreviousTo, bool InProgress)
{
    public static readonly IReadOnlyList<string> Periods = ["30d", "90d", "6m", "12m", "all", "week", "month", "year"];

    /// <summary>
    /// Rolling periods end today and are compared with the same length just before. Calendar ones (week, month, year) are
    /// the one holding <paramref name="anchor"/>, compared with the one before, cut to the same days while it is running.
    /// Null for an unknown period.
    /// </summary>
    public static PeriodWindow? Of(string period, DateOnly today, DateOnly? anchor, DateOnly? firstWorkout)
    {
        PeriodWindow Rolling(DateOnly from, DateOnly previousFrom) => new(period, from, today, previousFrom, from.AddDays(-1), false);

        PeriodWindow Calendar(DateOnly from, DateOnly to, DateOnly previousFrom)
        {
            var running = today >= from && today < to;
            var previousTo = from.AddDays(-1);
            if (running)
            {
                var cut = previousFrom.AddDays(today.DayNumber - from.DayNumber);
                if (cut < previousTo) previousTo = cut;
            }
            return new(period, from, running ? today : to, previousFrom, previousTo, running);
        }

        var day = anchor is { } a && a < today ? a : today;
        switch (period)
        {
            case "30d": return Rolling(today.AddDays(-29), today.AddDays(-59));
            case "90d": return Rolling(today.AddDays(-89), today.AddDays(-179));
            case "6m": return Rolling(today.AddMonths(-6).AddDays(1), today.AddMonths(-12).AddDays(1));
            case "12m": return Rolling(today.AddMonths(-12).AddDays(1), today.AddMonths(-24).AddDays(1));
            case "all": return new(period, firstWorkout ?? today, today, null, null, false);
            case "week":
                var monday = ProgressCalculator.WeekStart(day);
                return Calendar(monday, monday.AddDays(6), monday.AddDays(-7));
            case "month":
                var month = new DateOnly(day.Year, day.Month, 1);
                return Calendar(month, month.AddMonths(1).AddDays(-1), month.AddMonths(-1));
            case "year":
                var year = new DateOnly(day.Year, 1, 1);
                return Calendar(year, year.AddYears(1).AddDays(-1), year.AddYears(-1));
            default: return null;
        }
    }
}

public static class TrainingJournalCalculator
{
    public const int MaximumCards = 62;
    private const int CardExerciseNames = 4;
    private const int TopExercises = 10;
    private const int MemoryWindowDays = 3;

    /// <summary>Every workout with at least one completed set, oldest first, with what each one beat.</summary>
    public sealed record History(
        IReadOnlyList<JournalWorkout> Workouts, IReadOnlyDictionary<string, JournalExercise> Exercises, IReadOnlyList<JournalRecordView> Records)
    {
        public DateOnly? FirstWorkout => Workouts.Count == 0 ? null : Workouts.Min(w => w.Day);
        public JournalExercise Of(string id) => Exercises.TryGetValue(id, out var found) ? found : new JournalExercise(id, false);
        internal Dictionary<Guid, int> RecordCounts { get; } = Records.GroupBy(r => r.WorkoutId).ToDictionary(g => g.Key, g => g.Count());
    }

    public static History Build(IReadOnlyList<JournalWorkout> workouts, IReadOnlyDictionary<string, JournalExercise> exercises)
    {
        var done = workouts.Where(w => w.Sets.Any(s => s.Completed)).OrderBy(w => w.PerformedAt).ThenBy(w => w.Id).ToList();
        var best = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var records = new List<JournalRecordView>();
        foreach (var workout in done)
            foreach (var group in workout.Sets.Where(s => s.Completed).GroupBy(s => s.ExerciseId))
            {
                if (!exercises.TryGetValue(group.Key, out var exercise) || !exercise.CountsLoad) continue;
                if (Estimate(group) is not { } value) continue;
                if (best.TryGetValue(group.Key, out var earlier))
                {
                    if (value <= earlier) continue;
                    records.Add(new JournalRecordView(workout.Id, workout.Day, group.Key, exercise.Name, value, earlier));
                }
                best[group.Key] = value;
            }
        return new History(done, exercises, records);
    }

    private static decimal? Estimate(IEnumerable<JournalSet> sets)
    {
        decimal? best = null;
        foreach (var set in sets)
            if (set is { Completed: true, Segment: 0, WeightKg: { } weight, Repetitions: { } reps }
                && ProgressCalculator.EstimatedOneRepMax(weight, reps) is { } value && (best is null || value > best))
                best = value;
        return best;
    }

    // Tonnage exactly as logged and sets without their segments: the same two readings as the progress tab.
    private static decimal Volume(IEnumerable<JournalSet> sets) =>
        sets.Where(s => s.Completed && s.WeightKg is > 0 && s.Repetitions is > 0).Sum(s => s.WeightKg!.Value * s.Repetitions!.Value);

    private static int SetCount(IEnumerable<JournalSet> sets) => sets.Count(s => s.Completed && s.Segment == 0);

    private static JournalExerciseTotals Totals(History history, JournalWorkout workout, string exerciseId)
    {
        var main = workout.Sets.Where(s => s.ExerciseId == exerciseId && s.Completed && s.Segment == 0).ToList();
        var loaded = main.Where(s => s.WeightKg is > 0).ToList();
        var top = loaded.Count == 0 ? 0m : loaded.Max(s => s.WeightKg!.Value);
        var reps = (loaded.Count == 0 ? main : loaded.Where(s => s.WeightKg == top)).Select(s => s.Repetitions ?? 0).DefaultIfEmpty(0).Max();
        return new JournalExerciseTotals(
            workout.Day, top, reps, history.Of(exerciseId).CountsLoad ? Estimate(main) : null,
            Math.Round(Volume(workout.Sets.Where(s => s.ExerciseId == exerciseId)), 0), main.Count);
    }

    private static IEnumerable<string> DoneExercises(JournalWorkout workout) =>
        workout.Sets.Where(s => s.Completed).Select(s => s.ExerciseId).Distinct();

    private static JournalCardView Card(History history, JournalWorkout workout)
    {
        var ids = DoneExercises(workout).ToList();
        return new JournalCardView(
            workout.Id, workout.PerformedAt, workout.Day, workout.Title, workout.Outcome,
            ids.Take(CardExerciseNames).Select(id => history.Of(id).Name).ToList(), ids.Count,
            SetCount(workout.Sets), Math.Round(Volume(workout.Sets), 0), history.RecordCounts.GetValueOrDefault(workout.Id));
    }

    // ---------------------------------------------------------------- journal

    /// <summary>A page of the journal, newest first. The cursor is the last workout of the previous page.</summary>
    public static JournalView Journal(History history, DateOnly today, int take, string? cursor, DateOnly? from, DateOnly? to)
    {
        take = Math.Clamp(take, 1, MaximumCards);
        var after = ParseCursor(cursor);
        var page = history.Workouts.Reverse()
            .Where(w => (from is null || w.Day >= from) && (to is null || w.Day <= to))
            .Where(w => after is not { } c || w.PerformedAt.UtcTicks < c.Ticks
                || (w.PerformedAt.UtcTicks == c.Ticks && w.Id.CompareTo(c.Id) < 0))
            .Take(take + 1).ToList();
        var next = page.Count > take ? $"{page[take - 1].PerformedAt.UtcTicks}_{page[take - 1].Id:N}" : null;
        var memory = after is null && from is null && to is null ? Memory(history, today) : null;
        return new JournalView(page.Take(take).Select(w => Card(history, w)).ToList(), next, history.FirstWorkout, memory);
    }

    private static (long Ticks, Guid Id)? ParseCursor(string? cursor)
    {
        var parts = cursor?.Split('_');
        return parts is [var ticks, var id] && long.TryParse(ticks, out var t) && Guid.TryParse(id, out var g) ? (t, g) : null;
    }

    /// <summary>The workout closest to a year ago (else six months ago), with what its exercises look like now.</summary>
    private static JournalMemoryView? Memory(History history, DateOnly today)
    {
        foreach (var months in new[] { 12, 6 })
        {
            var day = today.AddMonths(-months);
            var then = history.Workouts
                .Where(w => Math.Abs(w.Day.DayNumber - day.DayNumber) <= MemoryWindowDays)
                .OrderBy(w => Math.Abs(w.Day.DayNumber - day.DayNumber)).FirstOrDefault();
            if (then is null) continue;
            var comparisons = new List<JournalThenNowView>();
            foreach (var id in DoneExercises(then))
            {
                var last = history.Workouts.Last(w => w.Sets.Any(s => s.Completed && s.ExerciseId == id));
                if (last.Id == then.Id) continue;
                comparisons.Add(new JournalThenNowView(id, history.Of(id).Name, Totals(history, then, id), Totals(history, last, id)));
            }
            return new JournalMemoryView(months, Card(history, then), comparisons);
        }
        return null;
    }

    public static JournalDetailView? Detail(History history, Guid workoutId)
    {
        var index = history.Workouts.ToList().FindIndex(w => w.Id == workoutId);
        if (index < 0) return null;
        var workout = history.Workouts[index];
        var earlier = history.Workouts.Take(index).Reverse().ToList();
        var records = history.Records.Where(r => r.WorkoutId == workoutId).Select(r => r.ExerciseId).ToHashSet();
        var exercises = workout.Sets.Select(s => s.ExerciseId).Distinct().Select(id =>
        {
            var previous = earlier.FirstOrDefault(w => w.Sets.Any(s => s.Completed && s.ExerciseId == id));
            var info = history.Of(id);
            return new JournalExerciseView(
                id, info.Name, info.DumbbellCount,
                workout.Sets.Where(s => s.ExerciseId == id).OrderBy(s => s.SetNumber).ThenBy(s => s.Segment)
                    .Select(s => new JournalSetView(s.SetNumber, s.Segment, s.WeightKg, s.Repetitions, s.Rir, s.Completed, s.SkippedReason, s.Pain)).ToList(),
                Totals(history, workout, id), previous is null ? null : Totals(history, previous, id), records.Contains(id));
        }).ToList();
        var same = DoneExercises(workout).ToHashSet();
        var twin = earlier.FirstOrDefault(w => same.SetEquals(DoneExercises(w)));
        return new JournalDetailView(Card(history, workout), workout.SessionRpe, workout.Notes, exercises, twin is null ? null : Card(history, twin));
    }

    // ---------------------------------------------------------------- period statistics

    private static List<JournalWorkout> Between(History history, DateOnly from, DateOnly to) =>
        history.Workouts.Where(w => w.Day >= from && w.Day <= to).ToList();

    private static PeriodTotalsView PeriodTotals(History history, IReadOnlyList<JournalWorkout> workouts) => new(
        workouts.Count, workouts.Select(w => w.Day).Distinct().Count(), workouts.Sum(w => SetCount(w.Sets)),
        Math.Round(workouts.Sum(w => Volume(w.Sets)), 0), workouts.SelectMany(DoneExercises).Distinct().Count(),
        workouts.Sum(w => history.RecordCounts.GetValueOrDefault(w.Id)));

    /// <param name="muscleSets">Effective sets per muscle of one workout, or null when its configuration cannot be resolved.</param>
    public static PeriodStatsView Stats(History history, PeriodWindow window, Func<JournalWorkout, IReadOnlyDictionary<string, decimal>?> muscleSets)
    {
        var first = history.FirstWorkout;
        var current = Between(history, window.From, window.To);
        var comparable = window.PreviousFrom is not null && first is not null && first <= window.PreviousTo;
        var previous = comparable ? Between(history, window.PreviousFrom!.Value, window.PreviousTo!.Value) : null;

        (Dictionary<string, decimal> Sets, int NotCounted) Muscles(IEnumerable<JournalWorkout> workouts)
        {
            var total = new Dictionary<string, decimal>(StringComparer.Ordinal);
            var notCounted = 0;
            foreach (var workout in workouts)
            {
                if (muscleSets(workout) is not { } sets) { notCounted++; continue; }
                foreach (var (muscle, amount) in sets) total[muscle] = total.GetValueOrDefault(muscle) + amount;
            }
            return (total, notCounted);
        }

        var now = Muscles(current);
        var before = previous is null ? null : Muscles(previous).Sets;
        var muscles = now.Sets.Keys.Union(before?.Keys ?? Enumerable.Empty<string>())
            .Select(m => new PeriodMuscleView(m, now.Sets.GetValueOrDefault(m), before?.GetValueOrDefault(m)))
            .OrderByDescending(m => m.Sets).ThenBy(m => m.Muscle, StringComparer.Ordinal).ToList();

        var exercises = current.SelectMany(w => DoneExercises(w).Select(id => (Id: id, Workout: w)))
            .GroupBy(x => x.Id)
            .Select(g =>
            {
                var sets = g.SelectMany(x => x.Workout.Sets.Where(s => s.ExerciseId == g.Key)).ToList();
                var info = history.Of(g.Key);
                return new PeriodExerciseView(
                    g.Key, info.Name, g.Count(), SetCount(sets), Math.Round(Volume(sets), 0), info.CountsLoad ? Estimate(sets) : null,
                    info.CountsLoad && previous is not null ? Estimate(previous.SelectMany(w => w.Sets).Where(s => s.ExerciseId == g.Key)) : null);
            })
            .OrderByDescending(e => e.Workouts).ThenByDescending(e => e.Sets).ThenBy(e => e.Name, StringComparer.Ordinal)
            .Take(TopExercises).ToList();

        var span = window.To.DayNumber - window.From.DayNumber + 1;
        var bucketDays = span <= 31 ? 1 : span <= 184 ? 7 : 30;
        DateOnly BucketOf(DateOnly day) => bucketDays switch
        {
            1 => day, 7 => ProgressCalculator.WeekStart(day), _ => new DateOnly(day.Year, day.Month, 1)
        };
        var grouped = current.GroupBy(w => BucketOf(w.Day)).ToDictionary(g => g.Key, g => g.ToList());
        var buckets = new List<PeriodBucketView>();
        for (var start = BucketOf(window.From); start <= window.To; start = bucketDays == 30 ? start.AddMonths(1) : start.AddDays(bucketDays))
        {
            var inside = grouped.GetValueOrDefault(start) ?? [];
            buckets.Add(new PeriodBucketView(start, inside.Count, inside.Sum(w => SetCount(w.Sets)), Math.Round(inside.Sum(w => Volume(w.Sets)), 0)));
        }

        var ids = current.Select(w => w.Id).ToHashSet();
        var busiest = current.GroupBy(w => new DateOnly(w.Day.Year, w.Day.Month, 1))
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => (DateOnly?)g.Key).FirstOrDefault();
        return new PeriodStatsView(
            window.Period, window.From, window.To, comparable ? window.PreviousFrom : null, comparable ? window.PreviousTo : null,
            window.InProgress, comparable && first > window.PreviousFrom, first, PeriodTotals(history, current),
            previous is null ? null : PeriodTotals(history, previous), bucketDays, buckets, muscles, now.NotCounted, exercises,
            history.Records.Where(r => ids.Contains(r.WorkoutId)).Reverse().ToList(), span > 31 ? busiest : null);
    }

    // ---------------------------------------------------------------- achievements

    private static readonly decimal[] DayTargets = [1, 10, 25, 50, 100, 200, 300, 500];
    private static readonly decimal[] RecordTargets = [1, 10, 25, 50, 100];
    private static readonly decimal[] VolumeTargets = [10_000, 50_000, 100_000, 250_000, 500_000, 1_000_000];
    private static readonly decimal[] SetTargets = [100, 500, 1_000, 2_500, 5_000];
    private static readonly decimal[] WeekTargets = [4, 12, 26, 52, 104];
    private static readonly decimal[] MasteryTargets = [10, 25, 50, 100];
    private static readonly decimal[] YearTargets = [1, 2, 3, 5];

    /// <summary>
    /// Milestones of the whole history, each with the day it was first reached. They only count what accumulates: training
    /// days (never two workouts of one day), weeks with any training (not consecutive ones: resting never breaks
    /// anything) and totals. Nothing rewards training more than planned.
    /// </summary>
    public static AchievementsView Achievements(History history)
    {
        var achievements = new List<AchievementView>();
        var first = history.FirstWorkout;

        // Walks a running total in the order it grew and notes the day each target was first met.
        void Ladder(string category, decimal[] targets, IEnumerable<(DateOnly Day, decimal Total)> steps, string? detail = null)
        {
            var reached = new DateOnly?[targets.Length];
            var total = 0m;
            foreach (var (day, value) in steps)
            {
                total = value;
                for (var i = 0; i < targets.Length; i++)
                    if (reached[i] is null && value >= targets[i]) reached[i] = day;
            }
            for (var i = 0; i < targets.Length; i++)
                achievements.Add(new AchievementView($"{category}-{targets[i]:0}", category, targets[i], Math.Min(total, targets[i]), reached[i], detail));
        }

        IEnumerable<(DateOnly, decimal)> Running(IEnumerable<(DateOnly Day, decimal Amount)> amounts)
        {
            var total = 0m;
            foreach (var (day, amount) in amounts) yield return (day, total += amount);
        }

        var days = history.Workouts.Select(w => w.Day).Distinct().OrderBy(d => d).ToList();
        var weeks = days.Select(ProgressCalculator.WeekStart).ToList();
        Ladder("days", DayTargets, days.Select((d, i) => (d, (decimal)(i + 1))));
        var seenWeeks = new HashSet<DateOnly>();
        Ladder("weeks", WeekTargets, days.Select((d, i) => { seenWeeks.Add(weeks[i]); return (d, (decimal)seenWeeks.Count); }).ToList());
        Ladder("records", RecordTargets, history.Records.Select((r, i) => (r.Date, (decimal)(i + 1))));
        Ladder("volume", VolumeTargets, Running(history.Workouts.Select(w => (w.Day, Volume(w.Sets)))).ToList());
        Ladder("sets", SetTargets, Running(history.Workouts.Select(w => (w.Day, (decimal)SetCount(w.Sets)))).ToList());

        // The exercise done on the most days.
        var favourites = history.Workouts.SelectMany(w => DoneExercises(w).Select(id => (Id: id, w.Day))).Distinct()
            .GroupBy(x => x.Id)
            .Select(g => (Id: g.Key, Days: g.Select(x => x.Day).OrderBy(d => d).ToList()))
            .OrderByDescending(g => g.Days.Count).ThenBy(g => history.Of(g.Id).Name, StringComparer.Ordinal).ToList();
        var lead = favourites.Count == 0 ? default : favourites[0];
        Ladder("mastery", MasteryTargets, (lead.Days ?? []).Select((d, i) => (d, (decimal)(i + 1))),
            lead.Id is null ? null : history.Of(lead.Id).Name);

        // An anniversary is a workout done that many years after the first one.
        Ladder("years", YearTargets, days.Select(d => (d, (decimal)FullYears(first!.Value, d))));

        return new AchievementsView(
            first, history.Workouts.Count, days.Count, seenWeeks.Count, history.Workouts.Sum(w => SetCount(w.Sets)),
            Math.Round(history.Workouts.Sum(w => Volume(w.Sets)), 0), history.Records.Count,
            favourites.Take(3).Select(f => new ProfileExerciseView(f.Id, history.Of(f.Id).Name, f.Days.Count)).ToList(), achievements);
    }

    private static int FullYears(DateOnly from, DateOnly to)
    {
        var years = to.Year - from.Year;
        return from.AddYears(years) > to ? years - 1 : years;
    }
}

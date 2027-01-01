using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Application.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>The pure side of the journal, the period statistics and the achievements.</summary>
public sealed class TrainingJournalCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 16); // a Monday

    private static readonly Dictionary<string, JournalExercise> Exercises = new()
    {
        ["bench"] = new("Bench press", true),
        ["assisted"] = new("Assisted pull-up", false),
    };

    private static JournalSet Set(string exercise = "bench", decimal? kg = 100, int reps = 5, int number = 1, int segment = 0, bool completed = true) =>
        new(exercise, number, segment, kg, reps, 2, completed, null, false);

    private static JournalWorkout Workout(DateOnly day, params JournalSet[] sets) =>
        new(Guid.NewGuid(), new DateTimeOffset(day.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero), day, "Push", "Completed", null, null, sets);

    private static TrainingJournalCalculator.History Build(params JournalWorkout[] workouts) => TrainingJournalCalculator.Build(workouts, Exercises);

    [Fact]
    public void ARecordBeatsEveryEarlierWorkout_TheFirstOneIsNone()
    {
        var history = Build(Workout(Today.AddDays(-14), Set(kg: 100)), Workout(Today.AddDays(-7), Set(kg: 95)), Workout(Today, Set(kg: 105)));
        var record = Assert.Single(history.Records);
        Assert.Equal(Today, record.Date);
        Assert.True(record.EstimatedOneRepMaxKg > record.PreviousKg);
    }

    [Fact]
    public void WhereMoreWeightIsNotMoreWork_ThereAreNoRecordsNorEstimates()
    {
        var history = Build(Workout(Today.AddDays(-7), Set("assisted", 20)), Workout(Today, Set("assisted", 40)));
        Assert.Empty(history.Records);
        var detail = TrainingJournalCalculator.Detail(history, history.Workouts[1].Id)!;
        Assert.Null(detail.Exercises[0].Totals.EstimatedOneRepMaxKg);
    }

    [Fact]
    public void AWorkoutWithNothingCompletedIsNotAWorkout_AndSegmentsAreNotSets()
    {
        var history = Build(
            Workout(Today.AddDays(-1), Set(completed: false)),
            Workout(Today, Set(), Set(kg: 80, segment: 1)));
        var card = Assert.Single(TrainingJournalCalculator.Journal(history, Today, 20, null, null, null).Items);
        Assert.Equal(1, card.Sets);
        Assert.Equal(900, card.VolumeKg); // 100x5 + 80x5, everything lifted
    }

    [Fact]
    public void TheJournalPagesNewestFirst_WithoutRepeatingOrSkipping()
    {
        var history = Build(Enumerable.Range(0, 7).Select(i => Workout(Today.AddDays(-i), Set())).ToArray());
        var seen = new List<DateOnly>();
        string? cursor = null;
        do
        {
            var page = TrainingJournalCalculator.Journal(history, Today, 3, cursor, null, null);
            seen.AddRange(page.Items.Select(c => c.Date));
            cursor = page.NextCursor;
        } while (cursor is not null);
        Assert.Equal(Enumerable.Range(0, 7).Select(i => Today.AddDays(-i)), seen);
    }

    [Fact]
    public void OnThisDayShowsTheWorkoutOfAYearAgoBesideTheLatestOne()
    {
        var history = Build(Workout(Today.AddYears(-1).AddDays(2), Set(kg: 60)), Workout(Today.AddDays(-3), Set(kg: 80)));
        var memory = TrainingJournalCalculator.Journal(history, Today, 20, null, null, null).Memory!;
        Assert.Equal(12, memory.MonthsAgo);
        var comparison = Assert.Single(memory.Comparisons);
        Assert.Equal((60m, 80m), (comparison.Then.TopWeightKg, comparison.Now.TopWeightKg));
    }

    [Fact]
    public void TheEquivalentWorkoutIsTheOneWithTheSameExercises()
    {
        var history = Build(
            Workout(Today.AddDays(-14), Set()), Workout(Today.AddDays(-7), Set(), Set("assisted", 20)), Workout(Today, Set()));
        var detail = TrainingJournalCalculator.Detail(history, history.Workouts[2].Id)!;
        Assert.Equal(history.Workouts[0].Id, detail.PreviousSame!.Id);
        // The exercise is compared with the last time it was done, whatever else that day held.
        Assert.Equal(Today.AddDays(-7), detail.Exercises[0].Previous!.Date);
        Assert.Null(TrainingJournalCalculator.Detail(history, Guid.NewGuid()));
    }

    [Theory]
    [InlineData("30d", "2026-10-18", "2026-09-18", "2026-10-17")]
    [InlineData("90d", "2026-08-19", "2026-05-21", "2026-08-18")]
    [InlineData("12m", "2025-11-17", "2024-11-17", "2025-11-16")]
    [InlineData("month", "2026-11-01", "2026-10-01", "2026-10-16")] // running: the same sixteen days of October
    [InlineData("week", "2026-11-16", "2026-11-09", "2026-11-09")]
    public void EveryPeriodIsComparedWithAnEquivalentOne(string period, string from, string previousFrom, string previousTo)
    {
        var window = PeriodWindow.Of(period, Today, null, Today.AddYears(-3))!;
        Assert.Equal((DateOnly.Parse(from), Today, DateOnly.Parse(previousFrom), DateOnly.Parse(previousTo)),
            (window.From, window.To, window.PreviousFrom!.Value, window.PreviousTo!.Value));
    }

    [Fact]
    public void AFinishedCalendarPeriodIsWhole_AndAnUnknownOneIsNothing()
    {
        var window = PeriodWindow.Of("year", Today, new DateOnly(2025, 3, 1), null)!;
        Assert.Equal((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), new DateOnly(2024, 12, 31), false),
            (window.From, window.To, window.PreviousTo!.Value, window.InProgress));
        Assert.Null(PeriodWindow.Of("fortnight", Today, null, null));
    }

    [Fact]
    public void StatisticsSayWhenThereIsNothingToCompareWith()
    {
        var recent = Build(Workout(Today.AddDays(-2), Set()));
        var stats = TrainingJournalCalculator.Stats(recent, PeriodWindow.Of("30d", Today, null, recent.FirstWorkout)!, _ => null);
        Assert.Null(stats.Previous);
        Assert.Null(stats.PreviousFrom);
        Assert.Equal(1, stats.MuscleWorkoutsNotCounted);
        Assert.Equal(30, stats.Buckets.Count);
        Assert.Equal(1, stats.Buckets.Sum(b => b.Workouts));

        var partial = Build(Workout(Today.AddDays(-35), Set(kg: 90)), Workout(Today.AddDays(-2), Set()));
        var compared = TrainingJournalCalculator.Stats(partial, PeriodWindow.Of("30d", Today, null, partial.FirstWorkout)!,
            _ => new Dictionary<string, decimal> { ["Chest"] = 1m });
        Assert.True(compared.PreviousPartial);
        Assert.Equal(1, compared.Previous!.Workouts);
        Assert.Equal(1, compared.Current.Records);
        Assert.Equal((1m, 1m), (compared.Muscles[0].Sets, compared.Muscles[0].PreviousSets!.Value));
        Assert.True(compared.Exercises[0].BestEstimatedOneRepMaxKg > compared.Exercises[0].PreviousBestEstimatedOneRepMaxKg);
    }

    [Theory]
    [InlineData("12m", 30)]
    [InlineData("90d", 7)]
    public void LongPeriodsAreDrawnInWeeksOrMonths(string period, int days)
    {
        var history = Build(Workout(Today.AddDays(-20), Set()), Workout(Today, Set()));
        var stats = TrainingJournalCalculator.Stats(history, PeriodWindow.Of(period, Today, null, history.FirstWorkout)!, _ => null);
        Assert.Equal(days, stats.BucketDays);
        Assert.Equal(2, stats.Buckets.Sum(b => b.Workouts));
    }

    [Fact]
    public void AchievementsKeepTheDayTheyWereReached_AndTwoWorkoutsOfOneDayCountOnce()
    {
        var first = new DateOnly(2025, 1, 6);
        var workouts = Enumerable.Range(0, 12).Select(i => Workout(first.AddDays(7 * i), Set())).ToList();
        workouts.Add(Workout(first, Set()));
        var achievements = TrainingJournalCalculator.Achievements(Build(workouts.ToArray()));
        AchievementView Of(string id) => achievements.Achievements.Single(a => a.Id == id);

        Assert.Equal((13, 12, 12), (achievements.Workouts, achievements.TrainingDays, achievements.ActiveWeeks));
        Assert.Equal(first, Of("days-1").UnlockedOn);
        Assert.Equal(first.AddDays(63), Of("days-10").UnlockedOn);
        Assert.Null(Of("days-25").UnlockedOn);
        Assert.Equal(12, Of("days-25").Current);
        Assert.Equal("Bench press", Of("mastery-10").Detail);
        Assert.Null(Of("years-1").UnlockedOn);

        // Nothing is stored: asking again, or after training more, never moves a date that was already reached.
        var later = TrainingJournalCalculator.Achievements(Build([.. workouts, Workout(first.AddYears(1), Set())]));
        Assert.Equal(Of("days-10").UnlockedOn, later.Achievements.Single(a => a.Id == "days-10").UnlockedOn);
        Assert.Equal(first.AddYears(1), later.Achievements.Single(a => a.Id == "years-1").UnlockedOn);
        Assert.Equal(later.Achievements.Count, later.Achievements.Select(a => a.Id).Distinct().Count());
    }

    [Fact]
    public void AnEmptyHistoryHasNothingToShow()
    {
        var history = Build();
        var achievements = TrainingJournalCalculator.Achievements(history);
        Assert.All(achievements.Achievements, a => Assert.Null(a.UnlockedOn));
        var stats = TrainingJournalCalculator.Stats(history, PeriodWindow.Of("all", Today, null, null)!, _ => null);
        Assert.Equal(0, stats.Current.Workouts);
        Assert.Empty(TrainingJournalCalculator.Journal(history, Today, 20, null, null, null).Items);
    }
}

/// <summary>The same through the API, over workouts logged as the app logs them; free accounts read their own history.</summary>
public sealed class TrainingJournalApiTests() : PlansApiBase(enforced: false)
{
    private static async Task<(HttpClient Client, string SessionTitle)> LogOneAsync(PlansApiBase api, HttpClient client)
    {
        var block = await JsonAsync(await client.GetAsync("/api/v1/plans/current/block"));
        var session = block.GetProperty("weeks")[0].GetProperty("sessions")[0];
        var body = new { outcome = "Completed", sets = CompleteSets(session) };
        var response = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (client, session.GetProperty("title").GetString()!);
    }

    private static object Profile() => new
    {
        goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 8,
        trainingDays = new[] { "Monday", "Thursday" }, maxSessionMinutes = 60,
        availableEquipment = new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar" },
        excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>()
    };

    [Fact]
    public async Task ALoggedWorkoutShowsInTheJournalTheStatisticsAndTheProfile()
    {
        var (_, client, _) = await StartPlanAsync("journal@example.com", Profile());
        var (_, title) = await LogOneAsync(this, client);

        var journal = await JsonAsync(await client.GetAsync("/api/v1/plans/journal"));
        var card = journal.GetProperty("items")[0];
        Assert.Equal(title, card.GetProperty("title").GetString());
        Assert.True(card.GetProperty("sets").GetInt32() > 0);

        var detail = await JsonAsync(await client.GetAsync($"/api/v1/plans/journal/{card.GetProperty("id").GetString()}"));
        Assert.True(detail.GetProperty("exercises").GetArrayLength() > 0);
        // The muscles of one workout are counted as the week's: with a single workout both say the same.
        var muscles = detail.GetProperty("muscles").EnumerateArray()
            .ToDictionary(m => m.GetProperty("muscle").GetString()!, m => m.GetProperty("sets").GetDecimal());
        Assert.NotEmpty(muscles);
        var progress = await JsonAsync(await client.GetAsync("/api/v1/plans/progress"));
        var week = progress.GetProperty("muscles").EnumerateArray()
            .ToDictionary(m => m.GetProperty("muscle").GetString()!, m => m.GetProperty("setsByWeek").EnumerateArray().Sum(s => s.GetDecimal()));
        Assert.All(muscles, m => Assert.Equal(week[m.Key], m.Value));

        var stats = await JsonAsync(await client.GetAsync("/api/v1/plans/statistics?period=90d"));
        Assert.Equal(1, stats.GetProperty("current").GetProperty("workouts").GetInt32());
        Assert.True(stats.GetProperty("muscles").GetArrayLength() > 0);
        Assert.Equal(JsonValueKind.Null, stats.GetProperty("previous").ValueKind);

        var achievements = await JsonAsync(await client.GetAsync("/api/v1/plans/achievements"));
        Assert.Equal(1, achievements.GetProperty("trainingDays").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/plans/statistics?period=decade")).StatusCode);
    }

    [Fact]
    public async Task NobodyElseReadsAWorkout_AndNothingIsReadWithoutSigningIn()
    {
        var (_, owner, _) = await StartPlanAsync("owner@example.com", Profile());
        await LogOneAsync(this, owner);
        var id = (await JsonAsync(await owner.GetAsync("/api/v1/plans/journal"))).GetProperty("items")[0].GetProperty("id").GetString();

        var (_, other, _) = await StartPlanAsync("other@example.com", Profile());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/plans/journal/{id}")).StatusCode);
        Assert.Equal(0, (await JsonAsync(await other.GetAsync("/api/v1/plans/journal"))).GetProperty("items").GetArrayLength());

        var anonymous = _factory.CreateClient();
        foreach (var path in new[] { "journal", $"journal/{id}", "statistics", "achievements" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/plans/{path}")).StatusCode);
    }
}

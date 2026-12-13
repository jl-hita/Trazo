using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The application as it runs: nobody's plates, dumbbells or stacks are known, so no weight that was not lifted is ever shown or
/// written (INC-089). Everything is driven through the API.
/// </summary>
public abstract class NoInventedLoadsScenarios(bool enforced) : PlansApiBase(enforced)
{
    protected override bool DeclaresLoads => false;

    private sealed record Started(Guid UserId, HttpClient Client, Guid SessionId, string Exercise, int Max);

    private async Task<Started> StartAsync(bool premium = true)
    {
        var user = await AddUserAsync("ana@example.com", subscribed: true);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", Profile());
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        // Without Premium a generated plan is locked: what is left to read is a plan of their own.
        if (!premium) await LapseToAManualPlanAsync(user.Id);
        var session = week.GetProperty("sessions")[0];
        var exercise = session.GetProperty("exercises")[0];
        return new(user.Id, client, session.GetProperty("id").GetGuid(), exercise.GetProperty("exerciseId").GetString()!,
            exercise.GetProperty("maxRepetitions").GetInt32());
    }

    private async Task LapseToAManualPlanAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        db.RemoveRange(await db.Subscriptions.Where(s => s.UserId == userId).ToListAsync());
        foreach (var plan in await db.TrainingPlans.Where(p => p.UserId == userId).ToListAsync()) plan.Origin = TrainingPlanOrigin.Manual;
        await db.SaveChangesAsync();
    }

    private async Task SeedAsync(
        Started plan, int daysAgo, int fromEnd, decimal kg, int? reps = null, IReadOnlyList<LoadAnswer>? answers = null,
        string recovery = "Good")
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var row = await db.TrainingPlans.SingleAsync(p => p.UserId == plan.UserId);
        var session = (await db.PlannedSessions.Where(s => s.PlanId == row.Id).OrderByDescending(s => s.SequenceIndex).ToListAsync())[fromEnd];
        session.PrescriptionJson = (await db.PlannedSessions.AsNoTracking().SingleAsync(s => s.Id == plan.SessionId)).PrescriptionJson;
        var at = Now.AddDays(-daysAgo);
        var log = new WorkoutLog
        {
            Id = Guid.NewGuid(), UserId = plan.UserId, PlanId = row.Id, PlannedSessionId = session.Id, LoggedAt = at, PerformedAt = at,
            PerformedOn = DateOnly.FromDateTime(at.UtcDateTime), TimeZoneId = "UTC", Outcome = WorkoutOutcome.Completed, Recovery = recovery,
            LoadAnswersJson = LoadAnswers.Serialize(answers ?? [])
        };
        var sets = PrescriptionJson.Read(session.PrescriptionJson).First(e => e.ExerciseId == plan.Exercise).Sets;
        for (var set = 1; set <= sets; set++)
            log.Sets.Add(new WorkoutSetLog
            {
                Id = Guid.NewGuid(), WorkoutLogId = log.Id, ExerciseId = plan.Exercise, SetNumber = set, WeightKg = kg,
                Repetitions = reps ?? plan.Max, Rir = 3m, Completed = true
            });
        db.WorkoutLogs.Add(log);
        await db.SaveChangesAsync();
    }

    private static async Task<JsonElement> ShownAsync(Started plan)
    {
        var week = await JsonAsync(await plan.Client.GetAsync("/api/v1/plans/current/week"));
        return week.GetProperty("sessions").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == plan.SessionId)
            .GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == plan.Exercise);
    }

    private static decimal? Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    protected async Task AnEarnedIncreaseNamesNoWeight(bool premium, decimal kg)
    {
        var plan = await StartAsync(premium);
        await SeedAsync(plan, 7, 1, kg);
        await SeedAsync(plan, 3, 0, kg);

        var shown = await ShownAsync(plan);
        var last = shown.GetProperty("lastPerformance");

        if (premium)
        {
            Assert.Equal("repeat", Text(last, "suggestionBasis"));
            Assert.Equal(kg, Number(last, "suggestedLoadKg"));
            Assert.Equal("next_available", Text(last, "loadGuidance"));
        }
        else
        {
            // A manual plan without Premium: nothing proposed and no direction either, as before.
            Assert.True(last.GetProperty("adviceWithheld").GetBoolean());
            Assert.Null(Number(last, "suggestedLoadKg"));
            Assert.Null(Text(last, "loadGuidance"));
        }
        Assert.True(Number(shown, "targetLoadKg") is null || Number(shown, "targetLoadKg") == kg);
    }

    private static JsonElement? Question(JsonElement last) =>
        last.TryGetProperty("loadQuestion", out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    private static LoadAnswer Said(Started plan, decimal? next, bool heavier = true, decimal from = 60m, string? exercise = null) =>
        new(exercise ?? plan.Exercise, from, heavier, next);

    protected async Task AGeneratedPlanAsks(int reps, string direction, decimal plausible)
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7, 1, 60m, reps == 0 ? null : reps);
        await SeedAsync(plan, 3, 0, 60m, reps == 0 ? null : reps);

        var question = Question((await ShownAsync(plan)).GetProperty("lastPerformance"))!.Value;

        Assert.Equal((60m, direction, plausible), (Number(question, "fromKg")!.Value, Text(question, "direction"),
            Number(question, "plausibleKg")!.Value));
    }

    /// <summary>Two sessions at the top of the range (or well under it) and the answer given with the last one.</summary>
    private async Task<JsonElement> AnsweredAsync(decimal? next, bool heavier = true)
    {
        var plan = await StartAsync();
        int? reps = heavier ? null : 1;
        await SeedAsync(plan, 7, 1, 60m, reps);
        await SeedAsync(plan, 3, 0, 60m, reps, [Said(plan, next, heavier)]);
        return await ShownAsync(plan);
    }

    protected async Task AnAnswerIsUsedInAGeneratedPlan(double said, bool heavier, string basis, double suggested)
    {
        var shown = await AnsweredAsync((decimal)said, heavier);
        var last = shown.GetProperty("lastPerformance");

        Assert.Null(Question(last));
        Assert.Null(Text(last, "loadGuidance"));
        Assert.Equal((basis, (decimal?)(decimal)suggested), (Text(last, "suggestionBasis"), Number(last, "suggestedLoadKg")));
    }

    protected async Task WhatDoesNotApplyIsNotUsed(string what)
    {
        var plan = await StartAsync();
        if (what == "another weight since")
        {
            await SeedAsync(plan, 14, 3, 60m, answers: [Said(plan, 62.5m)]);
            await SeedAsync(plan, 10, 2, 50m);
        }
        var answers = what switch
        {
            "another load" => new[] { Said(plan, 57.5m, from: 55m) },
            "another exercise" => [Said(plan, 62.5m, exercise: "some-other-exercise")],
            "the other direction" => [Said(plan, 57.5m, heavier: false)],
            _ => []
        };
        if (what == "too old") await SeedAsync(plan, StaleHistory.Days + 5, 2, 60m, answers: [Said(plan, 62.5m)]);
        await SeedAsync(plan, 7, 1, 60m, answers: answers);
        await SeedAsync(plan, 3, 0, 60m);

        var last = (await ShownAsync(plan)).GetProperty("lastPerformance");

        Assert.Equal("next_available", Text(last, "loadGuidance"));
        Assert.Equal(60m, Number(last, "suggestedLoadKg"));
        Assert.NotNull(Question(last));
    }

    protected async Task AnAnswerStillValidIsUsedAgain()
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 10, 2, 60m, answers: [Said(plan, 62.5m)]);
        await SeedAsync(plan, 7, 1, 60m);
        await SeedAsync(plan, 3, 0, 60m);

        var last = (await ShownAsync(plan)).GetProperty("lastPerformance");

        Assert.Equal(62.5m, Number(last, "suggestedLoadKg"));
        Assert.Null(Question(last));
    }

    protected async Task InsufficientRecoveryLeavesNothingToAsk()
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7, 1, 60m);
        await SeedAsync(plan, 3, 0, 60m, recovery: "Insufficient");

        var last = (await ShownAsync(plan)).GetProperty("lastPerformance");

        Assert.Null(Text(last, "loadGuidance"));
        Assert.Null(Question(last));
    }

    protected async Task AHeavyLoadIsNotReplacedByAnInventedOne()
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7, 1, 60m, reps: 1);
        await SeedAsync(plan, 3, 0, 60m, reps: 1);

        var shown = await ShownAsync(plan);
        var last = shown.GetProperty("lastPerformance");

        Assert.Equal("lower_available", Text(last, "loadGuidance"));
        Assert.Null(Number(last, "suggestedLoadKg"));
        Assert.True(Number(shown, "targetLoadKg") is null or < 60m);
    }
}

public sealed class NoInventedLoadsApiTests() : NoInventedLoadsScenarios(enforced: false)
{
    [Theory]
    [InlineData(10)]
    [InlineData(60)]
    public Task AnEarnedIncrease(int kg) => AnEarnedIncreaseNamesNoWeight(premium: true, kg);

    [Fact]
    public Task AHeavyLoad() => AHeavyLoadIsNotReplacedByAnInventedOne();

    [Theory]
    [InlineData(0, "heavier", 90)]
    [InlineData(1, "lighter", 40)]
    public Task TheNextWeightIsAskedFor(int reps, string direction, int plausible) => AGeneratedPlanAsks(reps, direction, plausible);

    [Theory]
    [InlineData(62.5, true, "increase", 62.5)]
    [InlineData(70, true, "repeat", 60)] // too big a jump: kept, not proposed, not asked again
    [InlineData(55, false, "decrease", 55)]
    public Task AnAnswerIsUsed(double said, bool heavier, string basis, double suggested) =>
        AnAnswerIsUsedInAGeneratedPlan(said, heavier, basis, suggested);

    [Theory]
    [InlineData("another load")]
    [InlineData("another exercise")]
    [InlineData("the other direction")]
    [InlineData("another weight since")]
    [InlineData("too old")]
    public Task AnAnswerOfAnotherSituationIsNotUsed(string what) => WhatDoesNotApplyIsNotUsed(what);

    [Fact]
    public Task AValidAnswerIsNotAskedForAgain() => AnAnswerStillValidIsUsedAgain();

    [Fact]
    public Task InsufficientRecovery() => InsufficientRecoveryLeavesNothingToAsk();

    [Fact]
    public void TheApplicationKnowsOnlyWhatWasAnswered()
    {
        using var scope = _factory.Services.CreateScope();
        Assert.IsType<AnsweredLoadAvailability>(scope.ServiceProvider.GetRequiredService<ILoadAvailabilitySource>());
    }
}

public sealed class NoInventedLoadsFreeApiTests() : NoInventedLoadsScenarios(enforced: true)
{
    [Fact]
    public Task WithoutPremiumNothingChanges() => AnEarnedIncreaseNamesNoWeight(premium: false, 60m);
}

/// <summary>A block generated while nobody's loads are known: it may ask for a load that was lifted, never for another one.</summary>
public sealed class NoInventedLoadsNewBlockApiTests : PlansApiBase
{
    private static readonly DateTimeOffset Start = new(2026, 11, 16, 8, 0, 0, TimeSpan.Zero);
    private static readonly AdjustableClock Clock = new(Start);

    public NoInventedLoadsNewBlockApiTests() : base(enforced: false, clock: Clock) { }

    protected override bool DeclaresLoads => false;

    private static decimal? Target(JsonElement exercise) =>
        exercise.TryGetProperty("targetLoadKg", out var load) && load.ValueKind == JsonValueKind.Number ? load.GetDecimal() : null;

    [Fact]
    public async Task TheNextBlockAsksForNoWeightThatWasNotLifted()
    {
        Clock.Now = Start;
        var user = await AddUserAsync("block@example.com");
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 12, schedulingMode = "Sequence", sessionsPerPeriod = 3,
            maxSessionMinutes = 75, availableEquipment = Array.Empty<string>(), excludedExerciseIds = Array.Empty<string>(),
            limitations = Array.Empty<string>()
        });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

        var lifted = new Dictionary<string, HashSet<decimal>>(StringComparer.Ordinal);
        var increases = 0;
        // Four weeks and the deload, every set at the top of its range: every rule that would add weight is met.
        for (var n = 0; n < 15; n++)
        {
            var session = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");
            var sets = new List<object>();
            foreach (var exercise in session.GetProperty("exercises").EnumerateArray())
            {
                var id = exercise.GetProperty("exerciseId").GetString()!;
                var load = Target(exercise) ?? 40m;
                if (!lifted.TryGetValue(id, out var loads)) lifted[id] = loads = [];
                // Nothing written into the block asks for a weight nobody lifted.
                if (Target(exercise) is { } target) Assert.Contains(target, loads);
                loads.Add(load);
                for (var set = 1; set <= exercise.GetProperty("sets").GetInt32(); set++)
                    sets.Add(new { exerciseId = id, setNumber = set, weightKg = load, repetitions = exercise.GetProperty("maxRepetitions").GetInt32(), completed = true });
            }
            var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log",
                new { outcome = "Completed", recovery = "Good", sessionRpe = 7, sets });
            Assert.True(logged.IsSuccessStatusCode, await logged.Content.ReadAsStringAsync());
            foreach (var advice in (await JsonAsync(logged)).GetProperty("adaptation").GetProperty("exercises").EnumerateArray())
                if (advice.GetProperty("action").GetString() == "IncreaseLoad")
                {
                    increases++;
                    if (advice.TryGetProperty("nextLoadKg", out var next) && next.ValueKind == JsonValueKind.Number)
                        Assert.Contains(next.GetDecimal(), lifted[advice.GetProperty("exerciseId").GetString()!]);
                }
            Clock.Now = Clock.Now.AddDays(7.0 / 3);
        }
        Assert.True(increases > 0, "nothing earned more weight: the block would prove nothing");

        Assert.True((await client.GetAsync("/api/v1/plans/current/next")).IsSuccessStatusCode);
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var written = 0;
        foreach (var session in week.GetProperty("sessions").EnumerateArray())
        {
            Assert.Equal(6, session.GetProperty("weekNumber").GetInt32());
            foreach (var exercise in session.GetProperty("exercises").EnumerateArray())
            {
                var id = exercise.GetProperty("exerciseId").GetString()!;
                if (Target(exercise) is { } target) { written++; Assert.Contains(target, lifted[id]); }
                if (exercise.TryGetProperty("lastPerformance", out var last) && last.ValueKind == JsonValueKind.Object
                    && last.TryGetProperty("suggestedLoadKg", out var suggested) && suggested.ValueKind == JsonValueKind.Number)
                    Assert.Contains(suggested.GetDecimal(), lifted[id]);
            }
        }
        Assert.True(written > 0, "the block asks for no load at all: it would prove nothing");
    }
}

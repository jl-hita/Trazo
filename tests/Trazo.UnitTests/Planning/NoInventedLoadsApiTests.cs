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

    private async Task SeedAsync(Started plan, int daysAgo, int fromEnd, decimal kg, int? reps = null)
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
            PerformedOn = DateOnly.FromDateTime(at.UtcDateTime), TimeZoneId = "UTC", Outcome = WorkoutOutcome.Completed, Recovery = "Good"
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

    [Fact]
    public void TheApplicationKnowsNobodysLoads() =>
        Assert.IsType<UnknownLoadAvailability>(_factory.Services.GetRequiredService<ILoadAvailabilitySource>());
}

public sealed class NoInventedLoadsFreeApiTests() : NoInventedLoadsScenarios(enforced: true)
{
    [Fact]
    public Task WithoutPremiumNothingChanges() => AnEarnedIncreaseNamesNoWeight(premium: false, 60m);
}

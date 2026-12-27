using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Pain holds increases back until the person says it is gone. Time and later sessions never do it for them.</summary>
public sealed class PainHoldApiTests() : PlansApiBase(enforced: false)
{
    private async Task<T> InDbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private static async Task<List<JsonElement>> HoldsAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/plans/pain-holds"))).EnumerateArray().ToList();

    private static async Task<List<JsonElement>> SessionsAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/plans/current/block"))).GetProperty("weeks").EnumerateArray()
            .SelectMany(w => w.GetProperty("sessions").EnumerateArray()).ToList();

    private static async Task<JsonElement> LogAsync(
        HttpClient client, JsonElement session, bool sessionPain = false, string[]? painOn = null, string[]? strongOn = null, int kg = 40)
    {
        var sets = session.GetProperty("exercises").EnumerateArray().Select(e => new
        {
            exerciseId = e.GetProperty("exerciseId").GetString()!, setNumber = 1, weightKg = kg,
            repetitions = e.GetProperty("maxRepetitions").GetInt32(), rir = 3, completed = true,
            painReported = painOn?.Contains(e.GetProperty("exerciseId").GetString()) ?? false
        }).ToArray();
        var response = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetGuid()}/log", new
        {
            outcome = "Completed", painReported = sessionPain, sets,
            exerciseFeedback = strongOn?.ToDictionary(id => id, _ => new { discomfort = "strong" })
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await JsonAsync(response);
    }

    private static string FirstExercise(JsonElement session) => session.GetProperty("exercises")[0].GetProperty("exerciseId").GetString()!;

    private static bool Held(JsonElement session, string exerciseId) => session.GetProperty("exercises").EnumerateArray()
        .Single(e => e.GetProperty("exerciseId").GetString() == exerciseId).GetProperty("increaseOnHold").GetBoolean();

    /// <summary>Moves the report far into the past of the history, as many later workouts would.</summary>
    private Task<int> BuryPainAsync(Guid userId) => InDbAsync(async db =>
    {
        foreach (var log in await db.WorkoutLogs.Include(l => l.Sets).Where(l => l.UserId == userId).ToListAsync())
        {
            log.PerformedAt = log.PerformedAt.AddDays(-200);
            log.LoggedAt = log.LoggedAt.AddDays(-200);
            // The marks leave every window; only the hold remembers.
            log.PainReported = false;
            foreach (var set in log.Sets) set.PainReported = false;
        }
        foreach (var row in await db.PlanAdaptations.ToListAsync()) { row.AppliedAt = row.AppliedAt.AddDays(-200); row.EvidenceAt = row.AppliedAt; }
        return await db.SaveChangesAsync();
    });

    [ScenarioFact]
    public async Task APainReportOpensAHold_ThatNoAmountOfTimeCloses()
    {
        var (user, client, week) = await StartPlanAsync();
        var session = week.GetProperty("sessions")[0];
        var exercise = FirstExercise(session);
        await LogAsync(client, session, painOn: [exercise]);

        var hold = Assert.Single(await HoldsAsync(client));
        Assert.Equal(exercise, hold.GetProperty("exerciseId").GetString());

        await BuryPainAsync(user.Id);
        Assert.Single(await HoldsAsync(client));
        var pending = (await SessionsAsync(client)).First(s => s.GetProperty("status").GetString() == "Planned"
            && s.GetProperty("exercises").EnumerateArray().Any(e => e.GetProperty("exerciseId").GetString() == exercise));
        Assert.True(Held(pending, exercise));
    }

    [ScenarioFact]
    public async Task ConfirmingLiftsThatHoldOnly_AndANewReportOpensItAgain()
    {
        var (_, client, week) = await StartPlanAsync();
        var sessions = week.GetProperty("sessions").EnumerateArray().ToList();
        var painful = FirstExercise(sessions[0]);
        var strong = sessions[0].GetProperty("exercises")[1].GetProperty("exerciseId").GetString()!;
        await LogAsync(client, sessions[0], sessionPain: true, painOn: [painful], strongOn: [strong]);

        var holds = await HoldsAsync(client);
        Assert.Equal(2, holds.Count);
        var whole = holds.Single(h => h.GetProperty("exerciseId").ValueKind == JsonValueKind.Null);
        var url = $"/api/v1/plans/pain-holds/{whole.GetProperty("id").GetGuid()}/resolve";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(url, null)).StatusCode);

        // The exercise that hurt and the strong discomfort are still held.
        var left = Assert.Single(await HoldsAsync(client));
        Assert.Equal(painful, left.GetProperty("exerciseId").GetString());
        var later = (await SessionsAsync(client)).First(s => s.GetProperty("status").GetString() == "Planned"
            && s.GetProperty("exercises").EnumerateArray().Any(e => e.GetProperty("exerciseId").GetString() == painful));
        Assert.True(Held(later, painful));

        (await client.PostAsync($"/api/v1/plans/pain-holds/{left.GetProperty("id").GetGuid()}/resolve", null)).EnsureSuccessStatusCode();
        Assert.Empty(await HoldsAsync(client));
        var after = (await SessionsAsync(client)).First(s => s.GetProperty("status").GetString() == "Planned");
        if (after.GetProperty("exercises").EnumerateArray().Any(e => e.GetProperty("exerciseId").GetString() == strong))
            Assert.True(Held(after, strong), "A strong discomfort is not lifted by confirming a pain.");

        var next = (await SessionsAsync(client)).First(s => s.GetProperty("status").GetString() == "Planned");
        await LogAsync(client, next, painOn: [FirstExercise(next)]);
        Assert.Single(await HoldsAsync(client));
    }

    [ScenarioFact]
    public async Task AfterConfirming_NoLoadGoesUpFromTheSessionsDoneWithPain()
    {
        var (_, client, week) = await StartPlanAsync();
        var session = week.GetProperty("sessions")[0];
        var exercise = FirstExercise(session);
        await LogAsync(client, session, painOn: [exercise]);
        var hold = Assert.Single(await HoldsAsync(client));
        (await client.PostAsync($"/api/v1/plans/pain-holds/{hold.GetProperty("id").GetGuid()}/resolve", null)).EnsureSuccessStatusCode();

        var next = (await SessionsAsync(client)).FirstOrDefault(s => s.GetProperty("status").GetString() == "Planned"
            && s.GetProperty("exercises").EnumerateArray().Any(e => e.GetProperty("exerciseId").GetString() == exercise));
        if (next.ValueKind == JsonValueKind.Undefined) return;
        var shown = next.GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == exercise);
        foreach (var field in new[] { "targetLoadKg" })
            if (shown.GetProperty(field).ValueKind == JsonValueKind.Number)
                Assert.True(shown.GetProperty(field).GetDecimal() <= 40m);
    }

    [ScenarioTheory]
    [InlineData("none")]
    [InlineData("session")]
    [InlineData("exercise")]
    [InlineData("sets")]
    public async Task ASessionDoneWithPainNeverProposesMoreLoad_AlsoOnceConfirmed(string told)
    {
        var (user, client, week) = await StartPlanAsync();
        var exercise = FirstExercise(week.GetProperty("sessions")[0]);
        bool Has(JsonElement s) => s.GetProperty("exercises").EnumerateArray().Any(e => e.GetProperty("exerciseId").GetString() == exercise);
        // Only the sessions asking the same range of it: a load is earned and proposed within one range.
        JsonElement Of(JsonElement s) => s.GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == exercise);
        (int, int) Range(JsonElement s) => (Of(s).GetProperty("minRepetitions").GetInt32(), Of(s).GetProperty("maxRepetitions").GetInt32());
        var range = Range(week.GetProperty("sessions")[0]);
        var occurrences = (await SessionsAsync(client)).Where(s => Has(s) && Range(s) == range).ToList();
        // Every prescribed set at the top of the range, heavy enough for one step to be within what the progression allows.
        async Task Record(JsonElement session, bool withPain)
        {
            var sets = session.GetProperty("exercises").EnumerateArray().SelectMany(e => Enumerable.Range(1, e.GetProperty("sets").GetInt32())
                .Select(n => new
                {
                    exerciseId = e.GetProperty("exerciseId").GetString()!, setNumber = n, weightKg = 100,
                    repetitions = e.GetProperty("maxRepetitions").GetInt32(), rir = 3, completed = true,
                    painReported = withPain && told == "sets" && e.GetProperty("exerciseId").GetString() == exercise
                })).ToArray();
            (await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetGuid()}/log", new
            {
                outcome = "Completed", painReported = withPain && told == "session", sets,
                exerciseFeedback = withPain && told == "exercise" ? new Dictionary<string, object> { [exercise] = new { pain = true } } : null
            })).EnsureSuccessStatusCode();
        }
        await Record(occurrences[0], withPain: false);
        await Record(occurrences[1], withPain: true);
        foreach (var hold in await HoldsAsync(client))
            (await client.PostAsync($"/api/v1/plans/pain-holds/{hold.GetProperty("id").GetGuid()}/resolve", null)).EnsureSuccessStatusCode();

        // The week view is the one that shows the last performance and what is proposed from it: look at it two weeks later.
        await InDbAsync(async db =>
        {
            var plan = await db.TrainingPlans.SingleAsync(p => p.UserId == user.Id);
            plan.StartDate = plan.StartDate.AddDays(-14);
            return await db.SaveChangesAsync();
        });
        var pending = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("sessions").EnumerateArray()
            .Where(s => s.GetProperty("status").GetString() == "Planned" && Has(s) && Range(s) == range).ToList();
        Assert.NotEmpty(pending);
        Assert.Contains(pending, s => s.GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == exercise)
            .GetProperty("lastPerformance").ValueKind == JsonValueKind.Object);
        // The control: without pain these two sessions do earn more, so the cases with pain are really being held back.
        if (told == "none")
        {
            var offered = pending.SelectMany(s => new[]
            {
                Of(s).GetProperty("targetLoadKg"),
                Of(s).GetProperty("lastPerformance") is { ValueKind: JsonValueKind.Object } l ? l.GetProperty("suggestedLoadKg") : default
            }).Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDecimal()).ToList();
            Assert.True(offered.Any(v => v > 100m), "offered " + string.Join(", ", offered));
            return;
        }
        foreach (var session in pending)
        {
            var shown = session.GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == exercise);
            if (shown.GetProperty("targetLoadKg").ValueKind == JsonValueKind.Number)
                Assert.True(shown.GetProperty("targetLoadKg").GetDecimal() <= 100m, $"target {shown.GetProperty("targetLoadKg")}");
            if (shown.GetProperty("lastPerformance") is { ValueKind: JsonValueKind.Object } last
                && last.GetProperty("suggestedLoadKg").ValueKind == JsonValueKind.Number)
                Assert.True(last.GetProperty("suggestedLoadKg").GetDecimal() <= 100m, $"suggested {last.GetProperty("suggestedLoadKg")}");
        }
    }

    [ScenarioFact]
    public async Task SomebodyElsesHoldIsNotFound_AndUndoingTheWorkoutTakesItsHold()
    {
        var (_, ana, week) = await StartPlanAsync();
        var (_, bob, _) = await StartPlanAsync("bob@example.com");
        var session = week.GetProperty("sessions")[0];
        await LogAsync(ana, session, painOn: [FirstExercise(session)]);
        var id = Assert.Single(await HoldsAsync(ana)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.PostAsync($"/api/v1/plans/pain-holds/{id}/resolve", null)).StatusCode);
        Assert.Single(await HoldsAsync(ana));

        (await ana.DeleteAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetGuid()}/log")).EnsureSuccessStatusCode();
        Assert.Empty(await HoldsAsync(ana));
    }

    [ScenarioFact]
    public async Task ExistingDataOpensHoldsOnlyForWhatIsHeldNow_Once_AndNeverReopens()
    {
        var (user, client, week) = await StartPlanAsync();
        var session = week.GetProperty("sessions")[0];
        var exercise = FirstExercise(session);
        await LogAsync(client, session, painOn: [exercise]);
        var done = await InDbAsync(db => db.PlannedSessions.AsNoTracking().OrderBy(s => s.SequenceIndex).Select(s => s.PrescriptionJson).ToListAsync());
        // As the data was before holds existed: the marks, no hold. And an old pain that nothing holds any more.
        await InDbAsync(async db =>
        {
            db.PainHolds.RemoveRange(db.PainHolds);
            var log = await db.WorkoutLogs.SingleAsync(l => l.UserId == user.Id);
            var others = await db.PlannedSessions.AsNoTracking().Where(s => s.Id != log.PlannedSessionId).OrderBy(s => s.SequenceIndex)
                .Select(s => s.Id).Take(6).ToListAsync();
            for (var i = 1; i <= 6; i++)
                db.WorkoutLogs.Add(new WorkoutLog
                {
                    Id = Guid.NewGuid(), UserId = user.Id, PlanId = log.PlanId, PlannedSessionId = others[i - 1], LoggedAt = log.LoggedAt.AddDays(-i),
                    PerformedAt = log.PerformedAt.AddDays(-i), PerformedOn = log.PerformedOn.AddDays(-i), TimeZoneId = log.TimeZoneId,
                    Outcome = WorkoutOutcome.Completed, PainReported = i == 6
                });
            return await db.SaveChangesAsync();
        });

        var first = await InDbAsync(PainHoldBackfill.RunAsync);
        var second = await InDbAsync(PainHoldBackfill.RunAsync);

        Assert.Equal((1, 0), (first, second));
        var hold = Assert.Single(await HoldsAsync(client));
        Assert.Equal(exercise, hold.GetProperty("exerciseId").GetString());
        (await client.PostAsync($"/api/v1/plans/pain-holds/{hold.GetProperty("id").GetGuid()}/resolve", null)).EnsureSuccessStatusCode();
        Assert.Equal(0, await InDbAsync(PainHoldBackfill.RunAsync));
        Assert.Empty(await HoldsAsync(client));
        Assert.Equal(done, await InDbAsync(db => db.PlannedSessions.AsNoTracking().OrderBy(s => s.SequenceIndex).Select(s => s.PrescriptionJson).ToListAsync()));
    }

    [ScenarioFact]
    public async Task WithoutTheHealthConsentNoHoldIsKept()
    {
        var (user, client, week) = await StartPlanAsync();
        await InDbAsync(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == user.Id)).HealthConsentAt = null;
            return await db.SaveChangesAsync();
        });
        var session = week.GetProperty("sessions")[0];

        await LogAsync(client, session, sessionPain: true, painOn: [FirstExercise(session)]);

        Assert.Empty(await HoldsAsync(client));
    }
}

/// <summary>The migration and the two start-up repairs against the real database, whose queries SQLite does not prove.</summary>
public sealed class PostgresPainHoldTests() : PostgresPainHoldScenarios(PostgresSettings.ConnectionString);

public abstract class PostgresPainHoldScenarios(string postgres) : PlansApiBase(enforced: false, postgres)
{
    [ScenarioFact]
    public async Task TheStartUpRepairsRunOnTheMigratedDatabase_AndOpenWhatIsHeld()
    {
        var (user, client, week) = await StartPlanAsync(profile: Profile(limitations: new[] { "Shoulder" }));
        var session = week.GetProperty("sessions")[0];
        var exercise = session.GetProperty("exercises")[0].GetProperty("exerciseId").GetString()!;
        var response = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetGuid()}/log", new
        {
            outcome = "Completed",
            sets = new[] { new { exerciseId = exercise, setNumber = 1, weightKg = 20, repetitions = 8, rir = 2, completed = true, painReported = true } }
        });
        response.EnsureSuccessStatusCode();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        Assert.Equal(1, await db.PainHolds.CountAsync(h => h.UserId == user.Id));
        await db.PainHolds.ExecuteDeleteAsync();

        // Several processes starting at once open it once between them.
        async Task<int> InItsOwnScope(Func<TrazoDbContext, Task<int>> work)
        {
            using var own = _factory.Services.CreateScope();
            return await work(own.ServiceProvider.GetRequiredService<TrazoDbContext>());
        }
        var runs = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => InItsOwnScope(PainHoldBackfill.RunAsync))));
        Assert.Equal(1, runs.Sum());
        Assert.Equal(1, await db.PainHolds.CountAsync(h => h.UserId == user.Id));
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => InItsOwnScope(ShoulderPressRepair.RunAsync))));
        Assert.Equal(0, await PainHoldBackfill.RunAsync(db));
        await ShoulderPressRepair.RunAsync(db);
        Assert.Equal(0, await ShoulderPressRepair.RunAsync(db));
    }
}

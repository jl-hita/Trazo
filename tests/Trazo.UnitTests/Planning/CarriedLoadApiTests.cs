using Trazo.Application.Planning;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// A load the progression moved to at the end of a block has no session to go into: the next one is the deload and the following
/// block does not exist yet. These plans are lived through the API up to that block, which has to ask for the new load.
/// </summary>
public sealed class CarriedLoadApiTests : PlansApiBase
{
    private static readonly DateTimeOffset Start = new(2026, 11, 16, 8, 0, 0, TimeSpan.Zero);
    private static readonly AdjustableClock Clock = new(Start);
    private const int SessionsPerPeriod = 3;

    public CarriedLoadApiTests() : base(enforced: false, clock: Clock) { }

    private sealed record Key(string Exercise, int Min, int Max);

    /// <param name="Earned">The load the last advice of the first block moved to, per exercise and range.</param>
    private sealed record Lived(HttpClient Client, Guid UserId, Dictionary<Key, decimal> Earned, Dictionary<Key, decimal> Used);

    /// <summary>Four weeks and the deload, every set at the top of the range and no reserve written down.</summary>
    private async Task<Lived> LiveFirstBlockAndDeloadAsync(string email)
    {
        Clock.Now = Start;
        var user = await AddUserAsync(email);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 12, schedulingMode = "Sequence",
            sessionsPerPeriod = SessionsPerPeriod, maxSessionMinutes = 75, availableEquipment = Array.Empty<string>(),
            excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>()
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        var earned = new Dictionary<Key, decimal>();
        var used = new Dictionary<Key, decimal>();
        for (var n = 0; n < 5 * SessionsPerPeriod; n++)
        {
            var session = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");
            var deload = session.GetProperty("weekNumber").GetInt32() == 5;
            var sets = new List<object>();
            var keys = new Dictionary<string, Key>();
            foreach (var exercise in session.GetProperty("exercises").EnumerateArray())
            {
                var id = exercise.GetProperty("exerciseId").GetString()!;
                var key = new Key(id, exercise.GetProperty("minRepetitions").GetInt32(), exercise.GetProperty("maxRepetitions").GetInt32());
                var load = Load(exercise) ?? 40m;
                keys[id] = key;
                if (!deload) used[key] = load;
                for (var set = 1; set <= exercise.GetProperty("sets").GetInt32(); set++)
                    sets.Add(new { exerciseId = id, setNumber = set, weightKg = load, repetitions = key.Max, completed = true });
            }
            var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log",
                new { outcome = "Completed", recovery = "Good", sessionRpe = 7, sets });
            Assert.True(logged.StatusCode == HttpStatusCode.OK, await logged.Content.ReadAsStringAsync());
            if (!deload)
                foreach (var advice in (await JsonAsync(logged)).GetProperty("adaptation").GetProperty("exercises").EnumerateArray())
                {
                    var key = keys[advice.GetProperty("exerciseId").GetString()!];
                    if (advice.GetProperty("action").GetString() == "IncreaseLoad") earned[key] = advice.GetProperty("nextLoadKg").GetDecimal();
                    else earned.Remove(key);
                }
            Clock.Now = Clock.Now.AddDays(7.0 / SessionsPerPeriod);
        }
        Assert.NotEmpty(earned);
        return new(client, user.Id, earned, used);
    }

    private static decimal? Load(JsonElement exercise) =>
        exercise.TryGetProperty("targetLoadKg", out var load) && load.ValueKind == JsonValueKind.Number ? load.GetDecimal() : null;

    /// <summary>The loads the first session of every exercise and range asks for in the first week of the second block.</summary>
    private static async Task<Dictionary<Key, decimal?>> SecondBlockLoadsAsync(HttpClient client)
    {
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plans/current/next")).StatusCode);
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var loads = new Dictionary<Key, decimal?>();
        foreach (var session in week.GetProperty("sessions").EnumerateArray())
        {
            Assert.Equal(6, session.GetProperty("weekNumber").GetInt32());
            foreach (var exercise in session.GetProperty("exercises").EnumerateArray())
                loads.TryAdd(new Key(exercise.GetProperty("exerciseId").GetString()!, exercise.GetProperty("minRepetitions").GetInt32(),
                    exercise.GetProperty("maxRepetitions").GetInt32()), Load(exercise));
        }
        return loads;
    }

    [Fact]
    public async Task ALoadEarnedBeforeTheDeloadIsAskedForInTheNextBlock()
    {
        var lived = await LiveFirstBlockAndDeloadAsync("carried@example.com");

        var loads = await SecondBlockLoadsAsync(lived.Client);

        var carried = lived.Earned.Where(e => loads.ContainsKey(e.Key)).ToList();
        Assert.NotEmpty(carried);
        Assert.All(carried, e =>
        {
            Assert.True(e.Value > lived.Used[e.Key], $"{e.Key.Exercise}: nothing was raised");
            Assert.Equal(e.Value, loads[e.Key]);
        });
    }

    [Fact]
    public async Task AfterALongBreakTheNewBlockStartsFromTheLoadLifted()
    {
        var lived = await LiveFirstBlockAndDeloadAsync("away@example.com");
        // Past the age of a pending change and short of a stale history; a sequence plan waits where it was.
        Clock.Now = Clock.Now.AddDays(26);

        var loads = await SecondBlockLoadsAsync(lived.Client);

        var carried = lived.Earned.Where(e => loads.ContainsKey(e.Key)).ToList();
        Assert.NotEmpty(carried);
        Assert.All(carried, e => Assert.True(loads[e.Key] < e.Value, $"{e.Key.Exercise}: {loads[e.Key]} after a break"));
    }

    [Fact]
    public async Task AfterMoreThanSixWeeksAwayTheNewBlockAsksForNoLoad()
    {
        var lived = await LiveFirstBlockAndDeloadAsync("longaway@example.com");
        Clock.Now = Clock.Now.AddDays(StaleHistory.Days + 1);

        var loads = await SecondBlockLoadsAsync(lived.Client);

        var carried = lived.Earned.Where(e => loads.ContainsKey(e.Key)).ToList();
        Assert.NotEmpty(carried);
        Assert.All(carried, e => Assert.Null(loads[e.Key]));
    }

    [Fact]
    public async Task APauseOfTheProgressionKeepsTheLoadLifted()
    {
        var lived = await LiveFirstBlockAndDeloadAsync("paused@example.com");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var plan = db.TrainingPlans.Single(p => p.UserId == lived.UserId);
            var log = db.WorkoutLogs.Where(l => l.PlanId == plan.Id).Select(l => l.Id).First();
            db.PlanAdaptations.Add(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, WorkoutLogId = log, Kind = "hold_progression", ExerciseIds = [],
                Explanation = "Se pausa la progresión de carga durante una semana.", AppliedAt = Clock.Now, EvidenceAt = Clock.Now
            });
            await db.SaveChangesAsync();
        }

        var loads = await SecondBlockLoadsAsync(lived.Client);

        var carried = lived.Earned.Where(e => loads.ContainsKey(e.Key)).ToList();
        Assert.NotEmpty(carried);
        Assert.All(carried, e => Assert.True(loads[e.Key] < e.Value, $"{e.Key.Exercise}: {loads[e.Key]} after a pause"));
    }
}

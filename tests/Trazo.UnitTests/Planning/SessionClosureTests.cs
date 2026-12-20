using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning.Baseline;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// Phase 1, PR 1a: every route that rewrites a pending session ends in the single closure (<see cref="SessionClosure"/>). After each one,
/// every pending session of the plan reads what its prescription says: the minutes are the model's and the approach sets are the rule's.
/// A session that was logged is history and stays as it was.
/// </summary>
public sealed class SessionClosureTests : PlansApiBase
{
    private readonly AdjustableClock _clock;

    public SessionClosureTests() : this(new AdjustableClock(Now)) { }

    private SessionClosureTests(AdjustableClock clock) : base(enforced: false, clock: clock) => _clock = clock;

    private static string Url(Guid session, string tail = "") => $"/api/v1/plans/current/sessions/{session}{tail}";

    private async Task<HttpClient> StartAsync(string email, bool premium = true, object? profile = null)
    {
        var client = ClientFor(await AddUserAsync(email, subscribed: premium));
        var created = await client.PostAsJsonAsync("/api/v1/plans", profile ?? Profile(days: new[] { "Monday", "Wednesday", "Friday", "Saturday" }));
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return client;
    }

    private static async Task<List<JsonElement>> WeekAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("sessions").EnumerateArray().ToList();

    private async Task<List<PlannedSession>> StoredAsync(PlannedSessionStatus? status = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        return await db.PlannedSessions.AsNoTracking().Where(s => status == null || s.Status == status).OrderBy(s => s.SequenceIndex).ToListAsync();
    }

    /// <summary>Every pending session reads what its prescription says: the model's minutes and the rule's approach sets.</summary>
    private async Task AssertClosedAsync(string route)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var plans = await db.TrainingPlans.AsNoTracking().ToDictionaryAsync(p => p.Id);
        var facts = ExerciseFacts.From(ExerciseCandidateMapper.MapCatalogFacts(await db.ExerciseCatalog.AsNoTracking().ToListAsync()).Candidates);
        var pending = await db.PlannedSessions.AsNoTracking().Where(s => s.Status == PlannedSessionStatus.Planned).ToListAsync();
        Assert.NotEmpty(pending);
        foreach (var session in pending)
        {
            var closed = SessionClosure.Close(session.PrescriptionJson, SessionClosure.ModelOf(plans[session.PlanId]), facts);
            Assert.True(closed.Minutes == session.EstimatedDurationMinutes,
                $"{route}: week {session.WeekNumber} {session.Title} shows {session.EstimatedDurationMinutes} min, its prescription says {closed.Minutes}");
            Assert.True(closed.Json == session.PrescriptionJson, $"{route}: week {session.WeekNumber} {session.Title} has approach sets the rule does not give");
        }
    }

    private static object CompleteSets(JsonElement session, int repetitions, int rir) => session.GetProperty("exercises").EnumerateArray()
        .SelectMany(e => Enumerable.Range(1, e.GetProperty("sets").GetInt32()).Select(n => new
        {
            exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = n, weightKg = 60m, repetitions, rir, completed = true
        })).ToArray();

    [Fact]
    public async Task AOneSidedExerciseIsToldAsTwiceTheWork_ButOnlyInTheMinutesTheEngineStillDecidesWithItsOwnModel()
    {
        // One-sided work is a fact of the catalog: marking an exercise as such and closing again changes the minutes shown, nothing else.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            foreach (var item in await db.ExerciseCatalog.Where(e => e.Id == "lunge" || e.Id == "step-up").ToListAsync()) item.IsUnilateral = true;
            await db.SaveChangesAsync();
        }
        var client = await StartAsync("closure-unilateral@example.com");
        var sessions = await StoredAsync();
        var withOneSided = sessions.Where(s => PrescriptionJson.Read(s.PrescriptionJson).Any(e => e.ExerciseId is "lunge" or "step-up")).ToList();
        Assert.NotEmpty(withOneSided);
        await AssertClosedAsync("generation with one-sided exercises");
        using var check = _factory.Services.CreateScope();
        var catalog = ExerciseCandidateMapper.MapCatalogFacts(await check.ServiceProvider.GetRequiredService<TrazoDbContext>().ExerciseCatalog.AsNoTracking().ToListAsync()).Candidates;
        Assert.All(withOneSided, s =>
            Assert.True(s.EstimatedDurationMinutes > SessionClosure.Minutes(s.PrescriptionJson, SessionModel.Generated),
                $"{s.Title}: the second side is not in the minutes"));
        Assert.NotNull(client);
        Assert.Contains(catalog, c => c.IsUnilateral);
    }

    [Fact]
    public async Task AGeneratedPlanIsClosedInEveryWeekAndPhase()
    {
        await StartAsync("closure-create@example.com");
        await AssertClosedAsync("generation");
        var all = await StoredAsync();
        // The minutes are no longer those of the peak of the block: a lighter week says so.
        Assert.True(all.Select(s => s.EstimatedDurationMinutes).Distinct().Count() > 1);
        Assert.Contains(all.GroupBy(s => s.Title), g => g.Select(s => s.EstimatedDurationMinutes).Distinct().Count() > 1);
    }

    [Fact]
    public async Task ASwapClosesTheSessionsItChanges()
    {
        var client = await StartAsync("closure-swap@example.com");
        var first = (await WeekAsync(client))[0];
        var exercise = first.GetProperty("exercises")[0].GetProperty("exerciseId").GetString()!;
        var alternatives = await JsonAsync(await client.GetAsync(Url(first.GetProperty("id").GetGuid(), $"/exercises/{exercise}/alternatives")));
        var replacement = alternatives.GetProperty("alternatives").EnumerateArray().First().GetProperty("exerciseId").GetString();
        var swapped = await client.PostAsJsonAsync(Url(first.GetProperty("id").GetGuid(), $"/exercises/{exercise}/swap"),
            new { replacementExerciseId = replacement, applyToRemainingBlock = true });
        Assert.True(swapped.IsSuccessStatusCode, await swapped.Content.ReadAsStringAsync());
        await AssertClosedAsync("swap");
    }

    [Fact]
    public async Task AnAddedExerciseGetsItsApproachSetsAndItsMinutes()
    {
        var client = await StartAsync("closure-add@example.com");
        var week = await WeekAsync(client);
        var used = week.SelectMany(s => s.GetProperty("exercises").EnumerateArray()).Select(e => e.GetProperty("exerciseId").GetString()).ToHashSet();
        var extra = new[] { "push-up", "plank", "lunge", "squat", "ohp" }.First(id => !used.Contains(id));
        var before = (await StoredAsync()).Single(s => s.Id == week[1].GetProperty("id").GetGuid()).EstimatedDurationMinutes;
        var added = await client.PostAsJsonAsync(Url(week[1].GetProperty("id").GetGuid(), "/exercises"), new { exerciseId = extra, sets = 3 });
        Assert.True(added.IsSuccessStatusCode, await added.Content.ReadAsStringAsync());
        await AssertClosedAsync("add exercise");
        Assert.True((await StoredAsync()).Single(s => s.Id == week[1].GetProperty("id").GetGuid()).EstimatedDurationMinutes > before);
    }

    [Fact]
    public async Task ADemandingLiftAddedToASessionGetsItsOwnApproachSets()
    {
        var client = await StartAsync("closure-facts@example.com");
        var week = await WeekAsync(client);
        // A session that does not have the deadlift yet.
        var target = week.First(s => s.GetProperty("exercises").EnumerateArray().All(e => e.GetProperty("exerciseId").GetString() != "deadlift"));
        var added = await client.PostAsJsonAsync(Url(target.GetProperty("id").GetGuid(), "/exercises"), new { exerciseId = "deadlift", sets = 3 });
        Assert.True(added.IsSuccessStatusCode, await added.Content.ReadAsStringAsync());
        var stored = (await StoredAsync()).Single(s => s.Id == target.GetProperty("id").GetGuid());
        var deadlift = PrescriptionJson.Read(stored.PrescriptionJson).Single(e => e.ExerciseId == "deadlift");
        Assert.True(deadlift.WarmupSets >= 1, "a barbell hinge gets approach sets even when its muscles are warm");
        await AssertClosedAsync("added demanding lift");
    }

    [Theory]
    [InlineData("Knee")]
    [InlineData("Shoulder")]
    [InlineData("LowerBack")]
    public async Task ALimitationDeclaredLaterClosesThePendingSessions(string area)
    {
        await StartAsync($"closure-limit-{area}@example.com");
        var response = await ClientFor(await UserAsync($"closure-limit-{area}@example.com"))
            .PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { area } });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await AssertClosedAsync("limitation " + area);
    }

    private async Task<TrazoUser> UserAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().Users.AsNoTracking().SingleAsync(u => u.Email == email);
    }

    [Fact]
    public async Task TheUsersOwnEditClosesTheSession()
    {
        var client = await StartAsync("closure-edit@example.com");
        var first = (await WeekAsync(client))[0];
        var wanted = first.GetProperty("exercises").EnumerateArray().Select(e => new Dictionary<string, object?>
        {
            ["exerciseId"] = e.GetProperty("exerciseId").GetString(), ["sets"] = e.GetProperty("sets").GetInt32(),
            ["minRepetitions"] = e.GetProperty("minRepetitions").GetInt32(), ["maxRepetitions"] = e.GetProperty("maxRepetitions").GetInt32(),
            ["targetRir"] = e.GetProperty("targetRir").ValueKind == JsonValueKind.Null ? null : e.GetProperty("targetRir").GetDecimal(),
            ["restSeconds"] = e.GetProperty("restSeconds").GetInt32()
        }).ToList();
        wanted.RemoveAt(0);
        wanted[0]["sets"] = 5;
        var response = await client.PutAsJsonAsync(Url(first.GetProperty("id").GetGuid(), "/exercises"), new { exercises = wanted });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await AssertClosedAsync("user edit");
    }

    [Fact]
    public async Task AnAutomaticDeloadClosesTheSessionsItLightens_AndTakingTheWorkoutBackRestoresThem()
    {
        var client = await StartAsync("closure-deload@example.com");
        var untouched = (await StoredAsync()).ToDictionary(s => s.Id);
        var logged = new List<Guid>();
        string? kinds = null;
        for (var i = 0; i < 3; i++)
        {
            var session = (await WeekAsync(client)).First(s => s.GetProperty("status").GetString() == "Planned");
            var fatigue = session.GetProperty("exercises").EnumerateArray().ToDictionary(
                e => e.GetProperty("exerciseId").GetString()!, _ => new { stimulus = "low", discomfort = "strong", preFatigue = "loaded" });
            var response = await client.PostAsJsonAsync(Url(session.GetProperty("id").GetGuid(), "/log"), new
            {
                outcome = "Completed", sessionRpe = 10, recovery = "Insufficient", sets = CompleteSets(session, 3, 0), exerciseFeedback = fatigue
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            _clock.Now = _clock.Now.AddHours(1);
            logged.Add(session.GetProperty("id").GetGuid());
            kinds = string.Join(",", (await JsonAsync(response)).GetProperty("adaptation").GetProperty("applied").EnumerateArray()
                .Select(a => a.GetProperty("kind").GetString()));
            if (kinds.Contains("deload")) break;
        }
        Assert.Contains("deload", kinds);
        await AssertClosedAsync("automatic adaptation");

        var after = await StoredAsync();
        var lightened = after.Where(s => s.Status == PlannedSessionStatus.Planned && PrescriptionJson.IsAdaptationDeload(s.PrescriptionJson)).ToList();
        Assert.NotEmpty(lightened);
        // A lighter session says so: fewer sets, fewer minutes than the session it was.
        Assert.All(lightened, s =>
        {
            Assert.True(PrescriptionJson.Read(s.PrescriptionJson).Sum(e => e.Sets) < PrescriptionJson.Read(untouched[s.Id].PrescriptionJson).Sum(e => e.Sets));
            Assert.True(s.EstimatedDurationMinutes < untouched[s.Id].EstimatedDurationMinutes, s.Title);
        });
        // What was logged is history: it is not closed again.
        Assert.All(after.Where(s => logged.Contains(s.Id)), s => Assert.Equal(untouched[s.Id].EstimatedDurationMinutes, s.EstimatedDurationMinutes));

        // Taking the last workout back gives the sessions it lightened their prescription and their minutes.
        var undo = await client.DeleteAsync(Url(logged[^1], "/log"));
        Assert.Equal(HttpStatusCode.OK, undo.StatusCode);
        await AssertClosedAsync("undo");
        var restored = (await StoredAsync()).Where(s => s.Status == PlannedSessionStatus.Planned).ToList();
        Assert.DoesNotContain(restored, s => PrescriptionJson.IsAdaptationDeload(s.PrescriptionJson));
    }

    [Fact]
    public async Task AReentryAfterALongAbsenceClosesTheEasedSessions()
    {
        var client = await StartAsync("closure-reentry@example.com");
        var first = (await WeekAsync(client))[0];
        var response = await client.PostAsJsonAsync(Url(first.GetProperty("id").GetGuid(), "/log"), new
        {
            outcome = "Completed", performedAt = Now.AddHours(-1), sets = CompleteSets(first, 8, 2)
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            foreach (var log in await db.WorkoutLogs.ToListAsync())
            {
                log.PerformedAt = Now.AddDays(-30);
                log.PerformedOn = DateOnly.FromDateTime(Now.AddDays(-30).UtcDateTime);
            }
            await db.SaveChangesAsync();
        }
        var next = await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"));
        Assert.True(next.GetProperty("reentry").GetProperty("applied").GetBoolean());
        await AssertClosedAsync("reentry");
    }

    [Fact]
    public async Task TheStartUpRepairOfTheShoulderPressesClosesWhatItRewrites()
    {
        await StartAsync("closure-repair@example.com");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            // A shoulder limitation stored without the protection of its presses (the case the repair exists for).
            foreach (var plan in await db.TrainingPlans.ToListAsync()) plan.Limitations = ["Shoulder"];
            await db.SaveChangesAsync();
            Assert.True(await ShoulderPressRepair.RunAsync(db) > 0);
        }
        await AssertClosedAsync("start-up repair");
    }

    [Fact]
    public async Task ARoutineWrittenByHandKeepsItsOwnModel()
    {
        var client = ClientFor(await AddUserAsync("closure-manual@example.com", subscribed: false));
        var created = await client.PostAsJsonAsync("/api/v1/plans/manual", new
        {
            name = "Rutina", totalWeeks = 4, days = new object[]
            {
                new { day = "Monday", title = "A", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, targetRir = 2 }, new { exerciseId = "db-row", sets = 3, targetRir = 2 } } },
                new { day = "Thursday", title = "B", exercises = new object[] { new { exerciseId = "squat", sets = 4, targetRir = 2 } } }
            }
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        await AssertClosedAsync("manual creation");
        // The model of a routine written by hand is the one it always had: five minutes plus 45 s per set and its rest.
        var stored = (await StoredAsync()).First();
        var expected = 5 + (int)Math.Ceiling(PrescriptionJson.Read(stored.PrescriptionJson).Sum(e => e.Sets * (e.RestSeconds + 45)) / 60.0);
        Assert.Equal(Math.Clamp(expected, 10, 240), stored.EstimatedDurationMinutes);

        var added = await client.PostAsJsonAsync(Url(stored.Id, "/exercises"), new { exerciseId = "plank", sets = 2 });
        Assert.True(added.IsSuccessStatusCode, await added.Content.ReadAsStringAsync());
        await AssertClosedAsync("manual add exercise");
    }

    [Fact]
    public void ClosingASessionTheEngineJustGeneratedChangesNothing_InEveryPhase()
    {
        var catalog = RealCatalog.Candidates().ToList();
        var facts = ExerciseFacts.From(catalog);
        var checkedSessions = 0;
        foreach (var profile in BaselineMatrix.Profiles.Where(p => p.Id is "C01" or "C03" or "C06" or "C08"))
            foreach (var phase in new[] { "accumulation", "intensification", "preparation", "deload" })
            {
                var generation = MesocycleGenerator.Generate(BaselineMatrix.PlanProfileOf(profile), 7, BaselineMatrix.SlotOf(phase).Slot, catalog);
                Assert.True(generation.Succeeded);
                foreach (var session in generation.Sessions)
                {
                    var closed = SessionClosure.Close(session.PrescriptionJson, SessionModel.Generated, facts);
                    Assert.Equal(session.PrescriptionJson, closed.Json);
                    Assert.Equal(session.EstimatedDurationMinutes, closed.Minutes);
                    Assert.Equal(closed, SessionClosure.Close(closed.Json, SessionModel.Generated, facts));
                    checkedSessions++;
                }
            }
        Assert.True(checkedSessions > 100);
    }

    [Fact]
    public void ADecisionAboutTimeKeepsReadingTheMinutesTheEngineAllocatedWith_NotTheDisplayedOnes()
    {
        // The reorganisation of the days sizes the new plan from the generated week; it must not start sizing it from the lighter weeks
        // the closure now tells the person about.
        var catalog = RealCatalog.Candidates().ToList();
        var profile = BaselineMatrix.Profiles.Single(p => p.Id == "C03");
        var deload = MesocycleGenerator.Generate(BaselineMatrix.PlanProfileOf(profile), 7, BaselineMatrix.SlotOf("deload").Slot, catalog);
        Assert.All(deload.Sessions, s => Assert.True(s.PlanningMinutes > 0));
        Assert.Contains(deload.Sessions, s => s.EstimatedDurationMinutes < s.PlanningMinutes);
        var accumulation = MesocycleGenerator.Generate(BaselineMatrix.PlanProfileOf(profile), 7, BaselineMatrix.SlotOf("accumulation").Slot, catalog);
        Assert.All(accumulation.Sessions, s => Assert.True(s.PlanningMinutes > 0));
    }

    [Fact]
    public void WhenTheFirstExerciseLeavesTheNextOneBecomesTheFirstAndGetsTwoApproachSets()
    {
        var catalog = RealCatalog.Candidates().ToList();
        var profile = BaselineMatrix.Profiles.Single(p => p.Id == "C03");
        var generation = MesocycleGenerator.Generate(BaselineMatrix.PlanProfileOf(profile), 7, BaselineMatrix.SlotOf("accumulation").Slot, catalog);
        var session = generation.Sessions.First(s => PrescriptionJson.Read(s.PrescriptionJson).Count > 3);
        var exercises = PrescriptionJson.Read(session.PrescriptionJson).OrderBy(e => e.Order).ToList();
        var withoutFirst = LimitationRules.Withdraw(session.PrescriptionJson, exercises[0].ExerciseId, catalog);

        var closed = SessionClosure.Close(withoutFirst.Json, SessionModel.Generated, ExerciseFacts.From(catalog));
        var now = PrescriptionJson.Read(closed.Json).OrderBy(e => e.Order).ToList();
        Assert.Equal(exercises.Count - 1, now.Count);
        // The same rule as the generator: the first exercise that is not core only gets two sets of approach, unless it is a heavy lift.
        var heavy = ExerciseFacts.From(catalog);
        var rule = TrainingApproachSets.For(now.Select(e => new ApproachSetInput(
            e.PrimaryMuscleGroups.Select(m => m.ToString()).ToArray(), e.MaxRepetitions, e.RestSeconds, heavy.Demanding.Contains(e.ExerciseId))).ToArray());
        Assert.Equal(rule.Select(r => r?.Sets), now.Select(e => e.WarmupSets));
        Assert.Equal(SessionClosure.Minutes(closed.Json, SessionModel.Generated), closed.Minutes);
    }

    [Fact]
    public void TheApproachRuleOfTheGeneratorAndTheOneOfAStoredSessionAreTheSameRule()
    {
        var catalog = RealCatalog.Candidates().ToList();
        foreach (var profile in BaselineMatrix.Profiles.Where(p => p.Id is "C01" or "C02" or "C08" or "C06"))
        {
            var generation = MesocycleGenerator.Generate(BaselineMatrix.PlanProfileOf(profile), 3, BaselineMatrix.SlotOf("accumulation").Slot, catalog);
            foreach (var session in generation.Sessions)
            {
                // Taking every approach set away from the stored text and closing it again gives back what the generator wrote.
                var stripped = JsonNodeWithoutApproachSets(session.PrescriptionJson);
                // The same prescription; only the place of the two approach properties in the text may differ.
                Assert.Equal(Canonical(session.PrescriptionJson), Canonical(SessionClosure.WithApproachSets(stripped, ExerciseFacts.From(catalog))));
            }
        }
    }

    /// <summary>The same JSON with the properties in alphabetical order and without the empty ones, so only what is said is compared.</summary>
    private static string Canonical(string json)
    {
        static System.Text.Json.Nodes.JsonNode? Sorted(System.Text.Json.Nodes.JsonNode? node) => node switch
        {
            System.Text.Json.Nodes.JsonObject o => new System.Text.Json.Nodes.JsonObject(
                o.Where(p => p.Value is not null).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, Sorted(p.Value)))),
            System.Text.Json.Nodes.JsonArray a => new System.Text.Json.Nodes.JsonArray(a.Select(Sorted).ToArray()),
            null => null,
            _ => node.DeepClone()
        };
        return Sorted(System.Text.Json.Nodes.JsonNode.Parse(json))!.ToJsonString();
    }

    private static string JsonNodeWithoutApproachSets(string json)
    {
        var root = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(json)!;
        foreach (var exercise in ((System.Text.Json.Nodes.JsonArray)root["exercises"]!).OfType<System.Text.Json.Nodes.JsonObject>())
        {
            exercise.Remove("warmupSets");
            exercise.Remove("warmupNote");
        }
        return root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
}

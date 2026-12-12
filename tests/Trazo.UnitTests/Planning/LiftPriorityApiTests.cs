using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The lifts a person wants to get stronger at, end to end: what is stored and shown, what is refused, that a plan keeps them for its
/// whole life, and that a manual plan, a plan without them and the plans that already existed are left exactly as they were.
/// </summary>
public sealed class LiftPriorityApiTests() : PlansApiBase(enforced: false)
{
    private static object WithLifts(string goal = "Hypertrophy", string[]? lifts = null, string[]? days = null) => new
    {
        goal, experience = "Intermediate", totalWeeks = 12,
        trainingDays = days ?? ["Monday", "Tuesday", "Thursday", "Friday"], maxSessionMinutes = 75,
        availableEquipment = new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar" },
        excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>(), priorityLifts = lifts
    };

    private async Task<(TrazoUser User, HttpClient Client)> CreateAsync(string email, object profile, bool premium = false)
    {
        var user = await AddUserAsync(email, subscribed: premium);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", profile);
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return (user, client);
    }

    private async Task<T> DbAsync<T>(Func<TrazoDbContext, Task<T>> read)
    {
        using var scope = _factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private Task<List<PlannedSession>> SessionsAsync() => DbAsync(db => db.PlannedSessions.AsNoTracking().OrderBy(s => s.SequenceIndex).ToListAsync());

    private static string[] Lifts(JsonElement element, string name) => element.GetProperty(name).EnumerateArray().Select(x => x.GetString()!).ToArray();

    private static IEnumerable<TrainingExercisePrescription> Leads(IEnumerable<PlannedSession> sessions) =>
        sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Where(e => e.Role == ExerciseRole.PrimaryLift);

    [Fact]
    public async Task ThePlanKeepsShowsAndExportsTheLiftsItWasCreatedFor_AndItsSessionsHoldThem()
    {
        var (_, client) = await CreateAsync("lifts@example.com", WithLifts(lifts: ["Squat", "HorizontalPush"]));

        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Equal(["Squat", "HorizontalPush"], Lifts(plan, "priorityLifts"));
        var stored = await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync());
        Assert.Equal(["Squat", "HorizontalPush"], stored.PriorityLifts);

        var leads = Leads(await SessionsAsync()).ToList();
        Assert.NotEmpty(leads);
        Assert.Equal(["bench-press", "squat"], leads.Select(l => l.ExerciseId).Distinct().Order().ToArray());

        var exported = (await JsonAsync(await client.GetAsync("/api/v1/account/export"))).GetProperty("plans")[0];
        Assert.Equal(["Squat", "HorizontalPush"], Lifts(exported, "priorityLifts"));

        // The snapshot the block was generated from says it, so the block can be read as it was made.
        var snapshot = await DbAsync(db => db.TrainingMesocycles.AsNoTracking().Select(m => m.GenerationSnapshotJson).FirstAsync());
        Assert.Contains("\"priorityLifts\":[\"Squat\",\"HorizontalPush\"]", snapshot);
    }

    [Fact]
    public async Task APlanWithoutLiftsSaysNoneAndHasNoSpecificWork()
    {
        var (_, client) = await CreateAsync("nolifts@example.com", WithLifts());
        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Empty(Lifts(plan, "priorityLifts"));
        Assert.Empty(Leads(await SessionsAsync()));
        Assert.Empty((await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync())).PriorityLifts);
    }

    [Fact]
    public async Task AStrengthPlanWithoutLiftsGeneratesAsItAlwaysDid()
    {
        var (_, client) = await CreateAsync("strength@example.com", WithLifts("Strength"));
        Assert.Empty(Lifts(await JsonAsync(await client.GetAsync("/api/v1/plans/current")), "priorityLifts"));
        var sessions = await SessionsAsync();
        Assert.All(sessions, s => Assert.Equal(1, PrescriptionJson.Read(s.PrescriptionJson).Count(e => e.Role == ExerciseRole.PrimaryLift)));
    }

    [Theory]
    [InlineData("Hypertrophy", new[] { "Core" }, "priorityLifts")]
    [InlineData("Hypertrophy", new[] { "Squat", "Squat" }, "priorityLifts")]
    [InlineData("Hypertrophy", new[] { "Squat", "Hinge", "HorizontalPush" }, "priorityLifts")]
    [InlineData("GeneralFitness", new[] { "Squat" }, "priorityLifts")]
    public async Task WhatCannotBeDeclaredIsRefusedWithTheReason_AndNoPlanIsCreated(string goal, string[] lifts, string field)
    {
        var client = ClientFor(await AddUserAsync("bad@example.com"));
        var response = await client.PostAsJsonAsync("/api/v1/plans", WithLifts(goal, lifts));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out var messages) && messages.GetArrayLength() > 0, body.ToString());
        Assert.Empty(await DbAsync(db => db.TrainingPlans.AsNoTracking().ToListAsync()));
    }

    [Fact]
    public async Task APlanDoesNotChangeItsLifts_ThereIsNoWayToDoIt()
    {
        var (_, client) = await CreateAsync("fixed@example.com", WithLifts(lifts: ["Squat"]));
        var before = await SessionsAsync();
        foreach (var url in new[] { "/api/v1/plans/current/priority-lifts", "/api/v1/plans/current/lifts" })
        {
            var attempt = await client.PutAsJsonAsync(url, new { priorityLifts = new[] { "Hinge" } });
            Assert.True(attempt.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"{url} {attempt.StatusCode}");
        }
        Assert.Equal(["Squat"], (await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync())).PriorityLifts);
        Assert.Equal(before.Select(s => (s.Id, s.PrescriptionJson)), (await SessionsAsync()).Select(s => (s.Id, s.PrescriptionJson)));
    }

    [Fact]
    public async Task ChangingTheTrainingDaysKeepsTheLiftsAndTheSessionsAlreadyGeneratedAsTheyWere()
    {
        var (_, client) = await CreateAsync("days@example.com", WithLifts(lifts: ["Squat"]));
        var before = await SessionsAsync();
        var changed = await client.PutAsJsonAsync("/api/v1/plans/current/training-days", new { days = new[] { "Monday", "Wednesday", "Saturday" } });
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());
        var after = await SessionsAsync();

        // The week in progress is not touched; the following weeks are generated again with the same declared lifts.
        Assert.Equal(before.Where(s => s.WeekNumber == 1).Select(s => s.PrescriptionJson), after.Where(s => s.WeekNumber == 1).Select(s => s.PrescriptionJson));
        var later = after.Where(s => s.WeekNumber >= 2).ToList();
        Assert.Equal(["squat"], Leads(later).Select(l => l.ExerciseId).Distinct().ToArray());
        Assert.Equal(["Squat"], (await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync())).PriorityLifts);
    }

    // 12, 13 and 14: a plan the user wrote ---------------------------------------------------------------------------------------

    private static object Manual(string[]? lifts, string? goal = null) => new
    {
        name = "Mío", totalWeeks = 4, schedulingMode = "Sequence", goal, priorityLifts = lifts,
        days = new[] { new { title = "A", exercises = new[] { new { exerciseId = "squat", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 } } } }
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APlanTheUserWroteIsNotGivenLiftsAndIsNotRewrittenBecauseOneWasSent(bool premium)
    {
        var user = await AddUserAsync($"manual{premium}@example.com", subscribed: premium);
        var client = ClientFor(user);
        var plain = await client.PostAsJsonAsync("/api/v1/plans/manual", Manual(null));
        Assert.Equal(HttpStatusCode.Created, plain.StatusCode);
        var written = (await SessionsAsync()).Select(s => s.PrescriptionJson).ToList();
        Assert.All(written, json => Assert.DoesNotContain("\"role\"", json));
        await client.PostAsync("/api/v1/plans/current/archive", null);

        var declared = await client.PostAsJsonAsync("/api/v1/plans/manual", Manual(["Squat"], goal: "Strength"));
        Assert.Equal(HttpStatusCode.Created, declared.StatusCode);

        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Empty(Lifts(plan, "priorityLifts"));
        var stored = await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync(p => p.Status == TrainingPlanStatus.Active));
        Assert.Empty(stored.PriorityLifts);
        Assert.Equal("Strength", stored.Goal); // what the user said about the goal is still what they said
        var sessions = (await SessionsAsync()).Where(s => s.PlanId == stored.Id).ToList();
        Assert.All(sessions, s =>
        {
            Assert.DoesNotContain("\"role\"", s.PrescriptionJson);
            Assert.Equal(written[0], s.PrescriptionJson);
        });

        // Reading the plan and the next session, with or without Premium, writes nothing into it.
        await client.GetAsync("/api/v1/plans/current/week");
        await client.GetAsync("/api/v1/plans/current/next");
        Assert.Equal(sessions.Select(s => s.PrescriptionJson), (await SessionsAsync()).Where(s => s.PlanId == stored.Id).Select(s => s.PrescriptionJson));
        var exported = (await JsonAsync(await client.GetAsync("/api/v1/account/export"))).GetProperty("plans").EnumerateArray()
            .Single(p => p.GetProperty("status").GetString() == "Active");
        Assert.Empty(Lifts(exported, "priorityLifts"));
    }

    [Fact]
    public async Task APlanWithoutAGoalStaysWithoutOne_AndALiftDoesNotMakeUpOne()
    {
        var client = ClientFor(await AddUserAsync("nogoal@example.com"));
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans/manual", Manual(["Squat", "Hinge"]))).StatusCode);
        var stored = await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync());
        Assert.Equal((null, null, ObjectiveDeclaration.NotDeclared, 0), (stored.Goal, stored.Experience, stored.ObjectiveDeclaration, stored.PriorityLifts.Length));
    }

    // 15: a plan that existed before ----------------------------------------------------------------------------------------------

    [Fact]
    public async Task APlanCreatedBeforeLiftsExistedKeepsGeneratingTheSameBlocks()
    {
        // Two plans with the same seed; one is given the empty list a row created before this column has.
        var (_, a) = await CreateAsync("old-a@example.com", WithLifts(), premium: false);
        var first = (await SessionsAsync()).Select(s => s.PrescriptionJson).ToList();
        Assert.Empty((await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync())).PriorityLifts);
        Assert.All(first, json => Assert.DoesNotContain("PrimaryLift", json));
        await a.GetAsync("/api/v1/plans/current/week");
        Assert.Equal(first, (await SessionsAsync()).Select(s => s.PrescriptionJson).ToList());
    }

    [Fact]
    public async Task TheOptionsSayWhichFamiliesAreOfferedHowManyAndForWhichGoals()
    {
        var client = ClientFor(await AddUserAsync("options@example.com"));
        var options = (await JsonAsync(await client.GetAsync("/api/v1/plans/options"))).GetProperty("priorityLifts");
        Assert.Equal(["Squat", "Hinge", "HorizontalPush", "VerticalPush"], Lifts(options, "families"));
        Assert.Equal(2, options.GetProperty("maximum").GetInt32());
        Assert.Equal(["Hypertrophy", "Strength"], Lifts(options, "goals").Order().ToArray());
    }

    private static async Task<List<(string Family, string Status, int Sessions, string[] Exercises)>> DeliveryAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/plans/current"))).GetProperty("priorityLiftDelivery").EnumerateArray()
            .Select(d => (d.GetProperty("family").GetString()!, d.GetProperty("status").GetString()!, d.GetProperty("sessionsPerWeek").GetInt32(), Lifts(d, "exercises")))
            .ToList();

    [Fact]
    public async Task ThePlanSaysWhichExerciseLeadsForEachDeclaredLift()
    {
        var (_, client) = await CreateAsync("delivery@example.com", WithLifts(lifts: ["Squat", "HorizontalPush"]));
        var delivery = await DeliveryAsync(client);
        Assert.Equal(["Squat", "HorizontalPush"], delivery.Select(d => d.Family).ToArray());
        Assert.All(delivery, d => Assert.Equal(("Lift", 2, 1), (d.Status, d.Sessions, d.Exercises.Length)));
    }

    [Fact]
    public async Task ALiftThatCannotBeDoneIsShownAsNotApplied_InsteadOfSilentlyIgnored()
    {
        var (_, client) = await CreateAsync("notapplied@example.com", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 12, trainingDays = new[] { "Monday", "Tuesday", "Thursday", "Friday" },
            maxSessionMinutes = 75, availableEquipment = new[] { "dumbbell", "bench", "cable", "pull-up-bar" },
            excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>(), priorityLifts = new[] { "Squat" }
        });
        var delivery = Assert.Single(await DeliveryAsync(client));
        Assert.Equal(("Squat", "NotApplied", 0), (delivery.Family, delivery.Status, delivery.Sessions));
        Assert.Empty(delivery.Exercises);
    }

    [Fact]
    public async Task AfterChangingTheTrainingDays_ThePlanCountsTheSessionsOfTheNewWeek_NotOfTheWeekInProgress()
    {
        // INC-082: the week in progress keeps its old distribution, so it must not be the one the summary is read from.
        var (_, client) = await CreateAsync("delivery-days@example.com",
            WithLifts(lifts: ["Squat", "HorizontalPush"], days: ["Monday", "Wednesday", "Friday"]));
        var before = (await DeliveryAsync(client)).ToDictionary(d => d.Family, d => d.Sessions);

        var changed = await client.PutAsJsonAsync("/api/v1/plans/current/training-days",
            new { days = new[] { "Monday", "Tuesday", "Thursday", "Friday" } });
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());

        var sessions = await SessionsAsync();
        var patterns = new Dictionary<string, string> { ["Squat"] = "squat", ["HorizontalPush"] = "bench-press" };
        int Planned(string family, int week) => Leads(sessions.Where(x => x.WeekNumber == week)).Count(l => l.ExerciseId == patterns[family]);
        // The case only means something if the two distributions differ for some lift.
        Assert.Contains(patterns.Keys, family => Planned(family, 1) != Planned(family, 2));

        var after = (await DeliveryAsync(client)).ToDictionary(d => d.Family, d => d.Sessions);
        Assert.All(patterns.Keys, family =>
        {
            Assert.Equal(Planned(family, 1), before[family]);
            Assert.Equal(Planned(family, 2), after[family]);
        });
    }
}

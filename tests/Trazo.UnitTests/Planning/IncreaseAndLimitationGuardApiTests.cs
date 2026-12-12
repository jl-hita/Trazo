using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// What is shown and written after a plan exists follows the same rules it was generated with: pain, a strong discomfort, a pause or
/// a deload never come with more load, one figure only reaches the app, and a limitation declared mid-block holds in every pending
/// session. Everything is driven through the API.
/// </summary>
public sealed class IncreaseAndLimitationGuardApiTests() : PlansApiBase(enforced: false)
{
    private async Task<T> InDbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private static object Strength(params string[] limitations) => Profile(goal: "Strength", limitations: limitations);

    private sealed record Started(Guid UserId, HttpClient Client, Guid SessionId, string Exercise, int Min, int Max);

    /// <summary>A plan whose first session starts with a loaded exercise.</summary>
    private async Task<Started> StartAsync(string email = "ana@example.com")
    {
        var (user, client, week) = await StartPlanAsync(email);
        var session = week.GetProperty("sessions")[0];
        var exercise = session.GetProperty("exercises")[0];
        return new(user.Id, client, session.GetProperty("id").GetGuid(), exercise.GetProperty("exerciseId").GetString()!,
            exercise.GetProperty("minRepetitions").GetInt32(), exercise.GetProperty("maxRepetitions").GetInt32());
    }

    /// <summary>A past workout at the top of the range, hung from one of the last sessions of the plan so the week stays pending.</summary>
    private Task<bool> SeedAsync(
        Started plan, int daysAgo, decimal kg = 60m, bool setPain = false, bool sessionPain = false, string? discomfort = null, int fromEnd = 0,
        (int Min, int Max)? range = null, int? done = null, decimal rir = 3m) =>
        InDbAsync(async db =>
        {
            var row = await db.TrainingPlans.SingleAsync(p => p.UserId == plan.UserId);
            var session = (await db.PlannedSessions.Where(s => s.PlanId == row.Id).OrderByDescending(s => s.SequenceIndex).ToListAsync()).ElementAt(fromEnd);
            // The history is read against the prescription it was done with.
            session.PrescriptionJson = (await db.PlannedSessions.AsNoTracking().SingleAsync(s => s.Id == plan.SessionId)).PrescriptionJson;
            var reps = plan.Max;
            if (range is { } asked)
            {
                var root = JsonNode.Parse(session.PrescriptionJson)!.AsObject();
                var item = root["exercises"]!.AsArray().OfType<JsonObject>().Single(i => (string)i["exerciseId"]! == plan.Exercise);
                item["minRepetitions"] = asked.Min;
                item["maxRepetitions"] = asked.Max;
                session.PrescriptionJson = root.ToJsonString();
                reps = asked.Max;
            }
            var at = Now.AddDays(-daysAgo);
            var log = new WorkoutLog
            {
                Id = Guid.NewGuid(), UserId = plan.UserId, PlanId = row.Id, PlannedSessionId = session.Id, LoggedAt = at, PerformedAt = at,
                PerformedOn = DateOnly.FromDateTime(at.UtcDateTime), TimeZoneId = "UTC", Outcome = WorkoutOutcome.Completed, Recovery = "Good",
                PainReported = sessionPain,
                ExerciseFeedbackJson = discomfort is null ? null : $$"""[{"exerciseId":"{{plan.Exercise}}","discomfort":"{{discomfort}}"}]"""
            };
            var sets = PrescriptionJson.Read(session.PrescriptionJson).First(e => e.ExerciseId == plan.Exercise).Sets;
            for (var set = 1; set <= sets; set++)
                log.Sets.Add(new WorkoutSetLog
                {
                    Id = Guid.NewGuid(), WorkoutLogId = log.Id, ExerciseId = plan.Exercise, SetNumber = set, WeightKg = kg,
                    Repetitions = done ?? reps, Rir = rir, Completed = true, PainReported = setPain && set == sets
                });
            db.WorkoutLogs.Add(log);
            await db.SaveChangesAsync();
            return true;
        });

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

    /// <summary>What the app starts from: the target, else the proposal.</summary>
    private static decimal? Prefilled(JsonElement exercise) =>
        Number(exercise, "targetLoadKg") ?? Number(exercise.GetProperty("lastPerformance"), "suggestedLoadKg");

    private Task<bool> EditStoredAsync(Guid sessionId, string exerciseId, Action<JsonObject> edit) => InDbAsync(async db =>
    {
        var session = await db.PlannedSessions.SingleAsync(s => s.Id == sessionId);
        var root = JsonNode.Parse(session.PrescriptionJson)!.AsObject();
        edit(root["exercises"]!.AsArray().OfType<JsonObject>().Single(i => (string)i["exerciseId"]! == exerciseId));
        session.PrescriptionJson = root.ToJsonString();
        await db.SaveChangesAsync();
        return true;
    });

    // ------------------------------------------------------------------ the proposal shown with a session

    [Fact]
    public async Task WithoutAnythingReportedTheEarnedIncreaseIsStillProposed()
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7, fromEnd: 1);
        await SeedAsync(plan, 3, discomfort: "mild");

        var shown = await ShownAsync(plan);

        Assert.Equal("increase", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.True(Prefilled(shown) > 60m);
        Assert.False(shown.GetProperty("increaseOnHold").GetBoolean());
    }

    [Theory]
    [InlineData(true, false, null)]
    [InlineData(false, true, null)]
    [InlineData(false, false, "strong")]
    public async Task PainOrAStrongDiscomfortNeverComesWithAHigherProposal(bool setPain, bool sessionPain, string? discomfort)
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7, fromEnd: 1);
        await SeedAsync(plan, 3, setPain: setPain, sessionPain: sessionPain, discomfort: discomfort);

        var shown = await ShownAsync(plan);

        Assert.NotEqual("increase", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.True(Prefilled(shown) <= 60m, $"{Prefilled(shown)} kg");
        Assert.True(shown.GetProperty("increaseOnHold").GetBoolean());
    }

    [Fact]
    public async Task ALoadWrittenBeforeThePainIsNotAskedForButStaysStored()
    {
        var plan = await StartAsync();
        await EditStoredAsync(plan.SessionId, plan.Exercise, i => { i["targetLoadKg"] = 65m; i["loadBasis"] = "x"; });
        await SeedAsync(plan, 3, setPain: true);

        var shown = await ShownAsync(plan);

        Assert.Null(Number(shown, "targetLoadKg"));
        Assert.True(Prefilled(shown) <= 60m);
        var stored = await InDbAsync(db => db.PlannedSessions.AsNoTracking().SingleAsync(s => s.Id == plan.SessionId));
        Assert.Equal(65m, PrescriptionJson.Read(stored.PrescriptionJson).Single(e => e.ExerciseId == plan.Exercise).TargetLoadKg);
    }

    [Fact]
    public async Task WhenThePlanWritesALoadNoSecondFigureIsProposed()
    {
        var plan = await StartAsync();
        await EditStoredAsync(plan.SessionId, plan.Exercise, i => i["targetLoadKg"] = 65m);
        await SeedAsync(plan, 7, fromEnd: 1);
        await SeedAsync(plan, 3);

        var shown = await ShownAsync(plan);

        Assert.Equal(65m, Number(shown, "targetLoadKg"));
        Assert.Null(Number(shown.GetProperty("lastPerformance"), "suggestedLoadKg"));
    }

    [Fact]
    public async Task TheEstimateFromSeveralSessionsNeverRaisesTheLoad()
    {
        var plan = await StartAsync();
        // Top of the range with reserve to spare: the estimate alone would ask for more than was lifted.
        await SeedAsync(plan, 7, kg: 30m, fromEnd: 1);
        await SeedAsync(plan, 3, kg: 30m);

        var shown = await ShownAsync(plan);

        Assert.Equal(30m, Prefilled(shown));
        Assert.Equal("repeat", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
    }

    [Fact]
    public async Task TheEstimateFromSeveralSessionsStillLowersTheLoad()
    {
        var plan = await StartAsync();
        // The bottom of the range with nothing left in reserve: less than what the range asks at its target effort.
        await SeedAsync(plan, 7, kg: 60m, fromEnd: 1, done: plan.Min, rir: 0m);
        await SeedAsync(plan, 3, kg: 60m, done: plan.Min, rir: 0m);

        var shown = await ShownAsync(plan);

        Assert.Equal("estimate", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.True(Prefilled(shown) < 60m);
    }

    [Theory]
    // The number is the help. The time that hurt used more of it than the normal one, or less.
    [InlineData(30, 40)]
    [InlineData(40, 30)]
    public async Task WithAssistanceAPainNeverComesWithLessHelp(int normal, int painful)
    {
        var plan = await StartAsync();
        await AsAssistedAsync(plan);
        await SeedAsync(plan, 7, kg: normal, fromEnd: 1);
        await SeedAsync(plan, 3, kg: painful, discomfort: "strong", sessionPain: true);

        var shown = await ShownAsync(plan);

        Assert.Equal(40m, Prefilled(shown));
        Assert.True(shown.GetProperty("increaseOnHold").GetBoolean());
    }

    /// <summary>The same with a target already written for the session: it may not ask for less help than the latest time.</summary>
    [Theory]
    [InlineData(25, false)]
    [InlineData(45, true)]
    public async Task WithAssistanceAHeldTargetIsOnlyShownWhenItIsNotHarder(int target, bool kept)
    {
        var plan = await StartAsync();
        await AsAssistedAsync(plan);
        await SeedAsync(plan, 7, kg: 40m, fromEnd: 1);
        await SeedAsync(plan, 3, kg: 30m, discomfort: "strong", sessionPain: true);
        await EditStoredAsync(plan.SessionId, plan.Exercise, item => item["targetLoadKg"] = (decimal)target);

        var shown = await ShownAsync(plan);

        Assert.Equal(kept ? target : null, (int?)Number(shown, "targetLoadKg"));
        if (!kept) Assert.Equal(40m, Prefilled(shown));
    }

    private Task<bool> AsAssistedAsync(Started plan) => InDbAsync(async db =>
    {
        (await db.ExerciseCatalog.SingleAsync(e => e.Id == plan.Exercise)).LoadMode = "Assisted";
        await db.SaveChangesAsync();
        return true;
    });

    [Fact]
    public async Task AStepLargerThanTheProgressionAllowsIsNotProposed()
    {
        var plan = await StartAsync();
        // The smallest step on 30 kg is more than the five percent the progression allows.
        await SeedAsync(plan, 7, kg: 30m, fromEnd: 1);
        await SeedAsync(plan, 3, kg: 30m);

        var shown = await ShownAsync(plan);

        Assert.NotEqual("increase", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ADeloadSessionNeverProposesMore(bool plannedBlock)
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7, fromEnd: 1);
        await SeedAsync(plan, 3);
        await InDbAsync(async db =>
        {
            var session = await db.PlannedSessions.SingleAsync(s => s.Id == plan.SessionId);
            if (plannedBlock) (await db.TrainingMesocycles.SingleAsync(m => m.Id == session.MesocycleId)).IsDeload = true;
            else
            {
                var root = JsonNode.Parse(session.PrescriptionJson)!.AsObject();
                root["adaptationDeload"] = true;
                session.PrescriptionJson = root.ToJsonString();
            }
            await db.SaveChangesAsync();
            return true;
        });

        var shown = await ShownAsync(plan);

        Assert.True(Prefilled(shown) <= 60m);
        Assert.True(shown.GetProperty("increaseOnHold").GetBoolean());
    }

    [Fact]
    public async Task APauseOfTheProgressionHoldsTheProposal()
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7, fromEnd: 1);
        await SeedAsync(plan, 3);
        await InDbAsync(async db =>
        {
            var row = await db.TrainingPlans.SingleAsync(p => p.UserId == plan.UserId);
            db.PlanAdaptations.Add(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = row.Id, ExerciseIds = [], AppliedAt = Now.AddDays(-2), EvidenceAt = Now.AddDays(-2), Explanation = "x",
                Kind = Trazo.Training.TrainingAutoAdaptationPolicy.DescribeKind(Trazo.Training.TrainingAutoAdaptationKind.HoldProgression)
            });
            await db.SaveChangesAsync();
            return true;
        });

        var shown = await ShownAsync(plan);

        Assert.True(Prefilled(shown) <= 60m);
        Assert.True(shown.GetProperty("increaseOnHold").GetBoolean());
    }

    // ------------------------------------------------------------------ one exercise, two repetition ranges

    private Task<bool> AskAsync(Started plan, Guid sessionId, int min, int max) =>
        EditStoredAsync(sessionId, plan.Exercise, i => { i["minRepetitions"] = min; i["maxRepetitions"] = max; i.Remove("targetLoadKg"); });

    [Fact]
    public async Task WorkOfALighterRangeCanBeRepeatedButEarnsNothingInAHeavierOne()
    {
        var plan = await StartAsync();
        await AskAsync(plan, plan.SessionId, 6, 8);
        await SeedAsync(plan, 7, fromEnd: 1, range: (10, 12));
        await SeedAsync(plan, 3, range: (10, 12));

        var shown = await ShownAsync(plan);

        Assert.Equal("repeat", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.Equal(60m, Prefilled(shown));
    }

    [Fact]
    public async Task ALoadOfAHeavierRangeIsNotProposedForALighterOne()
    {
        var plan = await StartAsync();
        await AskAsync(plan, plan.SessionId, 10, 12);
        await SeedAsync(plan, 7, fromEnd: 1, range: (3, 6));
        await SeedAsync(plan, 3, range: (3, 6));

        var shown = await ShownAsync(plan);

        Assert.Equal("recalibrate", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.Null(Prefilled(shown));
    }

    [Fact]
    public async Task EachRangeIsReadFromItsOwnWork()
    {
        var plan = await StartAsync();
        await AskAsync(plan, plan.SessionId, 10, 12);
        await SeedAsync(plan, 10, fromEnd: 1, range: (10, 12));
        await SeedAsync(plan, 7, range: (10, 12));
        // The latest work, heavier and in another range, does not decide the volume day.
        await SeedAsync(plan, 3, kg: 80m, fromEnd: 2, range: (6, 8));

        var shown = await ShownAsync(plan);

        Assert.Equal("increase", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.True(Prefilled(shown) is > 60m and < 70m, $"{Prefilled(shown)} kg");
    }

    // ------------------------------------------------------------------ a session left without exercises

    [Fact]
    public async Task ASessionTheLimitationsLeaveEmptyIsMarkedAndCannotBeCompletedUntilItHasExercises()
    {
        var (user, client, week) = await StartPlanAsync(profile: Strength());
        var sessionId = week.GetProperty("sessions")[0].GetProperty("id").GetGuid();
        await InDbAsync(async db =>
        {
            var session = await db.PlannedSessions.SingleAsync(s => s.Id == sessionId);
            // With only a barbell nothing can take the place of an overhead press.
            (await db.TrainingPlans.SingleAsync(p => p.UserId == user.Id)).AvailableEquipment = ["barbell"];
            var press = PlanTestCatalog.Candidates().Single(c => c.ExerciseId == "ohp");
            session.PrescriptionJson = PrescriptionJson.Serialize(
                [PrescriptionJson.Read(session.PrescriptionJson)[0] with
                    { ExerciseId = press.ExerciseId, Order = 1, PrimaryMuscleGroups = press.PrimaryMuscleGroups, SecondaryMuscleGroups = press.SecondaryMuscleGroups }]);
            await db.SaveChangesAsync();
            return true;
        });
        async Task<JsonElement> SessionAsync() => (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week")))
            .GetProperty("sessions").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == sessionId);

        (await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { "Shoulder" } })).EnsureSuccessStatusCode();

        var empty = await SessionAsync();
        Assert.Equal(0, empty.GetProperty("exercises").GetArrayLength());
        Assert.True(empty.GetProperty("needsReview").GetBoolean());
        var url = $"/api/v1/plans/current/sessions/{sessionId}";
        foreach (var outcome in new[] { "Completed", "Partial", "NotCompleted" })
        {
            var refused = await client.PostAsJsonAsync(url + "/log", new { outcome, nonCompletionReason = "Other", sets = Array.Empty<object>() });
            Assert.False(refused.IsSuccessStatusCode, await refused.Content.ReadAsStringAsync());
        }
        Assert.Equal("Planned", (await SessionAsync()).GetProperty("status").GetString());

        var added = await client.PostAsJsonAsync(url + "/exercises", new { exerciseId = "leg-curl", sets = 3 });
        Assert.True(added.StatusCode == HttpStatusCode.OK, await added.Content.ReadAsStringAsync());
        var fixedSession = await SessionAsync();
        Assert.False(fixedSession.GetProperty("needsReview").GetBoolean());
        var logged = await client.PostAsJsonAsync(url + "/log", new { outcome = "Completed", sets = CompleteSets(fixedSession) });
        Assert.True(logged.StatusCode == HttpStatusCode.OK, await logged.Content.ReadAsStringAsync());
    }

    /// <summary>Two sets prescribed: with one done each time nothing harder is shown, proposed or written ahead.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public async Task WithTwoSetsPrescribedOneDoneDoesNotEarnAnIncrease(int done, bool increases)
    {
        var plan = await StartAsync();
        await EditStoredAsync(plan.SessionId, plan.Exercise, i => i["sets"] = 2);
        await SeedAsync(plan, 7, fromEnd: 1);
        await SeedAsync(plan, 3);
        await InDbAsync(async db =>
        {
            foreach (var set in await db.WorkoutSetLogs.Where(s => s.ExerciseId == plan.Exercise && s.SetNumber > done).ToListAsync())
            {
                set.Completed = false;
                set.WeightKg = null;
                set.Repetitions = null;
                set.Rir = null;
                set.SkippedReason = "time";
            }
            await db.SaveChangesAsync();
            return true;
        });

        var shown = await ShownAsync(plan);

        Assert.Equal(increases ? "increase" : "repeat", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.Equal(increases, Prefilled(shown) > 60m);
    }

    // ------------------------------------------------------------------ strong discomfort in the adaptation

    private static async Task<JsonElement> LogAsync(Started plan, string? discomfort)
    {
        var week = await JsonAsync(await plan.Client.GetAsync("/api/v1/plans/current/week"));
        var session = week.GetProperty("sessions").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == plan.SessionId);
        var sets = session.GetProperty("exercises").EnumerateArray()
            .SelectMany(e => Enumerable.Range(1, e.GetProperty("sets").GetInt32()).Select(n => new
            {
                exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = n, weightKg = 60m,
                repetitions = e.GetProperty("maxRepetitions").GetInt32(), rir = 3, completed = true
            })).ToArray();
        var response = await plan.Client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{plan.SessionId}/log", new
        {
            outcome = "Completed", recovery = "Good", sets,
            exerciseFeedback = discomfort is null ? null : new Dictionary<string, object> { [plan.Exercise] = new { discomfort } }
        });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await JsonAsync(response)).GetProperty("adaptation");
    }

    private Task<decimal?> HighestTargetAsync(Started plan) => InDbAsync(async db =>
    {
        var pending = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.Id != plan.SessionId && s.Status == PlannedSessionStatus.Planned
                && db.TrainingPlans.Any(p => p.Id == s.PlanId && p.UserId == plan.UserId)).ToListAsync();
        return pending.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Where(e => e.ExerciseId == plan.Exercise).Max(e => e.TargetLoadKg);
    });

    [Theory]
    [InlineData(null, true)]
    [InlineData("mild", true)]
    [InlineData("strong", false)]
    public async Task AStrongDiscomfortStopsTheAutomaticIncrease(string? discomfort, bool increases)
    {
        var plan = await StartAsync();
        await SeedAsync(plan, 7);

        var report = await LogAsync(plan, discomfort);

        var advice = report.GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == plan.Exercise);
        Assert.Equal(increases, advice.GetProperty("action").GetString() == "IncreaseLoad");
        var highest = await HighestTargetAsync(plan);
        Assert.Equal(increases, highest > 60m);
    }

    // ------------------------------------------------------------------ a limitation declared mid-block

    private Task<List<PlannedSession>> SessionsAsync(Guid userId) => InDbAsync(db => db.PlannedSessions.AsNoTracking()
        .Where(s => db.TrainingPlans.Any(p => p.Id == s.PlanId && p.UserId == userId)).OrderBy(s => s.SequenceIndex).ToListAsync());

    private static HashSet<string> Banned(string area) =>
        LimitationRules.ExcludedExerciseIds([area], PlanTestCatalog.Candidates(),
            ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"]).ToHashSet(StringComparer.OrdinalIgnoreCase);

    [Theory]
    [InlineData("Shoulder")]
    [InlineData("Knee")]
    [InlineData("LowerBack")]
    public async Task ADeclaredLimitationLeavesNoRuledOutExerciseInAnyPendingSession(string area)
    {
        var (user, client, week) = await StartPlanAsync(profile: Strength());
        var first = week.GetProperty("sessions")[0];
        (await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{first.GetProperty("id").GetGuid()}/log",
            new { outcome = "Completed", sets = CompleteSets(first) })).EnsureSuccessStatusCode();
        var before = await SessionsAsync(user.Id);

        var response = await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { area } });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        var after = await SessionsAsync(user.Id);
        var banned = Banned(area);
        var presses = LimitationRules.PressIds(PlanTestCatalog.Candidates());
        foreach (var (was, now) in before.Zip(after))
        {
            if (was.Status != PlannedSessionStatus.Planned)
            {
                Assert.Equal(was.PrescriptionJson, now.PrescriptionJson); // what was done is history
                continue;
            }
            var exercises = PrescriptionJson.Read(now.PrescriptionJson);
            Assert.DoesNotContain(exercises, e => banned.Contains(e.ExerciseId));
            if (area == "Shoulder")
                Assert.All(exercises.Where(e => presses.Contains(e.ExerciseId)), e =>
                {
                    Assert.True(e.MinRepetitions >= LimitationRules.ShoulderPressMinimumRepetitions, $"{e.ExerciseId} {e.MinRepetitions}");
                    Assert.True(e.TargetRepetitionsInReserve >= 2m);
                    Assert.Null(e.TargetLoadKg);
                });
            // What the limitation does not touch is left exactly as it was.
            foreach (var kept in PrescriptionJson.Read(was.PrescriptionJson)
                         .Where(e => !banned.Contains(e.ExerciseId) && !(area == "Shoulder" && presses.Contains(e.ExerciseId))))
            {
                var same = exercises.Single(e => e.ExerciseId == kept.ExerciseId);
                Assert.Equal((kept.Sets, kept.MinRepetitions, kept.MaxRepetitions, kept.TargetRepetitionsInReserve, kept.TargetLoadKg),
                    (same.Sets, same.MinRepetitions, same.MaxRepetitions, same.TargetRepetitionsInReserve, same.TargetLoadKg));
            }
        }
    }

    [Fact]
    public async Task TheRecordSaysWhatWasWithdrawnForLackOfAReplacement()
    {
        var (user, client, _) = await StartPlanAsync(profile: Strength());

        (await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { "Shoulder" } })).EnsureSuccessStatusCode();

        var record = await InDbAsync(db => db.PlanAdaptations.AsNoTracking().Where(a => a.Kind.Contains("limitation")).SingleAsync());
        Assert.Contains("se retiraron", record.Explanation);
        Assert.Contains("(Hombro)", record.Explanation);
        Assert.NotNull(record.ChangesJson);
        NewTextsInBothLanguagesTests.AssertEnglish(record.Explanation, "limitations");
    }

    [Fact]
    public async Task AShoulderLimitationHoldsForAnEditMadeAfterwards()
    {
        var (user, client, _) = await StartPlanAsync(profile: Strength());
        (await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { "Shoulder" } })).EnsureSuccessStatusCode();
        var presses = LimitationRules.PressIds(PlanTestCatalog.Candidates());
        var banned = Banned("Shoulder");
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var session = week.GetProperty("sessions").EnumerateArray().First(s => !s.GetProperty("exercises").EnumerateArray()
            .Any(e => presses.Contains(e.GetProperty("exerciseId").GetString()!)));
        var press = presses.First(p => !banned.Contains(p));

        var added = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetGuid()}/exercises",
            new { exerciseId = press, sets = 3, minRepetitions = 3, maxRepetitions = 5, targetRir = 0 });

        Assert.True(added.StatusCode == HttpStatusCode.OK, await added.Content.ReadAsStringAsync());
        var item = (await JsonAsync(added)).GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == press);
        Assert.Equal(LimitationRules.ShoulderPressMinimumRepetitions, item.GetProperty("minRepetitions").GetInt32());
        Assert.Equal(2m, item.GetProperty("targetRir").GetDecimal());
    }

    [Fact]
    public async Task APressSwappedInKeepsTheShoulderRange_AndDoesNotStartFromALoadOfAHeavierOne()
    {
        var (user, client, week) = await StartPlanAsync(profile: Strength());
        var presses = LimitationRules.PressIds(PlanTestCatalog.Candidates());
        var session = week.GetProperty("sessions").EnumerateArray().First(s => s.GetProperty("exercises").EnumerateArray()
            .Any(e => presses.Contains(e.GetProperty("exerciseId").GetString()!)));
        var sessionId = session.GetProperty("id").GetGuid();
        var press = session.GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("exerciseId").GetString()!).First(presses.Contains);
        var url = $"/api/v1/plans/current/sessions/{sessionId}/exercises/{press}";
        (await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { "Shoulder" } })).EnsureSuccessStatusCode();
        var current = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("sessions").EnumerateArray()
            .Single(s => s.GetProperty("id").GetGuid() == sessionId).GetProperty("exercises").EnumerateArray()
            .Select(e => e.GetProperty("exerciseId").GetString()!).First(presses.Contains);
        url = $"/api/v1/plans/current/sessions/{sessionId}/exercises/{current}";
        var alternatives = (await JsonAsync(await client.GetAsync(url + "/alternatives?limit=10"))).GetProperty("alternatives").EnumerateArray()
            .Select(a => a.GetProperty("exerciseId").GetString()!).Where(presses.Contains).ToList();
        Assert.NotEmpty(alternatives);
        var replacement = alternatives[0];
        // The replacement was only ever done heavy, for three repetitions.
        await InDbAsync(async db =>
        {
            var plan = await db.TrainingPlans.SingleAsync(p => p.UserId == user.Id);
            var other = await db.PlannedSessions.Where(s => s.PlanId == plan.Id).OrderByDescending(s => s.SequenceIndex).FirstAsync();
            var log = new WorkoutLog
            {
                Id = Guid.NewGuid(), UserId = user.Id, PlanId = plan.Id, PlannedSessionId = other.Id, LoggedAt = Now.AddDays(-3),
                PerformedAt = Now.AddDays(-3), PerformedOn = DateOnly.FromDateTime(Now.AddDays(-3).UtcDateTime), TimeZoneId = "UTC",
                Outcome = WorkoutOutcome.Completed, Recovery = "Good"
            };
            log.Sets.Add(new WorkoutSetLog
            {
                Id = Guid.NewGuid(), WorkoutLogId = log.Id, ExerciseId = replacement, SetNumber = 1, WeightKg = 80m, Repetitions = 3, Rir = 1m, Completed = true
            });
            db.WorkoutLogs.Add(log);
            await db.SaveChangesAsync();
            return true;
        });

        var swapped = await client.PostAsJsonAsync(url + "/swap", new { replacementExerciseId = replacement });
        Assert.True(swapped.StatusCode == HttpStatusCode.OK, await swapped.Content.ReadAsStringAsync());

        var shown = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("sessions").EnumerateArray()
            .Single(s => s.GetProperty("id").GetGuid() == sessionId).GetProperty("exercises").EnumerateArray()
            .Single(e => e.GetProperty("exerciseId").GetString() == replacement);
        Assert.True(shown.GetProperty("minRepetitions").GetInt32() >= LimitationRules.ShoulderPressMinimumRepetitions);
        Assert.Equal("recalibrate", Text(shown.GetProperty("lastPerformance"), "suggestionBasis"));
        Assert.Null(Prefilled(shown));
    }

    [Fact]
    public async Task APlanWithoutLimitationsIsNotRewritten()
    {
        var (user, client, _) = await StartPlanAsync(profile: Strength());
        var before = await SessionsAsync(user.Id);

        (await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = Array.Empty<string>() })).EnsureSuccessStatusCode();

        Assert.Equal(before.Select(s => s.PrescriptionJson), (await SessionsAsync(user.Id)).Select(s => s.PrescriptionJson));
    }
}

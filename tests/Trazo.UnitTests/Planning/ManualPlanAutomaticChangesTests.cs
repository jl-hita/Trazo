using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Billing;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// A plan the user wrote is never changed by the engine, whatever the subscription: the origin of the plan decides, not the plan the
/// person has. These tests run with billing enforced and compare the stored prescription of every pending session before and after the
/// workouts, so any automatic write (loads, sets, reserve, deload, easing back in) is seen. The generated plan runs the same scenarios
/// and must keep adapting. The fixed clock is Monday 2026-11-16, 08:00.
/// </summary>
public sealed class ManualPlanAutomaticChangesTests() : PlansApiBase(enforced: true)
{
    private static object BenchThreeTimes() => new
    {
        name = "Press", totalWeeks = 6, days = new object[]
        {
            new { day = "Monday", title = "A", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 } } },
            new { day = "Tuesday", title = "B", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 } } },
            new { day = "Wednesday", title = "C", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 } } }
        }
    };

    private static object ManualPlan(string? mode = null) => new
    {
        name = "Mi plan", totalWeeks = 6, schedulingMode = mode, days = mode == "Sequence"
            ? new object[]
            {
                new { title = "A", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 }, new { exerciseId = "ohp", sets = 3 } } },
                new { title = "B", exercises = new object[] { new { exerciseId = "squat", sets = 4, minRepetitions = 5, maxRepetitions = 8 }, new { exerciseId = "bench-press", sets = 3 } } },
                new { title = "C", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 }, new { exerciseId = "squat", sets = 3 } } }
            }
            : new object[]
            {
                new { day = "Monday", title = "A", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 }, new { exerciseId = "ohp", sets = 3 } } },
                new { day = "Wednesday", title = "B", exercises = new object[] { new { exerciseId = "squat", sets = 4, minRepetitions = 5, maxRepetitions = 8 }, new { exerciseId = "bench-press", sets = 3 } } },
                new { day = "Friday", title = "C", exercises = new object[] { new { exerciseId = "bench-press", sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 }, new { exerciseId = "squat", sets = 3 } } },
                new { day = "Saturday", title = "D", exercises = new object[] { new { exerciseId = "squat", sets = 3 }, new { exerciseId = "ohp", sets = 3 } } }
            }
    };

    private enum Kind { Manual, Generated }

    /// <summary>Creates the plan with an active subscription and, for a user without Premium, lets it lapse afterwards.</summary>
    private async Task<(TrazoUser User, HttpClient Client, Guid PlanId)> StartAsync(string email, Kind kind, bool premium, string? mode = null, bool benchOnly = false)
    {
        var user = await AddUserAsync(email, subscribed: true);
        var client = ClientFor(user);
        var created = kind == Kind.Manual
            ? await client.PostAsJsonAsync("/api/v1/plans/manual", benchOnly ? BenchThreeTimes() : ManualPlan(mode))
            : await client.PostAsJsonAsync("/api/v1/plans", Profile());
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        if (!premium) await ExpireAsync(user.Id);
        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Equal(kind.ToString(), plan.GetProperty("origin").GetString());
        return (user, client, plan.GetProperty("id").GetGuid());
    }

    private async Task ExpireAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var subscription = await db.Subscriptions.SingleAsync(x => x.UserId == userId);
        subscription.Status = SubscriptionStatus.Expired;
        subscription.ExpiresAt = Now.AddSeconds(-1);
        await db.SaveChangesAsync();
    }

    private static async Task<List<JsonElement>> SessionsAsync(HttpClient client)
    {
        var block = await JsonAsync(await client.GetAsync("/api/v1/plans/current/block"));
        return block.GetProperty("weeks").EnumerateArray().SelectMany(w => w.GetProperty("sessions").EnumerateArray())
            .OrderBy(s => s.GetProperty("sequenceIndex").GetInt32()).ToList();
    }

    /// <summary>A workout that makes the engine want to act: a few hard sets to failure, cut short, with insufficient recovery.</summary>
    private static Task<HttpResponseMessage> LogStressedAsync(HttpClient client, JsonElement session, DateTimeOffset at) =>
        client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log", new
        {
            outcome = "Partial", nonCompletionReason = "Fatigue", recovery = "Insufficient", sessionRpe = 10, performedAt = at,
            sets = session.GetProperty("exercises").EnumerateArray().Select(e => new
            {
                exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = 1, weightKg = 50m, repetitions = 6, rir = 0, completed = true
            }).ToArray()
        });

    private static Task<HttpResponseMessage> LogAtTopAsync(
        HttpClient client, JsonElement session, DateTimeOffset at, decimal kg = 60m, int reps = 10, bool pain = false, decimal? rpe = null) =>
        client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log", new
        {
            outcome = "Completed", performedAt = at, sessionRpe = rpe,
            sets = session.GetProperty("exercises").EnumerateArray().SelectMany(e => Enumerable.Range(1, e.GetProperty("sets").GetInt32()).Select(n => new
            {
                exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = n, weightKg = kg, repetitions = reps, rir = 2, completed = true,
                painReported = pain && e.GetProperty("exerciseId").GetString() == "bench-press" && n == 1
            })).ToArray()
        });

    private async Task<Dictionary<Guid, string>> PendingAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        return await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == planId && s.Status == PlannedSessionStatus.Planned)
            .ToDictionaryAsync(s => s.Id, s => s.PrescriptionJson);
    }

    private async Task<List<string>> AdaptationKindsAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        return await db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId == planId).OrderBy(a => a.AppliedAt).Select(a => a.Kind).ToListAsync();
    }

    private async Task<int> WorkoutLogsAsync(Guid planId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().WorkoutLogs.CountAsync(l => l.PlanId == planId);
    }

    private static string Digest(IEnumerable<KeyValuePair<Guid, string>> sessions, IEnumerable<string> kinds) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join("|", sessions.Select(s => s.Value).Order(StringComparer.Ordinal)) + "#" + string.Join(",", kinds.Order(StringComparer.Ordinal)))))[..16];

    // ------------------------------------------------------------------ manual plans: nothing is written

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, "Sequence")]
    public async Task AManualPlanIsNeverRewrittenByWorkouts_WhateverTheSubscription(bool premium, string? mode)
    {
        var (_, client, planId) = await StartAsync($"manual-{premium}-{mode}@example.com", Kind.Manual, premium, mode);
        var sessions = await SessionsAsync(client);
        var before = await PendingAsync(planId);

        for (var i = 0; i < 3; i++)
        {
            var logged = await LogStressedAsync(client, sessions[i], Now.AddHours(-6 + i));
            Assert.Equal(HttpStatusCode.OK, logged.StatusCode); // the workout is saved
            var adaptation = (await JsonAsync(logged)).GetProperty("adaptation");
            Assert.Empty(adaptation.GetProperty("applied").EnumerateArray());
            // Analysis stays where it was available: Premium reads each exercise, free users are told it is a Premium help.
            Assert.Equal(!premium, adaptation.GetProperty("locked").GetBoolean());
            if (premium) Assert.NotEmpty(adaptation.GetProperty("exercises").EnumerateArray());
        }

        var after = await PendingAsync(planId);
        foreach (var (id, json) in before.Where(s => after.ContainsKey(s.Key)))
            Assert.Equal(json, after[id]); // not one pending session changed: no load, sets, reserve, deload
        Assert.Equal(3, before.Count - after.Count);
        // and the engine recorded no change: all that is kept is that each session was read
        Assert.All(await AdaptationKindsAsync(planId), kind => Assert.Equal("review", kind));
        Assert.Equal(3, await WorkoutLogsAsync(planId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SkippingAManualSessionForAPhysicalReasonChangesNothing(bool premium)
    {
        var (_, client, planId) = await StartAsync($"manual-skip-{premium}@example.com", Kind.Manual, premium);
        var sessions = await SessionsAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[0], Now.AddHours(-5))).StatusCode);
        var before = await PendingAsync(planId);

        foreach (var (reason, index) in new[] { ("Illness", 1), ("Fatigue", 2) })
        {
            var skipped = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{sessions[index].GetProperty("id").GetString()}/skip", new { reason });
            Assert.Equal(HttpStatusCode.OK, skipped.StatusCode);
            Assert.False((await JsonAsync(skipped)).GetProperty("adapted").GetBoolean());
        }

        var after = await PendingAsync(planId);
        foreach (var (id, json) in after) Assert.Equal(before[id], json);
        Assert.All(await AdaptationKindsAsync(planId), kind => Assert.Contains(kind, new[] { "skip", "review" })); // the skip itself and, at most, a reading of it
    }

    [Fact]
    public async Task AManualSessionAfterALongAbsenceIsNotLightenedByTheEngine_ButTheAdviceIsStillGiven()
    {
        var (_, client, planId) = await StartAsync("manual-reentry@example.com", Kind.Manual, premium: true, "Sequence");
        var sessions = await SessionsAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[0], Now.AddHours(-1))).StatusCode);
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
        var before = await PendingAsync(planId);

        var next = await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"));
        var reentry = next.GetProperty("reentry");
        Assert.False(reentry.GetProperty("applied").GetBoolean());
        Assert.NotEqual("", reentry.GetProperty("message").GetString());

        Assert.Equal(before, await PendingAsync(planId));
        Assert.DoesNotContain("reentry", await AdaptationKindsAsync(planId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadOnlyLoadProposalsKeepWorkingInAManualPlan_WithoutWritingTheTarget(bool premium)
    {
        var (_, client, planId) = await StartAsync($"manual-proposal-{premium}@example.com", Kind.Manual, premium, benchOnly: true);
        var sessions = await SessionsAsync(client);
        var before = await PendingAsync(planId);
        // The bench press of every session asks the same range: two sessions at the top of it with the reserve written down.
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[0], Now.AddHours(-6))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[1], Now.AddHours(-5))).StatusCode);

        var next = await JsonAsync(await client.GetAsync("/api/v1/plans/current/next")); // what the app opens
        var bench = next.GetProperty("session").GetProperty("exercises").EnumerateArray().First(e => e.GetProperty("exerciseId").GetString() == "bench-press");
        Assert.Equal(JsonValueKind.Null, bench.GetProperty("targetLoadKg").ValueKind); // nothing was written into the plan
        var last = bench.GetProperty("lastPerformance");
        Assert.Equal(60m, last.GetProperty("suggestedLoadKg").GetDecimal() - (premium ? 2.5m : 0m)); // Premium proposes the step; everyone gets the last load
        Assert.Equal(premium ? "increase" : "repeat", last.GetProperty("suggestionBasis").GetString());
        var after = await PendingAsync(planId);
        foreach (var (id, json) in after) Assert.Equal(before[id], json); // the proposal is read, never written into the plan
    }

    [Fact]
    public async Task APainReportInAManualPlanKeepsTheProtections_AndNoIncreaseIsProposed()
    {
        var (_, client, planId) = await StartAsync("manual-pain@example.com", Kind.Manual, premium: true, benchOnly: true);
        var sessions = await SessionsAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[0], Now.AddHours(-6))).StatusCode);
        var before = await PendingAsync(planId);
        var painful = await LogAtTopAsync(client, sessions[1], Now.AddHours(-5), pain: true);
        Assert.Equal(HttpStatusCode.OK, painful.StatusCode);
        var adaptation = (await JsonAsync(painful)).GetProperty("adaptation");
        Assert.Empty(adaptation.GetProperty("applied").EnumerateArray());
        var advice = adaptation.GetProperty("exercises").EnumerateArray().First(e => e.GetProperty("exerciseId").GetString() == "bench-press");
        Assert.Equal("HoldAndReview", advice.GetProperty("action").GetString()); // the analysis still sees the pain

        using (var scope = _factory.Services.CreateScope())
            Assert.NotEmpty(await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().PainHolds.AsNoTracking().ToListAsync()); // the pause is opened
        var after = await PendingAsync(planId);
        foreach (var (id, json) in after.Where(s => before.ContainsKey(s.Key))) Assert.Equal(before[id], json);

        var next = await JsonAsync(await client.GetAsync("/api/v1/plans/current/next")); // what the app opens
        var bench = next.GetProperty("session").GetProperty("exercises").EnumerateArray().First(e => e.GetProperty("exerciseId").GetString() == "bench-press");
        var suggested = bench.GetProperty("lastPerformance").GetProperty("suggestedLoadKg");
        Assert.True(suggested.ValueKind == JsonValueKind.Null || suggested.GetDecimal() <= 60m); // never above what was lifted
    }


    // ------------------------------------------------------------------ manual plans: the pause of the progression and the history

    private static JsonElement Bench(JsonElement next) =>
        next.GetProperty("session").GetProperty("exercises").EnumerateArray().First(e => e.GetProperty("exerciseId").GetString() == "bench-press");

    private async Task MoveLogAsync(Guid planId, int index, TimeSpan back)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var log = (await db.WorkoutLogs.Where(l => l.PlanId == planId).ToListAsync()).OrderBy(l => l.PerformedAt).ElementAt(index);
        log.PerformedAt -= back;
        log.PerformedOn = DateOnly.FromDateTime(log.PerformedAt.UtcDateTime);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// A very hard session (effort 9) pauses the progression for seven days. In a manual plan no row records it: it is read from the
    /// workouts, so the proposal stays on the last load, nothing is written and nothing claims an adaptation was applied.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStressSessionPausesTheLoadProposalsOfAManualPlanForSevenDays_ThenTheyCanRiseAgain(bool premium)
    {
        var (_, client, planId) = await StartAsync($"manual-hold-{premium}@example.com", Kind.Manual, premium, benchOnly: true);
        var sessions = await SessionsAsync(client);
        var before = await PendingAsync(planId);

        var hard = await LogAtTopAsync(client, sessions[0], Now.AddHours(-6), rpe: 9);
        Assert.Equal(HttpStatusCode.OK, hard.StatusCode);
        Assert.Empty((await JsonAsync(hard)).GetProperty("adaptation").GetProperty("applied").EnumerateArray());
        var normal = await LogAtTopAsync(client, sessions[1], Now.AddHours(-5));
        Assert.Equal(HttpStatusCode.OK, normal.StatusCode);
        if (premium)
        {
            var advice = (await JsonAsync(normal)).GetProperty("adaptation").GetProperty("exercises").EnumerateArray()
                .First(e => e.GetProperty("exerciseId").GetString() == "bench-press");
            Assert.NotEqual("IncreaseLoad", advice.GetProperty("action").GetString()); // the pause is still running
        }

        // What the app shows: the last load, never a step above it, whatever the subscription.
        var paused = Bench(await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("lastPerformance");
        Assert.Equal(60m, paused.GetProperty("suggestedLoadKg").GetDecimal());
        Assert.Equal("repeat", paused.GetProperty("suggestionBasis").GetString());

        // Nothing was written: no prescription changed and no row says that the engine paused or changed anything.
        foreach (var (id, json) in (await PendingAsync(planId)).Where(s => before.ContainsKey(s.Key))) Assert.Equal(before[id], json);
        Assert.All(await AdaptationKindsAsync(planId), kind => Assert.Equal("review", kind));

        // Eight days after the hard session the pause is over: Premium proposes the step again, the others keep the last load.
        await MoveLogAsync(planId, 0, TimeSpan.FromDays(8));
        var later = Bench(await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("lastPerformance");
        Assert.Equal(premium ? "increase" : "repeat", later.GetProperty("suggestionBasis").GetString());
        Assert.Equal(premium ? 62.5m : 60m, later.GetProperty("suggestedLoadKg").GetDecimal());
    }

    [Fact]
    public async Task APauseDoesNotSpreadToAGeneratedPlan_AndAGeneratedPlanKeepsItsOwnRow()
    {
        var (_, client, planId) = await StartAsync("generated-hold@example.com", Kind.Generated, premium: true);
        var sessions = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("sessions").EnumerateArray().ToList();
        Assert.Equal(HttpStatusCode.OK, (await LogStressedAsync(client, sessions[0], Now.AddHours(-6))).StatusCode);
        // The rows of a generated plan are the engine's own record, as before: a pause is written there.
        var kinds = await AdaptationKindsAsync(planId);
        Assert.Contains(kinds, kind => kind is "hold_progression" or "deload" or "reduction_sets" or "raise_reserve");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheHistoryOfAManualPlanListsTheReviewedSessions_WithoutCountingThemAsChanges(bool premium)
    {
        var (_, client, planId) = await StartAsync($"manual-history-{premium}@example.com", Kind.Manual, premium, benchOnly: true);
        var sessions = await SessionsAsync(client);
        var before = await PendingAsync(planId);
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[0], Now.AddHours(-6))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[1], Now.AddHours(-5))).StatusCode);

        var history = await JsonAsync(await client.GetAsync("/api/v1/plans/current/adaptations"));
        Assert.Equal(premium, history.GetProperty("automatic").GetBoolean());
        // The description of each session is for everyone, so both are told the session was read and neither is told it was changed.
        var reviewed = 2;
        Assert.Equal(reviewed, history.GetProperty("reviews").GetInt32());
        Assert.Equal(0, history.GetProperty("changes").GetInt32());
        Assert.Equal(0, history.GetProperty("sessionsAdjusted").GetInt32());
        var entries = history.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(reviewed, entries.Count);
        Assert.All(entries, entry =>
        {
            Assert.Equal("review", entry.GetProperty("kind").GetString());
            Assert.False(entry.GetProperty("changed").GetBoolean()); // read, not modified
            Assert.Equal(0, entry.GetProperty("sessionsChanged").GetInt32());
            Assert.Empty(entry.GetProperty("exercises").EnumerateArray());
        });
        using (var scope = _factory.Services.CreateScope())
        {
            var rows = await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().PlanAdaptations.AsNoTracking().Where(a => a.PlanId == planId).ToListAsync();
            Assert.All(rows, row => { Assert.Null(row.Source); Assert.Null(row.ChangesJson); }); // no change of prescription is attributed to the engine
        }
        foreach (var (id, json) in (await PendingAsync(planId)).Where(s => before.ContainsKey(s.Key))) Assert.Equal(before[id], json);
    }

    [Fact]
    public async Task AManualPhysicalSkipSaysThatTheReasonIsKeptAndThePlanIsNotModified()
    {
        var (_, client, _) = await StartAsync("manual-skip-text@example.com", Kind.Manual, premium: true);
        var sessions = await SessionsAsync(client);
        var skipped = await JsonAsync(await client.PostAsJsonAsync(
            $"/api/v1/plans/current/sessions/{sessions[0].GetProperty("id").GetString()}/skip", new { reason = "Fatigue" }));
        var message = skipped.GetProperty("message").GetString()!;
        Assert.Contains("no se modifica automáticamente", message);
        Assert.DoesNotContain("tiene en cuenta", message);
    }


    // ------------------------------------------------------------------ manual plans: what Free and Premium are given

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AManualWorkoutIsDescribedForEveryone_AndTheRecommendationsAreOnlyPremium(bool premium)
    {
        var (_, client, planId) = await StartAsync($"manual-describe-{premium}@example.com", Kind.Manual, premium, benchOnly: true);
        var sessions = await SessionsAsync(client);
        var before = await PendingAsync(planId);

        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[0], Now.AddHours(-6))).StatusCode);
        var logged = await LogAtTopAsync(client, sessions[1], Now.AddHours(-5));
        Assert.Equal(HttpStatusCode.OK, logged.StatusCode);
        var body = await JsonAsync(logged);
        var report = body.GetProperty("adaptation");

        // Everyone: the session is read and told, the workout is in the result, nothing is applied.
        Assert.NotEqual("none", report.GetProperty("sessionAction").GetString());
        Assert.False(string.IsNullOrWhiteSpace(report.GetProperty("sessionExplanation").GetString()));
        Assert.Empty(report.GetProperty("applied").EnumerateArray());
        Assert.Equal("Completed", body.GetProperty("session").GetProperty("status").GetString());
        var exercises = report.GetProperty("exercises").EnumerateArray().ToList();
        if (premium)
        {
            Assert.False(report.GetProperty("locked").GetBoolean());
            Assert.NotEmpty(exercises); // the advice on each exercise
        }
        else
        {
            Assert.True(report.GetProperty("locked").GetBoolean()); // the app says what Premium adds
            // No recommendation of progression: no load and no repetitions proposed, and only protections (holds) can be listed.
            Assert.All(exercises, e =>
            {
                Assert.Equal("HoldAndReview", e.GetProperty("action").GetString());
                Assert.Equal(JsonValueKind.Null, e.GetProperty("nextLoadKg").ValueKind);
            });
        }

        // History and statistics are open to both; the review is recorded and is not counted as a change.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plans/progress")).StatusCode);
        var history = await JsonAsync(await client.GetAsync("/api/v1/plans/current/adaptations"));
        Assert.Equal(2, history.GetProperty("reviews").GetInt32());
        Assert.Equal(0, history.GetProperty("changes").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plans/current/history")).StatusCode);
        // Advanced recommendations are Premium.
        var recommendations = await JsonAsync(await client.GetAsync("/api/v1/plans/current/recommendations"));
        Assert.Equal(!premium, recommendations.GetProperty("locked").GetBoolean());

        // Nothing was written into the plan and nothing says that the engine applied something.
        foreach (var (id, json) in (await PendingAsync(planId)).Where(s => before.ContainsKey(s.Key))) Assert.Equal(before[id], json);
        Assert.All(await AdaptationKindsAsync(planId), kind => Assert.Equal("review", kind));
    }

    [Fact]
    public async Task AFreeManualWorkoutWithPainKeepsTheProtection_AndIsToldNoLoadToRaise()
    {
        var (_, client, planId) = await StartAsync("manual-free-pain@example.com", Kind.Manual, premium: false, benchOnly: true);
        var sessions = await SessionsAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await LogAtTopAsync(client, sessions[0], Now.AddHours(-6))).StatusCode);
        var before = await PendingAsync(planId);
        var painful = await LogAtTopAsync(client, sessions[1], Now.AddHours(-5), pain: true);
        Assert.Equal(HttpStatusCode.OK, painful.StatusCode);
        var report = (await JsonAsync(painful)).GetProperty("adaptation");
        var advice = report.GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == "bench-press");
        Assert.Equal("HoldAndReview", advice.GetProperty("action").GetString());
        Assert.Equal(JsonValueKind.Null, advice.GetProperty("nextLoadKg").ValueKind);
        using (var scope = _factory.Services.CreateScope())
            Assert.NotEmpty(await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().PainHolds.AsNoTracking().ToListAsync());
        foreach (var (id, json) in (await PendingAsync(planId)).Where(s => before.ContainsKey(s.Key))) Assert.Equal(before[id], json);
    }

    [Fact]
    public async Task TheLockedMessageIsTheSameWhereverItIsShown_AndDoesNotPromiseAutomaticChanges()
    {
        Assert.DoesNotContain("adaptación automática", Trazo.Infrastructure.Planning.TrainingPlanService.AdaptationLockedMessage);
        Assert.Contains("bajo tu control", Trazo.Infrastructure.Planning.TrainingPlanService.AdaptationLockedMessage);
        // and it reads in every language of the app, not left in Spanish
        foreach (var language in Enum.GetValues<Trazo.Application.Localization.AppLanguage>().Where(l => l != Trazo.Application.Localization.AppLanguage.Es))
            Assert.NotEqual(Trazo.Infrastructure.Planning.TrainingPlanService.AdaptationLockedMessage,
                Trazo.Application.Localization.Localizer.Translate(Trazo.Infrastructure.Planning.TrainingPlanService.AdaptationLockedMessage, language));
        await Task.CompletedTask;
    }

    // ------------------------------------------------------------------ generated plans: nothing changes

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AGeneratedPlanKeepsAdaptingWithPremium_AndIsLockedWithout(bool premium)
    {
        var (_, client, planId) = await StartAsync($"generated-{premium}@example.com", Kind.Generated, premium);
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var sessions = week.GetProperty("sessions").EnumerateArray().ToList();
        var before = await PendingAsync(planId);

        var results = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            results.Add((await LogStressedAsync(client, sessions[i], Now.AddHours(-6 + i))).StatusCode);

        var after = await PendingAsync(planId);
        var kinds = await AdaptationKindsAsync(planId);
        if (!premium)
        {
            Assert.All(results, status => Assert.Equal(HttpStatusCode.PaymentRequired, status)); // a lapsed generated plan cannot be used
            Assert.Equal(before, after);
            Assert.Empty(kinds);
            return;
        }
        Assert.Contains(HttpStatusCode.OK, results);
        Assert.NotEmpty(kinds);
        Assert.Contains("load_carry", kinds); // the loads of the next sessions are written
        Assert.Contains(after.Where(s => before.ContainsKey(s.Key)), s => s.Value != before[s.Key]); // future sessions did change
    }

    /// <summary>
    /// The same workouts on a plan of origin Generated whose prescription is fixed (a generated plan picks a random seed, so it cannot be
    /// compared). The result can be compared byte for byte with what the engine did before the guard existed: the digest is written when
    /// DIGEST_OUT is set.
    /// </summary>
    [Fact]
    public async Task AGeneratedPlanWithAFixedPrescriptionIsAdaptedExactlyAsBefore()
    {
        var user = await AddUserAsync("generated-fixed@example.com", subscribed: true);
        var client = ClientFor(user);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans/manual", ManualPlan())).StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            foreach (var plan in await db.TrainingPlans.ToListAsync()) plan.Origin = TrainingPlanOrigin.Generated;
            await db.SaveChangesAsync();
        }
        var planId = (await JsonAsync(await client.GetAsync("/api/v1/plans/current"))).GetProperty("id").GetGuid();
        var sessions = await SessionsAsync(client);
        var before = await PendingAsync(planId);

        var applied = new List<string>();
        foreach (var (session, i) in sessions.Take(3).Select((s, i) => (s, i)))
        {
            var logged = await LogStressedAsync(client, session, Now.AddHours(-6 + i));
            Assert.Equal(HttpStatusCode.OK, logged.StatusCode);
            var report = (await JsonAsync(logged)).GetProperty("adaptation");
            applied.AddRange(report.GetProperty("applied").EnumerateArray().Select(a => a.GetProperty("kind").GetString()!));
            applied.AddRange(report.GetProperty("exercises").EnumerateArray()
                .Select(e => e.GetProperty("exerciseId").GetString() + ":" + e.GetProperty("action").GetString() + ":" + e.GetProperty("nextLoadKg")));
        }

        var after = await PendingAsync(planId);
        var kinds = await AdaptationKindsAsync(planId);
        Assert.Contains("load_carry", kinds);
        Assert.Contains(after.Where(s => before.ContainsKey(s.Key)), s => s.Value != before[s.Key]);
        if (Environment.GetEnvironmentVariable("DIGEST_OUT") is { Length: > 0 } digestFile)
            File.AppendAllText(digestFile, $"generated-fixed {Digest(after, kinds.Concat(applied))} kinds={string.Join(",", kinds.Order(StringComparer.Ordinal))}{Environment.NewLine}");
    }
}

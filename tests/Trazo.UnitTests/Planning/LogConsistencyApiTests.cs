using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// Phase 1, PR 1d: what a session log may say (result against sets), and what happens when the same request or the same skip arrives again.
/// SQLite and the test catalog; the paths are the same on PostgreSQL.
/// </summary>
public sealed class LogConsistencyApiTests() : PlansApiBase(enforced: false)
{
    private static string LogUrl(JsonElement session) => $"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log";
    private static string SkipUrl(JsonElement session) => $"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/skip";

    private static object[] Sets(JsonElement session, int done, int weight = 50) => session.GetProperty("exercises").EnumerateArray()
        .SelectMany(e => Enumerable.Range(1, e.GetProperty("sets").GetInt32()).Select(n => new
        {
            exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = n, weightKg = weight, repetitions = 8, rir = 2m, completed = true
        })).Select((s, i) => (object)(i < done ? s : new
        {
            s.exerciseId, s.setNumber, s.weightKg, repetitions = (int?)null, rir = (decimal?)null, completed = false, skippedReason = "time"
        })).ToArray();

    private async Task<(HttpClient Client, List<JsonElement> Sessions)> StartAsync(string email)
    {
        var (_, client, week) = await StartPlanAsync(email);
        return (client, week.GetProperty("sessions").EnumerateArray().ToList());
    }

    private async Task<(int Logs, int Adaptations)> CountsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        return (await db.WorkoutLogs.CountAsync(), await db.PlanAdaptations.CountAsync());
    }

    // ------------------------------------------------------------------ result against sets

    [Theory]
    [InlineData("Completed", 100, true)]   // everything done
    [InlineData("Completed", 1, true)]     // one set done and the rest left out: the person's call, not the server's
    [InlineData("Partial", 1, true)]
    [InlineData("Partial", 100, true)]
    [InlineData("NotCompleted", 0, true)]  // nothing done
    [InlineData("Completed", 0, false)]
    [InlineData("Partial", 0, false)]
    [InlineData("NotCompleted", 1, false)]
    [InlineData("NotCompleted", 100, false)]
    public async Task OnlyAResultThatContradictsItsSetsIsRefused(string outcome, int done, bool accepted)
    {
        var (client, sessions) = await StartAsync($"consistency-{outcome}-{done}@example.com");
        var response = await client.PostAsJsonAsync(LogUrl(sessions[0]), new { outcome, nonCompletionReason = outcome == "Completed" ? "None" : "Time", sets = Sets(sessions[0], done) });
        if (accepted)
        {
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, (await CountsAsync()).Logs);
            return;
        }
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.True(body.GetProperty("errors").TryGetProperty("outcome", out _), body.ToString());
        Assert.Equal(0, (await CountsAsync()).Logs);
        // Nothing was stored and the session can still be logged properly.
        var again = await client.PostAsJsonAsync(LogUrl(sessions[0]), new { outcome = "Completed", sets = Sets(sessions[0], 100) });
        Assert.True(again.IsSuccessStatusCode);
    }

    [Fact]
    public async Task ACompletedSessionWithoutAnySetsIsRefused()
    {
        var (client, sessions) = await StartAsync("consistency-nosets@example.com");
        var response = await client.PostAsJsonAsync(LogUrl(sessions[0]), new { outcome = "Completed" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await CountsAsync()).Logs);
    }

    [Fact]
    public async Task ASessionNotDoneNeedsNoSets()
    {
        var (client, sessions) = await StartAsync("consistency-notdone@example.com");
        var response = await client.PostAsJsonAsync(LogUrl(sessions[0]), new { outcome = "NotCompleted", nonCompletionReason = "Time" });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void ASegmentOfASetDoesNotCountAsASetDone()
    {
        // Only main sets decide: a segment belongs to its main set.
        var request = new LogSessionRequest("NotCompleted", "Time", null, null, null, null, [
            new LogSetRequest("bench-press", 1, 40, 8, 2, false, "time", null),
            new LogSetRequest("bench-press", 1, 40, 8, 2, true, null, null, 1)]);
        var result = LogSessionValidator.Parse(request);
        Assert.True(result.Succeeded, string.Join(" | ", result.Errors.Select(e => e.Key + ": " + string.Join(",", e.Value))));
    }

    // ------------------------------------------------------------------ the same skip, again

    [Fact]
    public async Task TheSameSkipAgainAnswersTheStoredResultWithoutAddingAnything()
    {
        var (client, sessions) = await StartAsync("consistency-skip@example.com");
        var first = await client.PostAsJsonAsync(SkipUrl(sessions[0]), new { reason = "Time" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var before = await CountsAsync();
        var again = await client.PostAsJsonAsync(SkipUrl(sessions[0]), new { reason = "time" });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal("Skipped", (await JsonAsync(again)).GetProperty("session").GetProperty("status").GetString());
        Assert.Equal(before, await CountsAsync());
    }

    [Fact]
    public async Task AnotherReasonOrAnotherWayOfResolvingTheSessionIsStillAConflict()
    {
        var (client, sessions) = await StartAsync("consistency-skip-conflict@example.com");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(SkipUrl(sessions[0]), new { reason = "Time" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(SkipUrl(sessions[0]), new { reason = "Fatigue" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(LogUrl(sessions[0]), new { outcome = "Completed", sets = Sets(sessions[0], 100) })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(LogUrl(sessions[1]), new { outcome = "Completed", sets = Sets(sessions[1], 100) })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(SkipUrl(sessions[1]), new { reason = "Time" })).StatusCode);
    }

    [Fact]
    public async Task ManySkipsAtOnceLeaveOneAndAnswerAllTheSame()
    {
        var (client, sessions) = await StartAsync("consistency-skip-race@example.com");
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.PostAsJsonAsync(SkipUrl(sessions[0]), new { reason = "Time" })));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, (await CountsAsync()).Logs);
    }

    // ------------------------------------------------------------------ the same request, again

    [Fact]
    public async Task TheSameRequestIdWithTheSameContentIsAReplay_AndWithOtherContentItIsRefused()
    {
        var (client, sessions) = await StartAsync("consistency-id@example.com");
        var id = Guid.NewGuid();
        var body = new { outcome = "Completed", clientRequestId = id, sets = Sets(sessions[0], 100, 50) };
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(LogUrl(sessions[0]), body)).StatusCode);
        var replay = await client.PostAsJsonAsync(LogUrl(sessions[0]), body);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.True((await JsonAsync(replay)).GetProperty("replayed").GetBoolean());

        var other = await client.PostAsJsonAsync(LogUrl(sessions[0]), new { outcome = "Completed", clientRequestId = id, sets = Sets(sessions[0], 100, 90) });
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        Assert.Equal("request_id_reused", (await JsonAsync(other)).GetProperty("title").GetString());
        // What was stored is the first one.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        Assert.All(await db.WorkoutSetLogs.ToListAsync(), s => Assert.Equal(50m, s.WeightKg));
    }

    [Fact]
    public async Task AnotherIdWithTheSameContentIsStillAReplay_AndWithOtherAnswersItIsAConflict()
    {
        var (client, sessions) = await StartAsync("consistency-feedback@example.com");
        var exercise = sessions[0].GetProperty("exercises")[0].GetProperty("exerciseId").GetString()!;
        object Body(string stimulus) => new
        {
            outcome = "Completed", clientRequestId = Guid.NewGuid(), sets = Sets(sessions[0], 100),
            exerciseFeedback = new Dictionary<string, object> { [exercise] = new { stimulus, discomfort = "none", preFatigue = "recovered" } }
        };
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(LogUrl(sessions[0]), Body("low"))).StatusCode);
        var same = await client.PostAsJsonAsync(LogUrl(sessions[0]), Body("low"));
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.True((await JsonAsync(same)).GetProperty("replayed").GetBoolean());
        var different = await client.PostAsJsonAsync(LogUrl(sessions[0]), Body("high"));
        Assert.Equal(HttpStatusCode.Conflict, different.StatusCode);
        Assert.Equal("session_already_logged", (await JsonAsync(different)).GetProperty("title").GetString());
    }
}

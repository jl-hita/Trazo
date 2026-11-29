using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Undoing the last workout leaves the plan as it was before it was registered.</summary>
public sealed class UndoLogApiTests : PlansApiBase
{
    private readonly AdjustableClock _clock;

    public UndoLogApiTests() : this(new AdjustableClock(Now)) { }

    private UndoLogApiTests(AdjustableClock clock) : base(enforced: false, clock: clock) => _clock = clock;

    private static string Id(JsonElement session) => session.GetProperty("id").GetString()!;
    private static string Url(JsonElement session) => $"/api/v1/plans/current/sessions/{Id(session)}/log";

    private async Task<Dictionary<Guid, string>> PrescriptionsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        return await db.PlannedSessions.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.PrescriptionJson);
    }

    private async Task<(int Logs, int Sets, int Adaptations)> CountsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        return (await db.WorkoutLogs.CountAsync(), await db.WorkoutSetLogs.CountAsync(), await db.PlanAdaptations.CountAsync());
    }

    private static object Full(JsonElement session, decimal kg = 60m) => new { outcome = "Completed", sets = CompleteSets(session, kg, reps: 12, rir: 4) };

    [Fact]
    public async Task UndoingTheLastWorkout_TakesBackWhatItChanged_AndItCanBeRecordedAgain()
    {
        var (_, client, week) = await StartPlanAsync();
        var session = week.GetProperty("sessions")[0];
        var before = await PrescriptionsAsync();
        var counts = await CountsAsync();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(Url(session), Full(session, 600m))).StatusCode);
        Assert.NotEqual(counts, await CountsAsync());

        var undone = await client.DeleteAsync(Url(session));
        Assert.Equal(HttpStatusCode.OK, undone.StatusCode);
        var view = await JsonAsync(undone);
        Assert.Equal("Planned", view.GetProperty("status").GetString());
        Assert.Equal(counts, await CountsAsync());
        var after = await PrescriptionsAsync();
        foreach (var (id, prescription) in before)
            Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(
                System.Text.Json.Nodes.JsonNode.Parse(prescription), System.Text.Json.Nodes.JsonNode.Parse(after[id])), $"session {id}");

        // Repeating the call is harmless, and the session takes a new log.
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync(Url(session))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(Url(session), Full(session))).StatusCode);
    }

    [Fact]
    public async Task OnlyTheLastRegisteredWorkoutCanBeUndone()
    {
        var (_, client, week) = await StartPlanAsync();
        var first = week.GetProperty("sessions")[0];
        var second = week.GetProperty("sessions")[1];
        await client.PostAsJsonAsync(Url(first), Full(first));
        _clock.Now = _clock.Now.AddMinutes(5);
        await client.PostAsJsonAsync(Url(second), Full(second));

        var refused = await client.DeleteAsync(Url(first));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("log_not_undoable", (await JsonAsync(refused)).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync(Url(second))).StatusCode);
        // With the later one gone, the earlier one is the last again.
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync(Url(first))).StatusCode);
    }

    [Fact]
    public async Task SomeoneElsesWorkoutCannotBeUndone()
    {
        var (_, client, week) = await StartPlanAsync();
        var session = week.GetProperty("sessions")[0];
        await client.PostAsJsonAsync(Url(session), Full(session));
        var (_, other, _) = await StartPlanAsync("eva@example.com");

        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(Url(session))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ClientFor(null).DeleteAsync(Url(session))).StatusCode);
    }
}

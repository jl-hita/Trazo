using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>A log states whether the repetitions of its one-sided exercises are per side; a log that does not say it is stored as "not stated" and is never reinterpreted.</summary>
public sealed class RepetitionConventionApiTests : PlansApiBase
{
    public RepetitionConventionApiTests() : base(enforced: false) { }

    private async Task<(HttpClient Client, string Session, object[] Sets)> NextSessionAsync(string email)
    {
        var user = await AddUserAsync(email);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 8, schedulingMode = "Sequence", sessionsPerPeriod = 3, maxSessionMinutes = 75,
            availableEquipment = Array.Empty<string>(), excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>()
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var session = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");
        var sets = session.GetProperty("exercises").EnumerateArray().SelectMany(e =>
            Enumerable.Range(1, e.GetProperty("sets").GetInt32()).Select(n => (object)new { exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = n, weightKg = 20m, repetitions = 10, completed = true })).ToArray();
        return (client, session.GetProperty("id").GetString()!, sets);
    }

    private async Task<int> StoredAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        return await db.WorkoutLogs.AsNoTracking().Where(l => db.Users.Any(u => u.Email == email && u.Id == l.UserId)).Select(l => l.RepetitionConvention).SingleAsync();
    }

    [Fact]
    public async Task APerSideLogIsStoredAsSuch_AndALogThatDoesNotSayItIsStoredAsNotStated()
    {
        var (client, session, sets) = await NextSessionAsync("per-side@example.com");
        var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session}/log", new { outcome = "Completed", recovery = "Good", sets, repetitionConvention = 1 });
        Assert.Equal(HttpStatusCode.OK, logged.StatusCode);
        Assert.Equal(1, await StoredAsync("per-side@example.com"));

        var (older, olderSession, olderSets) = await NextSessionAsync("not-stated@example.com");
        var oldClient = await older.PostAsJsonAsync($"/api/v1/plans/current/sessions/{olderSession}/log", new { outcome = "Completed", recovery = "Good", sets = olderSets });
        Assert.Equal(HttpStatusCode.OK, oldClient.StatusCode);
        Assert.Equal(0, await StoredAsync("not-stated@example.com"));
    }

    [Fact]
    public async Task AnUnknownConventionIsRefusedAndNothingIsStored()
    {
        var (client, session, sets) = await NextSessionAsync("bad-convention@example.com");
        var refused = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session}/log", new { outcome = "Completed", recovery = "Good", sets, repetitionConvention = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }
}

public sealed class SessionRealizationApiTests : PlansApiBase
{
    public SessionRealizationApiTests() : base(enforced: false) { }

    [Fact]
    public async Task ALoggedSessionReportsItsSets_AndASessionWithoutALogHasNone()
    {
        var user = await AddUserAsync("realization@example.com");
        var client = ClientFor(user);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 8, schedulingMode = "Sequence", sessionsPerPeriod = 3, maxSessionMinutes = 75,
            availableEquipment = Array.Empty<string>(), excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>()
        })).StatusCode);
        var session = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");
        var id = session.GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/plans/current/sessions/{id}/realization")).StatusCode);

        var first = session.GetProperty("exercises").EnumerateArray().First();
        var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{id}/log", new
        {
            outcome = "Completed", recovery = "Good",
            sets = new[] { new { exerciseId = first.GetProperty("exerciseId").GetString(), setNumber = 1, weightKg = 20m, repetitions = 10, completed = true } }
        });
        Assert.Equal(HttpStatusCode.OK, logged.StatusCode);
        var body = await JsonAsync(await client.GetAsync($"/api/v1/plans/current/sessions/{id}/realization"));
        Assert.Equal(1m, body.GetProperty("completedSets").GetDecimal());
        Assert.True(body.GetProperty("missingSets").GetDecimal() > 0m);
    }
}

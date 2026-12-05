using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The request the app sends when one exercise hurt (the flag on its sets) is told apart, all the way to the engine, from pain of
/// the whole session and from no pain at all.
/// </summary>
public sealed class ExercisePainFlowApiTests() : PlansApiBase(enforced: false)
{
    private sealed record Logged(JsonElement Report, List<string> Exercises, Guid UserId, Guid SessionId, HttpClient Client);

    private async Task<Logged> LogAsync(string email, bool exercisePain = false, bool sessionPain = false, bool consent = true)
    {
        var (user, client, week) = await StartPlanAsync(email);
        if (!consent) (await client.PutAsJsonAsync("/api/v1/account/health-consent", new { consent = false })).EnsureSuccessStatusCode();
        var session = week.GetProperty("sessions")[0];
        var exercises = session.GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("exerciseId").GetString()!).ToList();
        var sets = session.GetProperty("exercises").EnumerateArray().SelectMany((e, index) =>
            Enumerable.Range(1, e.GetProperty("sets").GetInt32()).Select(n => new
            {
                exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = n, weightKg = 60m,
                repetitions = e.GetProperty("maxRepetitions").GetInt32(), rir = 8, completed = true, painReported = exercisePain && index == 0
            })).ToArray();
        var id = session.GetProperty("id").GetGuid();
        var body = new { outcome = "Completed", painReported = sessionPain, sets, clientRequestId = Guid.NewGuid() };
        var url = $"/api/v1/plans/current/sessions/{id}/log";
        var response = await client.PostAsJsonAsync(url, body);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var report = (await JsonAsync(response)).GetProperty("adaptation");
        // A retry, as the offline queue makes it, is the same workout.
        var retry = await client.PostAsJsonAsync(url, body);
        Assert.True(retry.StatusCode == HttpStatusCode.OK, await retry.Content.ReadAsStringAsync());
        return new(report, exercises, user.Id, id, client);
    }

    private async Task<WorkoutLog> StoredAsync(Logged logged)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().WorkoutLogs.AsNoTracking().Include(l => l.Sets)
            .SingleAsync(l => l.PlannedSessionId == logged.SessionId);
    }

    private static string Action(Logged logged, string exercise) => logged.Report.GetProperty("exercises").EnumerateArray()
        .Single(e => e.GetProperty("exerciseId").GetString() == exercise).GetProperty("action").GetString()!;

    [Fact]
    public async Task PainOnOneExerciseHoldsThatExerciseOnly()
    {
        var logged = await LogAsync("one@example.com", exercisePain: true);

        var stored = await StoredAsync(logged);
        Assert.False(stored.PainReported);
        Assert.Equal([logged.Exercises[0]], stored.Sets.Where(s => s.PainReported).Select(s => s.ExerciseId).Distinct());
        Assert.Equal("HoldAndReview", Action(logged, logged.Exercises[0]));
        // Far more in reserve than asked at the top of the range calibrates the others upwards at once.
        Assert.Equal("IncreaseLoad", Action(logged, logged.Exercises[1]));
        Assert.NotEqual("PauseAffectedExerciseAndReview", logged.Report.GetProperty("sessionAction").GetString());
    }

    [Fact]
    public async Task PainOfTheSessionHoldsEveryExerciseAndMarksNone()
    {
        var logged = await LogAsync("all@example.com", sessionPain: true);

        var stored = await StoredAsync(logged);
        Assert.True(stored.PainReported);
        Assert.DoesNotContain(stored.Sets, s => s.PainReported);
        Assert.All(logged.Exercises, e => Assert.NotEqual("IncreaseLoad", Action(logged, e)));
    }

    [Fact]
    public async Task WithoutPainBothIncrease()
    {
        var logged = await LogAsync("none@example.com");

        Assert.Equal("IncreaseLoad", Action(logged, logged.Exercises[0]));
        Assert.Equal("IncreaseLoad", Action(logged, logged.Exercises[1]));
    }

    [Fact]
    public async Task WithoutTheHealthConsentTheMarkIsNotStored()
    {
        var logged = await LogAsync("no@example.com", exercisePain: true, consent: false);

        Assert.DoesNotContain((await StoredAsync(logged)).Sets, s => s.PainReported);
    }
}

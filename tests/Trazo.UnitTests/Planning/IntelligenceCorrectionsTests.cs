using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Accounts;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>What people did differently from the engine, only from those who consented and never for a handful of them.</summary>
public sealed class IntelligenceCorrectionsTests() : PlansApiBase(enforced: false)
{
    private async Task TrainAsync(string name, bool consents)
    {
        var client = ClientFor(await AddUserAsync($"{name}@trazo.test"));
        if (consents)
            Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/v1/account/research-consent", new { consent = true })).StatusCode);
        var created = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 4, schedulingMode = "Sequence", sessionsPerPeriod = 3,
            maxSessionMinutes = 75, availableEquipment = Array.Empty<string>(), excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>()
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var session = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");
        var sets = new List<object>();
        var first = true;
        foreach (var exercise in session.GetProperty("exercises").EnumerateArray())
            for (var set = 1; set <= exercise.GetProperty("sets").GetInt32(); set++)
            {
                // The very first set of the session is left out for fatigue.
                sets.Add(first
                    ? new { exerciseId = exercise.GetProperty("exerciseId").GetString(), setNumber = set, weightKg = (decimal?)null, repetitions = (int?)null, completed = false, skippedReason = (string?)"fatigue" }
                    : new { exerciseId = exercise.GetProperty("exerciseId").GetString(), setNumber = set, weightKg = (decimal?)40m, repetitions = (int?)10, completed = true, skippedReason = (string?)null });
                first = false;
            }
        var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log",
            new { outcome = "Partial", nonCompletionReason = "Fatigue", sets });
        Assert.True(logged.StatusCode == HttpStatusCode.OK, await logged.Content.ReadAsStringAsync());
    }

    private async Task<JsonElement> SummaryAsync()
    {
        var admin = ClientFor(await AddUserAsync($"root-{Guid.NewGuid():N}@trazo.test", role: "superadmin"));
        var from = DateTimeOffset.UtcNow.AddMonths(-3).ToString("yyyy-MM-ddTHH:mm:ssZ");
        var until = DateTimeOffset.UtcNow.AddMonths(3).ToString("yyyy-MM-ddTHH:mm:ssZ");
        return await JsonAsync(await admin.GetAsync($"/api/v1/admin/intelligence/summary?from={from}&to={until}"));
    }

    [Fact]
    public async Task AGroupAppearsOnlyWithFiveConsentingPeople()
    {
        for (var i = 0; i < 4; i++) await TrainAsync($"yes{i}", true);
        for (var i = 0; i < 3; i++) await TrainAsync($"no{i}", false);
        Assert.Equal(0, (await SummaryAsync()).GetProperty("corrections").GetArrayLength());

        await TrainAsync("yes4", true);
        var row = Assert.Single((await SummaryAsync()).GetProperty("corrections").EnumerateArray());
        Assert.Equal(5, row.GetProperty("users").GetInt32());
        Assert.Equal(5, row.GetProperty("workouts").GetInt32());
        Assert.Equal("Intermediate", row.GetProperty("experience").GetString());
        Assert.True(row.GetProperty("skippedFatigueShare").GetDecimal() > 0m);
        Assert.Equal(row.GetProperty("skippedSetShare").GetDecimal(), row.GetProperty("skippedFatigueShare").GetDecimal());
        Assert.Equal(0m, row.GetProperty("swappedShare").GetDecimal());
    }

    [Fact]
    public void ARaisedVolumeDecisionReachesTheAnonymousSample()
    {
        Assert.Contains("increase", EngineResearchSampler.DecisionActions);
    }
}

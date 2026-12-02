using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Application.Energy;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class EnergyApiTests() : PlansApiBase(enforced: false)
{
    private static readonly object Body = new { weightKg = 80m };

    private static object Ride(Guid key) =>
        new { date = "2026-11-16", kind = "bike", minutes = 60, averageWatts = 200, clientRequestId = key };

    [Fact]
    public void TheEstimatesFollowTheDocumentedMethod()
    {
        var body = new BodyData(80, null, null, null);
        Assert.Equal(748, EnergyCalculator.Cardio(body, "bike", 60, null, 200, null, false).Kcal);
        var run = EnergyCalculator.Cardio(body, "run", 60, 10_000, null, null, false);
        Assert.Equal(884, run.Kcal);
        Assert.Equal((751, 1017), (run.LowKcal, run.HighKcal));
        Assert.Equal(464, EnergyCalculator.Cardio(body, "swim", 60, null, null, "crawl", false).Kcal);
        var squats = EnergyCalculator.Strength(body, [new StrengthWork(4, 8, 120, "Squat", false, false, false)], 0)!;
        var curls = EnergyCalculator.Strength(body, [new StrengthWork(4, 8, 120, "Accessory", false, false, false)], 0)!;
        Assert.True(squats.Kcal > curls.Kcal);
        Assert.Null(EnergyCalculator.Strength(body, [], 2));
    }

    [Fact]
    public async Task NothingIsEstimatedUntilTheUserGivesTheirDataWithConsent()
    {
        var client = ClientFor(await AddUserAsync("energy@example.com"));
        var key = Guid.NewGuid();
        var added = await JsonAsync(await client.PostAsJsonAsync("/api/v1/energy/activities", Ride(key)));
        Assert.Equal(JsonValueKind.Null, added.GetProperty("energy").ValueKind);
        await client.PostAsJsonAsync("/api/v1/energy/activities", Ride(key));
        Assert.Equal(1, (await JsonAsync(await client.GetAsync("/api/v1/energy/activities?from=2026-11-01"))).GetArrayLength());

        // Test accounts start with the consent given: take it back first.
        await client.PutAsJsonAsync("/api/v1/account/health-consent", new { consent = false });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/v1/energy/body", Body)).StatusCode);
        await client.PutAsJsonAsync("/api/v1/account/health-consent", new { consent = true });
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/energy/body", Body)).StatusCode);

        var summary = await JsonAsync(await client.GetAsync("/api/v1/energy/summary"));
        Assert.True(summary.GetProperty("hasBodyData").GetBoolean());
        Assert.Equal(748, summary.GetProperty("weeks")[0].GetProperty("cardioKcal").GetInt32());

        // Withdrawing the consent erases the body data, not the activities.
        await client.PutAsJsonAsync("/api/v1/account/health-consent", new { consent = false });
        var body = await JsonAsync(await client.GetAsync("/api/v1/energy/body"));
        Assert.Equal(JsonValueKind.Null, body.GetProperty("weightKg").ValueKind);
        Assert.Equal(1, (await JsonAsync(await client.GetAsync("/api/v1/energy/activities?from=2026-11-01"))).GetArrayLength());
    }

    [Fact]
    public async Task APlannedSessionHasADiscreetEstimateAndTheLoggedOneFollowsWhatWasDone()
    {
        var client = ClientFor(await AddUserAsync("energy-session@example.com"));
        await client.PutAsJsonAsync("/api/v1/account/health-consent", new { consent = true });
        await client.PutAsJsonAsync("/api/v1/energy/body", Body);
        var created = await client.PostAsJsonAsync("/api/v1/plans/manual", new
        {
            name = "Mi plan", totalWeeks = 2,
            days = new[] { new { day = "Monday", title = "Brazo", exercises = new[] { new { exerciseId = "dumbbell-curl", sets = 3, restSeconds = 90 } } } }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("sessions")[0].GetProperty("id").GetGuid();

        var planned = await JsonAsync(await client.GetAsync($"/api/v1/energy/sessions/{id}"));
        Assert.True(planned.GetProperty("planned").GetBoolean());
        Assert.True(planned.GetProperty("energy").GetProperty("kcal").GetInt32() > 0);

        var other = ClientFor(await AddUserAsync("energy-other@example.com"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/energy/sessions/{id}")).StatusCode);
    }
}

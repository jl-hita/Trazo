using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Identity;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>The first week can be seen before the plan exists: nothing is stored, and the seed it returns creates that same week.</summary>
public sealed class PlanPreviewApiTests() : PlansApiBase(enforced: true)
{
    private static Dictionary<string, object> Profile(int? seed = null)
    {
        var profile = new Dictionary<string, object>
        {
            ["goal"] = "Hypertrophy", ["experience"] = "Intermediate", ["totalWeeks"] = 12,
            ["trainingDays"] = new[] { "Monday", "Tuesday", "Thursday", "Friday" }, ["maxSessionMinutes"] = 75,
            ["availableEquipment"] = new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar" }
        };
        if (seed is { } value) profile["seed"] = value;
        return profile;
    }

    private async Task<T> DbAsync<T>(Func<TrazoDbContext, Task<T>> read)
    {
        using var scope = _factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private static string[] Week(JsonElement sessions) => sessions.EnumerateArray()
        .Select(s => s.GetProperty("title").GetString() + ": " + string.Join(", ", s.GetProperty("exercises").EnumerateArray()
            .Select(e => e.GetProperty("exerciseId").GetString() + " x" + e.GetProperty("sets").GetInt32())))
        .ToArray();

    [Fact]
    public async Task ThePreviewStoresNothing_AndItsSeedCreatesThatWeek()
    {
        var client = ClientFor(await AddUserAsync("preview@example.com", subscribed: true));
        var response = await client.PostAsJsonAsync("/api/v1/plans/preview", Profile());
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var preview = await JsonAsync(response);
        Assert.Equal(4, preview.GetProperty("sessions").GetArrayLength());
        Assert.Equal(0, await DbAsync(db => db.TrainingPlans.CountAsync()));
        Assert.Equal(0, await DbAsync(db => db.TrainingMesocycles.CountAsync()));
        Assert.Equal(0, await DbAsync(db => db.PlanEngineFacts.CountAsync()));

        var seed = preview.GetProperty("seed").GetInt32();
        var created = await client.PostAsJsonAsync("/api/v1/plans", Profile(seed));
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var current = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        Assert.Equal(seed, (await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync())).Seed);
        Assert.Equal(Week(preview.GetProperty("sessions")), Week(current.GetProperty("sessions")));
    }

    [Fact]
    public async Task WithAnActivePlanOrWithoutSubscriptionThereIsNoPreview()
    {
        var member = ClientFor(await AddUserAsync("has-plan@example.com", subscribed: true));
        Assert.Equal(HttpStatusCode.Created, (await member.PostAsJsonAsync("/api/v1/plans", Profile())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PostAsJsonAsync("/api/v1/plans/preview", Profile())).StatusCode);

        var free = ClientFor(await AddUserAsync("free@example.com", subscribed: false));
        var refused = await free.PostAsJsonAsync("/api/v1/plans/preview", Profile());
        Assert.Equal(HttpStatusCode.PaymentRequired, refused.StatusCode);
    }

    [Fact]
    public async Task TheOptionsSayThePreviewExists()
    {
        var client = ClientFor(await AddUserAsync("options@example.com", subscribed: true));
        Assert.True((await JsonAsync(await client.GetAsync("/api/v1/plans/options"))).GetProperty("preview").GetBoolean());
    }
}

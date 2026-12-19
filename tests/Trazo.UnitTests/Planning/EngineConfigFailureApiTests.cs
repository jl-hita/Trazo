using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>F4 (R3) through the real service: a configuration that cannot be applied fails the operation; it never becomes a legacy plan.</summary>
public sealed class EngineConfigFailureApiTests() : PlansApiBase(enforced: false)
{
    private async Task ExecuteAsync(string sql)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().Database.ExecuteSqlRawAsync(sql);
    }

    [Fact]
    public async Task AValidConfigurationStampsTheBlockWithTheConfigurationItWasGeneratedWith()
    {
        await StartPlanAsync("ok@example.com");
        using var scope = _factory.Services.CreateScope();
        var block = await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().TrainingMesocycles.AsNoTracking().SingleAsync();
        Assert.Equal(1, block.EngineConfigId);
        Assert.Contains("\"engineConfig\"", block.GenerationSnapshotJson);
        Assert.Contains("\"source\":\"Activation\"", block.GenerationSnapshotJson);
    }

    [Fact]
    public async Task ACorruptConfigurationFailsThePlanAndWritesNothing()
    {
        await ExecuteAsync("UPDATE engine_priority_models SET \"ContentHash\" = 'tampered' WHERE \"Version\" = 0");
        var user = await AddUserAsync("corrupt@example.com");
        var response = await ClientFor(user).PostAsJsonAsync("/api/v1/plans", Profile());
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        Assert.Equal(0, await db.TrainingPlans.CountAsync());
        Assert.Equal(0, await db.TrainingMesocycles.CountAsync());
    }

    [Fact]
    public async Task AnActivationOfAMissingConfigurationFailsThePlanInsteadOfUsingTheLegacyOne()
    {
        await ExecuteAsync($"INSERT INTO engine_activations (\"ActivationId\", \"ConfigId\", \"Scope\", \"ActivatedAt\", \"ActorRole\", \"Reason\", \"Shadow\") VALUES ('ghost', 9, 'global', '{DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss.fffffff}+00:00', 'superadmin', 'x', 0)");
        var user = await AddUserAsync("missing@example.com");
        Assert.Equal(HttpStatusCode.InternalServerError, (await ClientFor(user).PostAsJsonAsync("/api/v1/plans", Profile())).StatusCode);
    }

    [Fact]
    public async Task ReadingStatisticsWithAConfigurationThatCannotBeAppliedFailsToo()
    {
        var (_, client, _) = await StartPlanAsync("stats@example.com");
        // The sealed content, once verified, is cached by the process; the log is read at every request. A new request resolves again.
        await ExecuteAsync($"INSERT INTO engine_activations (\"ActivationId\", \"ConfigId\", \"Scope\", \"ActivatedAt\", \"ActorRole\", \"Reason\", \"Shadow\") VALUES ('ghost', 9, 'global', '{DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss.fffffff}+00:00', 'superadmin', 'x', 0)");
        var response = await client.GetAsync("/api/v1/plans/progress");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }
}

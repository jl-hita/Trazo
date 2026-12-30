using Microsoft.Extensions.DependencyInjection;
using Trazo.Api.Support;
using Trazo.Domain.Identity;
using Trazo.Infrastructure.Persistence;
using Trazo.UnitTests.Planning;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Trazo.UnitTests;

/// <summary>On a real PostgreSQL (SQLite cannot compare these dates): CI job "postgres", skipped when TRAZO_TEST_POSTGRES is not set.</summary>
[Trait("Category", "Postgres")]
public sealed class PostgresSessionRetentionTests() : PlansApiBase(enforced: false, PostgresSettings.ConnectionString)
{
    [ScenarioFact]
    public async Task Only_long_expired_tokens_and_challenges_are_deleted()
    {
        var user = await AddUserAsync("retention@example.com");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var now = Now;
        RefreshToken Token(string hash, int daysAgo) => new() { Id = Guid.NewGuid(), UserId = user.Id, TokenHash = hash, CreatedAt = now.AddDays(-90), ExpiresAt = now.AddDays(-daysAgo) };
        AuthChallenge Challenge(string hash, int daysAgo) => new() { Id = Guid.NewGuid(), UserId = user.Id, TokenHash = hash, CreatedAt = now.AddDays(-90), ExpiresAt = now.AddDays(-daysAgo) };
        db.AddRange(Token("old", 31), Token("recent", 29), Token("live", -1), Challenge("done", 2), Challenge("open", 0));
        await db.SaveChangesAsync();

        await SessionRetentionWorker.PurgeAsync(db, now, CancellationToken.None);

        Assert.Equal(["live", "recent"], (await db.RefreshTokens.Where(t => t.UserId == user.Id).Select(t => t.TokenHash).ToListAsync()).Order());
        Assert.Equal(["open"], await db.AuthChallenges.Where(c => c.UserId == user.Id).Select(c => c.TokenHash).ToListAsync());
    }
}

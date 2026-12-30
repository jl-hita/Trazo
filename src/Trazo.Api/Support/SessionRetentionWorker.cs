using Microsoft.EntityFrameworkCore;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Api.Support;

/// <summary>
/// Deletes, shortly after start and then daily, the refresh tokens and sign-in challenges that expired long ago: none of them can be used again, and
/// without this both tables only grow. A token is kept for a while after it expires so that its reuse can still be looked into.
/// </summary>
public sealed class SessionRetentionWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<SessionRetentionWorker> logger) : BackgroundService
{
    /// <summary>The first pass waits, so that it does not compete with the work of a server that has just started.</summary>
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    public static readonly TimeSpan TokenGrace = TimeSpan.FromDays(30);
    public static readonly TimeSpan ChallengeGrace = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            await Task.Delay(InitialDelay, clock, stoppingToken);
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await PurgeAsync(scope.ServiceProvider.GetRequiredService<TrazoDbContext>(), clock.GetUtcNow(), stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    if (ex is System.Data.Common.DbException or TimeoutException)
                        logger.LogWarning(ex, "The session retention could not run; it will run again.");
                    else logger.LogError(ex, "The session retention failed; it will run again.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    public static async Task PurgeAsync(TrazoDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var tokensBefore = now - TokenGrace;
        var challengesBefore = now - ChallengeGrace;
        await db.RefreshTokens.Where(t => t.ExpiresAt < tokensBefore).ExecuteDeleteAsync(ct);
        await db.AuthChallenges.Where(c => c.ExpiresAt < challengesBefore).ExecuteDeleteAsync(ct);
    }
}

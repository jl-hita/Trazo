using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Api.Support;

/// <summary>Keeps the promise of the privacy policy: Community complaints are deleted after their retention period, at start and daily.</summary>
public sealed class CommunityRetentionWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CommunityRetentionWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await CommunityEraser.PurgeReportsAsync(scope.ServiceProvider.GetRequiredService<TrazoDbContext>(), clock.GetUtcNow(), stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    if (ex is System.Data.Common.DbException or TimeoutException)
                        logger.LogWarning(ex, "The Community retention could not run; it will run again.");
                    else logger.LogError(ex, "The Community retention failed; it will run again.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }
}

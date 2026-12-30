using Trazo.Api.Endpoints;
using Trazo.Infrastructure.Community;

namespace Trazo.Api.Support;

/// <summary>
/// Sends the challenge notices that no request sends: "ending soon", and "reached" when a mere reading settled the challenge. Hourly, and
/// only during the day in Europe so nobody is woken by a reminder.
/// </summary>
public sealed class CommunityChallengeWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CommunityChallengeWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    if (clock.GetUtcNow().Hour is >= 9 and < 19)
                    {
                        using var scope = scopes.CreateScope();
                        foreach (var notice in await scope.ServiceProvider.GetRequiredService<ICommunityService>().DueNoticesAsync(stoppingToken))
                            await CommunityNotifier.PushAsync(scope.ServiceProvider, notice, stoppingToken);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    if (ex is System.Data.Common.DbException or TimeoutException)
                        logger.LogWarning(ex, "The challenge notices could not run; they will run again.");
                    else logger.LogError(ex, "The challenge notices failed; they will run again.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }
}

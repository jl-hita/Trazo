using Trazo.Api.Support;
using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Push;

namespace Trazo.Api.Endpoints;

/// <summary>
/// Community notices over the existing push channel. The message carries only its kind (the app writes the text in its language): no
/// names, no group, no training data, since it goes through Google's servers. A failure never undoes what was done.
/// </summary>
internal static class CommunityNotifier
{
    private static string FallbackText(string kind) => kind switch
    {
        "community-joined" => "Alguien se ha unido a tu grupo.",
        "community-goal" => "Tu grupo ha conseguido un objetivo.",
        _ => "Has recibido un reconocimiento de tu grupo."
    };

    public static void Send(IBackgroundWork background, CommunityNotice notice) =>
        background.Enqueue("community-notice", (services, ct) => PushAsync(services, notice, ct));

    public static void AfterWorkout(IBackgroundWork background, Guid userId) =>
        background.Enqueue("community-progress", async (services, ct) =>
        {
            foreach (var notice in await services.GetRequiredService<ICommunityService>().AfterWorkoutAsync(userId, ct))
                await PushAsync(services, notice, ct);
        });

    private static async Task PushAsync(IServiceProvider services, CommunityNotice notice, CancellationToken ct)
    {
        try
        {
            await services.GetRequiredService<IPushSender>().SendAsync(notice.UserIds, new PushMessage("TRAZO", FallbackText(notice.Kind), notice.Kind), ct);
        }
        // Push not set up or Firebase not answering are expected conditions, not defects.
        catch (PushException ex) when (ex.Failure is PushFailure.NotConfigured or PushFailure.Unauthorized || ex.InnerException is not null)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger("Trazo.Community")
                .LogInformation("A community notice was not sent ({Failure}).", ex.Failure);
        }
    }
}

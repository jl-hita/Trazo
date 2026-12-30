using Microsoft.EntityFrameworkCore;
using Trazo.Api.Security;
using Trazo.Api.Support;
using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Persistence;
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
        "community-ending" => "El reto de tu grupo termina en unos días.",
        CommunityNotice.Report => "Nueva denuncia en Comunidad.",
        _ => "Has recibido un reconocimiento de tu grupo."
    };

    public static void Send(IBackgroundWork background, CommunityNotice notice)
    {
        if (notice.Kind == CommunityNotice.Report) background.Enqueue("community-report-notice", NotifyStaffAsync);
        else background.Enqueue("community-notice", (services, ct) => PushAsync(services, notice, ct));
    }

    /// <summary>
    /// A new complaint: the team is told by push and email, so the review time does not depend on somebody opening the console. The notice
    /// says nothing about who, whom or which group.
    /// </summary>
    private static async Task NotifyStaffAsync(IServiceProvider services, CancellationToken ct)
    {
        var staff = await services.GetRequiredService<TrazoDbContext>().Users.AsNoTracking()
            .Where(u => (u.Role == "admin" || u.Role == "superadmin") && u.DisabledAt == null && u.EmailVerifiedAt != null)
            .Select(u => new { u.Id, u.Email }).ToListAsync(ct);
        if (staff.Count == 0) return;
        await PushAsync(services, new CommunityNotice(staff.Select(s => s.Id).ToList(), CommunityNotice.Report), ct);
        var email = services.GetRequiredService<IEmailSender>();
        foreach (var member in staff)
            await email.SendAsync(member.Email, "TRAZO: nueva denuncia en Comunidad",
                "Ha llegado una denuncia en Comunidad.\n\nRevísala en la consola de administración (Comunidad). Plazo orientativo: 72 horas.", ct);
    }

    public static void AfterWorkout(IBackgroundWork background, Guid userId) =>
        background.Enqueue("community-progress", async (services, ct) =>
        {
            foreach (var notice in await services.GetRequiredService<ICommunityService>().AfterWorkoutAsync(userId, ct))
                await PushAsync(services, notice, ct);
        });

    internal static async Task PushAsync(IServiceProvider services, CommunityNotice notice, CancellationToken ct)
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

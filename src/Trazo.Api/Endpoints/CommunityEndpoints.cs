using System.Security.Claims;
using Trazo.Api.Support;
using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Push;

namespace Trazo.Api.Endpoints;

public sealed record CommunityAcceptRequest(bool AgeConfirmed, bool RulesAccepted);
public sealed record CommunityNotificationsRequest(bool Kudos, bool Members, bool Challenges);
public sealed record CommunityGroupRequest(string? Name, string? Description, string? Alias, bool Share);
public sealed record CommunityMeRequest(string? Alias, bool? Sharing, bool? Muted, bool? Detail = null);
public sealed record CommunityCodeRequest(string? Code);
public sealed record CommunityJoinRequest(string? Code, string? Alias, bool Share);
public sealed record CommunityReportRequest(Guid? MemberId, string? Reason);
public sealed record CommunityChallengeRequest(string? Kind, int Target);

/// <summary>TRAZO Community for the signed-in user (docs/community.md). Free for every account. All authorization is in the service.</summary>
public static class CommunityEndpoints
{
    public const string RateLimitPolicy = "community";
    /// <summary>Tighter: the routes that take an invitation code, so codes cannot be tried one after another.</summary>
    public const string InviteRateLimitPolicy = "community-invite";

    public static IEndpointRouteBuilder MapCommunityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1/community").WithTags("Community").RequireAuthorization().RequireRateLimiting(RateLimitPolicy);
        api.MapGet("", (ClaimsPrincipal p, ICommunityService s, CancellationToken ct) => Run(p, u => s.OverviewAsync(u, ct)));
        api.MapPost("/accept", (CommunityAcceptRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            r is { AgeConfirmed: true, RulesAccepted: true }
                ? Run(p, u => s.AcceptRulesAsync(u, ct))
                : Task.FromResult(Problem(CommunityError.RulesRequired)));
        api.MapGet("/global", (ClaimsPrincipal p, ICommunityService s, CancellationToken ct) => Run(p, u => s.GlobalAsync(u, ct)));
        api.MapPost("/global/{challengeId:guid}/me", (Guid challengeId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.JoinGlobalAsync(u, challengeId, ct)));
        api.MapDelete("/global/{challengeId:guid}/me", (Guid challengeId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.LeaveGlobalAsync(u, challengeId, ct)));
        api.MapGet("/settings", (ClaimsPrincipal p, ICommunityService s, CancellationToken ct) => Run(p, u => s.SettingsAsync(u, ct)));
        api.MapPut("/settings", (CommunityNotificationsRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.SaveNotificationsAsync(u, r.Kudos, r.Members, r.Challenges, ct)));

        api.MapPost("/groups", (CommunityGroupRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.CreateGroupAsync(u, r.Name, r.Description, r.Alias, r.Share, ct)));
        api.MapGet("/groups/{groupId:guid}", (Guid groupId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.GroupAsync(u, groupId, ct)));
        api.MapPut("/groups/{groupId:guid}", (Guid groupId, CommunityGroupRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.UpdateGroupAsync(u, groupId, r.Name, r.Description, ct)));
        api.MapDelete("/groups/{groupId:guid}", (Guid groupId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.DeleteGroupAsync(u, groupId, ct)));
        api.MapPut("/groups/{groupId:guid}/me", (Guid groupId, CommunityMeRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.UpdateMeAsync(u, groupId, r.Alias, r.Sharing, r.Muted, ct, r.Detail)));
        api.MapDelete("/groups/{groupId:guid}/me", (Guid groupId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.LeaveAsync(u, groupId, ct)));
        api.MapDelete("/groups/{groupId:guid}/members/{memberId:guid}", (Guid groupId, Guid memberId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.RemoveMemberAsync(u, groupId, memberId, ct)));
        api.MapPost("/groups/{groupId:guid}/members/{memberId:guid}/admin", (Guid groupId, Guid memberId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.TransferAdminAsync(u, groupId, memberId, ct)));
        api.MapPost("/groups/{groupId:guid}/members/{memberId:guid}/block", (Guid groupId, Guid memberId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.BlockAsync(u, groupId, memberId, ct)));
        api.MapDelete("/blocks/{blockId:guid}", (Guid blockId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.UnblockAsync(u, blockId, ct)));
        api.MapPost("/groups/{groupId:guid}/reports", (Guid groupId, CommunityReportRequest r, ClaimsPrincipal p, ICommunityService s, IBackgroundWork background, CancellationToken ct) =>
            Run(p, u => s.ReportAsync(u, groupId, r.MemberId, r.Reason, ct), background));

        api.MapGet("/groups/{groupId:guid}/activity", (Guid groupId, string? cursor, int? take, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.ActivityAsync(u, groupId, cursor, take ?? 20, ct)));
        api.MapGet("/groups/{groupId:guid}/history", (Guid groupId, string? month, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.HistoryAsync(u, groupId, month, ct)));
        api.MapPut("/groups/{groupId:guid}/activity/{activityId}/kudos", (Guid groupId, string activityId, ClaimsPrincipal p, ICommunityService s, IBackgroundWork background, CancellationToken ct) =>
            Run(p, u => s.SetKudosAsync(u, groupId, activityId, true, ct), background));
        api.MapDelete("/groups/{groupId:guid}/activity/{activityId}/kudos", (Guid groupId, string activityId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.SetKudosAsync(u, groupId, activityId, false, ct)));

        api.MapGet("/groups/{groupId:guid}/invites", (Guid groupId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.InvitesAsync(u, groupId, ct)));
        api.MapPost("/groups/{groupId:guid}/invites", (Guid groupId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.CreateInviteAsync(u, groupId, ct)));
        api.MapDelete("/groups/{groupId:guid}/invites/{inviteId:guid}", (Guid groupId, Guid inviteId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.RevokeInviteAsync(u, groupId, inviteId, ct)));

        api.MapPost("/invites/preview", (CommunityCodeRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.PreviewInviteAsync(u, r.Code, ct))).RequireRateLimiting(InviteRateLimitPolicy);
        api.MapPost("/invites/accept", (CommunityJoinRequest r, ClaimsPrincipal p, ICommunityService s, IBackgroundWork background, CancellationToken ct) =>
            Run(p, u => s.AcceptInviteAsync(u, r.Code, r.Alias, r.Share, ct), background)).RequireRateLimiting(InviteRateLimitPolicy);
        api.MapPost("/invites/decline", (CommunityCodeRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.DeclineInviteAsync(u, r.Code, ct))).RequireRateLimiting(InviteRateLimitPolicy);

        api.MapGet("/groups/{groupId:guid}/challenges/{challengeId:guid}", (Guid groupId, Guid challengeId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.ChallengeAsync(u, groupId, challengeId, ct)));
        api.MapPost("/groups/{groupId:guid}/challenges", (Guid groupId, CommunityChallengeRequest r, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.CreateChallengeAsync(u, groupId, r.Kind, r.Target, ct)));
        api.MapDelete("/groups/{groupId:guid}/challenges/{challengeId:guid}", (Guid groupId, Guid challengeId, ClaimsPrincipal p, ICommunityService s, CancellationToken ct) =>
            Run(p, u => s.DeleteChallengeAsync(u, groupId, challengeId, ct)));
        return endpoints;
    }

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static async Task<IResult> Run<T>(ClaimsPrincipal principal, Func<Guid, Task<CommunityResult<T>>> work, IBackgroundWork? background = null)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await work(userId);
        if (!result.Succeeded) return Problem(result.Error!.Value);
        if (result.Notice is { } notice && background is not null) CommunityNotifier.Send(background, notice);
        return result.Value switch
        {
            bool => Results.NoContent(),
            Guid id => Results.Ok(new { id }),
            _ => Results.Ok(result.Value)
        };
    }

    private static IResult Problem(CommunityError error)
    {
        var (status, code, text) = error switch
        {
            CommunityError.Disabled => (404, "community_disabled", "Comunidad no está disponible."),
            CommunityError.RulesRequired => (403, "community_rules_required", "Acepta las normas de la comunidad para continuar."),
            CommunityError.Suspended => (403, "community_suspended", "No puedes usar Comunidad con esta cuenta."),
            CommunityError.NotFound => (404, "community_not_found", "No se ha encontrado."),
            CommunityError.Forbidden => (403, "community_forbidden", "Solo quien administra el grupo puede hacerlo."),
            CommunityError.GroupLimit => (409, "community_group_limit", "Has llegado al máximo de grupos."),
            CommunityError.GroupFull => (409, "community_group_full", "El grupo está completo."),
            CommunityError.InviteInvalid => (404, "community_invite_invalid", "La invitación ya no es válida."),
            CommunityError.InviteLimit => (429, "community_invite_limit", "Hay demasiadas invitaciones. Revoca alguna o inténtalo mañana."),
            CommunityError.AlreadyMember => (409, "community_already_member", "Ya estás en ese grupo."),
            CommunityError.InvalidName => (400, "community_invalid_name", "El nombre debe tener de 3 a 30 caracteres, sin enlaces ni correos."),
            CommunityError.InvalidAlias => (400, "community_invalid_alias", "El alias debe tener de 2 a 24 caracteres, sin enlaces ni correos."),
            CommunityError.InvalidDescription => (400, "community_invalid_description", "La descripción admite 140 caracteres, sin enlaces ni correos."),
            CommunityError.InvalidChallenge => (400, "community_invalid_challenge", "Ese reto no es posible con este grupo."),
            CommunityError.ChallengeExists => (409, "community_challenge_exists", "Ese reto ya está en marcha este mes."),
            CommunityError.ChallengeLimit => (409, "community_challenge_limit", "Como máximo dos retos al mes."),
            CommunityError.ActivityNotFound => (404, "community_activity_not_found", "Esa actividad ya no está disponible."),
            CommunityError.InvalidReason => (400, "community_invalid_reason", "Elige un motivo."),
            _ => (400, "community_error", "No se ha podido completar.")
        };
        return ErrorResults.Problem(status, code, text);
    }
}

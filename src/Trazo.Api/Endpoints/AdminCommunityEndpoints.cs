using Trazo.Domain.Community;
using Microsoft.EntityFrameworkCore;
using Trazo.Api.Support;
using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Api.Endpoints;

public sealed record CommunityConfigRequest(bool Enabled, int MaxMembers, int MaxGroups);
public sealed record CommunityResolveRequest(string? Action);

/// <summary>
/// The switch (superadmin) and moderation (administrators) of Community. Moderation shows only what a report holds: a group name, an alias
/// and a reason; never an e-mail, an account id or training data.
/// </summary>
public static class AdminCommunityEndpoints
{
    public static IEndpointRouteBuilder MapAdminCommunityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/v1/admin/community").WithTags("Community administration")
            .RequireAuthorization(SetupEndpoints.StaffPolicy);
        admin.MapGet("/settings", async (ICommunitySettings settings, CancellationToken ct) => Results.Ok(await settings.GetAsync(ct)));
        admin.MapPut("/settings", async (CommunityConfigRequest r, ICommunitySettings settings, CancellationToken ct) =>
                await settings.SaveAsync(new CommunityConfig(r.Enabled, r.MaxMembers, r.MaxGroups), ct)
                    ? Results.NoContent()
                    : ErrorResults.Problem(400, "community_invalid_limits", "Miembros entre 2 y 20; grupos entre 1 y 10."))
            .RequireAuthorization(SetupEndpoints.SuperadminPolicy);

        admin.MapGet("/reports", async (bool? resolved, TrazoDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var expired = clock.GetUtcNow() - CommunityRules.ReportRetention;
            await db.CommunityReports.Where(r => r.CreatedAt < expired).ExecuteDeleteAsync(ct);
            var rows = await db.CommunityReports.AsNoTracking().Where(r => (r.ResolvedAt != null) == (resolved == true))
                .OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(ct);
            var groups = rows.Select(r => r.GroupId).ToList();
            var existing = await db.CommunityGroups.Where(g => groups.Contains(g.Id)).Select(g => g.Id).ToListAsync(ct);
            return Results.Ok(rows.Select(r => new
            {
                r.Id, r.CreatedAt, r.Reason, r.GroupName, r.Alias, AboutMember = r.ReportedUserId != null, GroupExists = existing.Contains(r.GroupId),
                r.ResolvedAt, r.Resolution
            }));
        });

        // dismiss | close_group | remove_member | suspend_member
        admin.MapPost("/reports/{id:guid}/resolve", async (Guid id, CommunityResolveRequest request, TrazoDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var report = await db.CommunityReports.FirstOrDefaultAsync(r => r.Id == id && r.ResolvedAt == null, ct);
            if (report is null) return ErrorResults.Problem(404, "community_not_found", "No se ha encontrado.");
            var action = request.Action;
            switch (action)
            {
                case "dismiss":
                    break;
                case "close_group":
                    await CommunityEraser.DeleteGroupAsync(db, report.GroupId, ct);
                    break;
                case "remove_member" when report.ReportedUserId is { } member:
                    await CommunityEraser.LeaveAsync(db, member, report.GroupId, ct);
                    // As when an administrator of the group removes someone: a new invitation does not let them back.
                    if (await db.CommunityGroups.AnyAsync(g => g.Id == report.GroupId, ct)
                        && !await db.CommunityBans.AnyAsync(b => b.GroupId == report.GroupId && b.UserId == member, ct))
                        db.CommunityBans.Add(new CommunityBan { Id = Guid.NewGuid(), GroupId = report.GroupId, UserId = member, CreatedAt = clock.GetUtcNow() });
                    break;
                case "suspend_member" when report.ReportedUserId is { } suspended:
                    foreach (var groupId in await db.CommunityMemberships.Where(m => m.UserId == suspended).Select(m => m.GroupId).ToListAsync(ct))
                        await CommunityEraser.LeaveAsync(db, suspended, groupId, ct);
                    var now = clock.GetUtcNow();
                    await db.CommunityProfiles.Where(p => p.UserId == suspended).ExecuteUpdateAsync(u => u.SetProperty(p => p.SuspendedAt, now), ct);
                    break;
                default:
                    return ErrorResults.Problem(400, "community_invalid_action", "Acción no válida.");
            }
            report.ResolvedAt = clock.GetUtcNow();
            report.Resolution = action;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        });
        return endpoints;
    }
}

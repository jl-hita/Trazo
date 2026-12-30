using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Community;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Community;

/// <summary>Removal of Community data, shared by leaving, removing, closing a group and deleting an account. Always inside a transaction of the caller.</summary>
public static class CommunityEraser
{
    public static async Task DeleteGroupAsync(TrazoDbContext db, Guid groupId, CancellationToken ct)
    {
        await db.CommunityKudos.Where(k => k.GroupId == groupId).ExecuteDeleteAsync(ct);
        await db.CommunityChallenges.Where(c => c.GroupId == groupId).ExecuteDeleteAsync(ct);
        await db.CommunityInvites.Where(i => i.GroupId == groupId).ExecuteDeleteAsync(ct);
        await db.CommunityBans.Where(b => b.GroupId == groupId).ExecuteDeleteAsync(ct);
        await db.CommunityMemberships.Where(m => m.GroupId == groupId).ExecuteDeleteAsync(ct);
        await db.CommunityGroups.Where(g => g.Id == groupId).ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// One person leaves one group: their kudos both ways go, their open invitations are revoked, an empty group is deleted, and a group
    /// left without an administrator passes to its oldest member.
    /// </summary>
    public static async Task<int> LeaveAsync(TrazoDbContext db, Guid userId, Guid groupId, CancellationToken ct)
    {
        var me = await db.CommunityMemberships.AsNoTracking().FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == userId, ct);
        if (me is null) return 0;
        var rows = await db.CommunityKudos.Where(k => k.FromMembershipId == me.Id || k.TargetMembershipId == me.Id).ExecuteDeleteAsync(ct);
        rows += await db.CommunityInvites.Where(i => i.GroupId == groupId && i.CreatedByUserId == userId && i.UsedAt == null).ExecuteDeleteAsync(ct);
        rows += await db.CommunityMemberships.Where(m => m.Id == me.Id).ExecuteDeleteAsync(ct);
        var rest = await db.CommunityMemberships.AsNoTracking().Where(m => m.GroupId == groupId).ToListAsync(ct);
        if (rest.Count == 0)
        {
            await DeleteGroupAsync(db, groupId, ct);
        }
        else if (rest.All(m => m.Role != CommunityRoles.Admin))
        {
            var heir = rest.OrderBy(m => m.JoinedAt).First().Id;
            await db.CommunityMemberships.Where(m => m.Id == heir).ExecuteUpdateAsync(u => u.SetProperty(m => m.Role, CommunityRoles.Admin), ct);
        }
        return rows;
    }

    /// <summary>Complaints older than the retention period go. Returns how many.</summary>
    public static Task<int> PurgeReportsAsync(TrazoDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var expired = now - CommunityRules.ReportRetention;
        return db.CommunityReports.Where(r => r.CreatedAt < expired).ExecuteDeleteAsync(ct);
    }

    /// <summary>Everything Community holds about an account. Reports about or by it lose the link and the alias.</summary>
    public static async Task<int> EraseAccountAsync(TrazoDbContext db, Guid userId, CancellationToken ct)
    {
        var rows = 0;
        foreach (var groupId in await db.CommunityMemberships.Where(m => m.UserId == userId).Select(m => m.GroupId).ToListAsync(ct))
        {
            await UserWriteLock.AcquireAsync(db, groupId, ct);
            rows += await LeaveAsync(db, userId, groupId, ct);
        }
        rows += await db.CommunityGlobalEntries.Where(e => e.UserId == userId).ExecuteDeleteAsync(ct);
        rows += await db.CommunityBans.Where(b => b.UserId == userId).ExecuteDeleteAsync(ct);
        rows += await db.CommunityBlocks.Where(b => b.BlockerUserId == userId || b.BlockedUserId == userId).ExecuteDeleteAsync(ct);
        await db.CommunityInvites.Where(i => i.CreatedByUserId == userId).ExecuteUpdateAsync(u => u.SetProperty(i => i.CreatedByUserId, (Guid?)null), ct);
        await db.CommunityInvites.Where(i => i.UsedByUserId == userId).ExecuteUpdateAsync(u => u.SetProperty(i => i.UsedByUserId, (Guid?)null), ct);
        await db.CommunityReports.Where(r => r.ReportedUserId == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.ReportedUserId, (Guid?)null).SetProperty(r => r.Alias, (string?)null), ct);
        await db.CommunityReports.Where(r => r.ReporterUserId == userId).ExecuteUpdateAsync(u => u.SetProperty(r => r.ReporterUserId, (Guid?)null), ct);
        rows += await db.CommunityProfiles.Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);
        return rows;
    }
}

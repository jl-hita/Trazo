using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Community;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Community;

/// <summary>Groups, members, invitations, blocks and reports.</summary>
public sealed partial class CommunityService
{
    public async Task<CommunityResult<GroupDetail>> GroupAsync(Guid userId, Guid groupId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<GroupDetail>.Fail(error!.Value);
        var config = await settings.GetAsync(ct);
        var today = await TodayAsync(userId, ct);
        var snapshot = await LoadAsync(userId, [groupId], today, ct);
        var group = snapshot.Groups[0];
        var month = CommunityRules.MonthOf(today);
        var challenges = snapshot.Challenges.OrderByDescending(c => c.Month).ThenBy(c => c.CreatedAt).Take(6)
            .Select(c => View(snapshot, c, userId, today)).ToList();
        var mine = await db.CommunityBlocks.AsNoTracking().Where(b => b.BlockerUserId == userId).Select(b => b.BlockedUserId).ToListAsync(ct);
        var members = snapshot.Members.OrderBy(m => m.JoinedAt)
            .Select(m => new MemberView(m.Id, m.Alias, m.Role, m.UserId == userId, mine.Contains(m.UserId))).ToList();
        var taken = snapshot.Challenges.Where(c => c.Month == month).Select(c => c.Kind).ToList();
        var templates = me.Role == CommunityRoles.Admin && taken.Count < CommunityRules.MaxChallengesPerMonth && members.Count >= 2
            // Only what the group can still reach this month: late in the month some targets, or all of them, drop out.
            ? CommunityChallengeKinds.All.Except(taken)
                .Select(k => new ChallengeTemplate(k, CommunityRules.Targets(k, members.Count).Where(t => Reachable(snapshot, groupId, k, t, today)).ToList()))
                .Where(t => t.Targets.Count > 0).ToList()
            : [];
        return CommunityResult<GroupDetail>.Ok(new(group.Id, group.Name, group.Description, config.MaxMembers,
            new MeView(me.Id, me.Alias, me.Role, me.SharingSince != null, me.Muted, me.SharingDetailSince != null), members, challenges, templates));
    }

    public async Task<CommunityResult<Guid>> CreateGroupAsync(Guid userId, string? name, string? description, string? alias, bool share, CancellationToken ct)
    {
        if (await GateAsync(userId, ct) is { } gate) return CommunityResult<Guid>.Fail(gate);
        if (CommunityRules.CleanText(name, 3, 30) is not { } cleanName) return CommunityResult<Guid>.Fail(CommunityError.InvalidName);
        if (CommunityRules.CleanText(alias, 2, 24) is not { } cleanAlias) return CommunityResult<Guid>.Fail(CommunityError.InvalidAlias);
        string? cleanDescription = null;
        if (!string.IsNullOrWhiteSpace(description) && (cleanDescription = CommunityRules.CleanText(description, 1, 140)) is null)
            return CommunityResult<Guid>.Fail(CommunityError.InvalidDescription);
        var config = await settings.GetAsync(ct);
        return await LockedAsync(async () =>
        {
            var now = clock.GetUtcNow();
            var joined = await db.CommunityMemberships.AsNoTracking().Where(m => m.UserId == userId).Select(m => new { m.GroupId }).ToListAsync(ct);
            if (joined.Count >= config.MaxGroups) return CommunityResult<Guid>.Fail(CommunityError.GroupLimit);
            var dayAgo = now.AddDays(-1);
            var ids = joined.Select(j => j.GroupId).ToList();
            if (await db.CommunityGroups.CountAsync(g => ids.Contains(g.Id) && g.CreatedAt > dayAgo, ct) >= CommunityRules.MaxGroupsCreatedPerDay)
                return CommunityResult<Guid>.Fail(CommunityError.GroupLimit);
            var group = new CommunityGroup { Id = Guid.NewGuid(), Name = cleanName, Description = cleanDescription, CreatedAt = now, UpdatedAt = now };
            db.CommunityGroups.Add(group);
            await db.SaveChangesAsync(ct);
            db.CommunityMemberships.Add(new CommunityMembership
            {
                Id = Guid.NewGuid(), GroupId = group.Id, UserId = userId, Alias = cleanAlias, Role = CommunityRoles.Admin,
                JoinedAt = now, SharingSince = share ? now : null
            });
            await db.SaveChangesAsync(ct);
            return CommunityResult<Guid>.Ok(group.Id);
        }, ct, userId);
    }

    public async Task<CommunityResult<bool>> UpdateGroupAsync(Guid userId, Guid groupId, string? name, string? description, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        if (CommunityRules.CleanText(name, 3, 30) is not { } cleanName) return CommunityResult<bool>.Fail(CommunityError.InvalidName);
        string? cleanDescription = null;
        if (!string.IsNullOrWhiteSpace(description) && (cleanDescription = CommunityRules.CleanText(description, 1, 140)) is null)
            return CommunityResult<bool>.Fail(CommunityError.InvalidDescription);
        var now = clock.GetUtcNow();
        await db.CommunityGroups.Where(g => g.Id == groupId).ExecuteUpdateAsync(u => u
            .SetProperty(g => g.Name, cleanName).SetProperty(g => g.Description, cleanDescription).SetProperty(g => g.UpdatedAt, now), ct);
        return CommunityResult<bool>.Ok(true);
    }

    public async Task<CommunityResult<bool>> DeleteGroupAsync(Guid userId, Guid groupId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        return await LockedAsync(async () =>
        {
            await CommunityEraser.DeleteGroupAsync(db, groupId, ct);
            return CommunityResult<bool>.Ok(true);
        }, ct, groupId);
    }

    /// <summary>The member's own choices in a group. Turning sharing off hides the activity at once and removes the kudos it received.</summary>
    public async Task<CommunityResult<bool>> UpdateMeAsync(Guid userId, Guid groupId, string? alias, bool? sharing, bool? muted, CancellationToken ct, bool? detail = null)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        string? cleanAlias = null;
        if (alias is not null && (cleanAlias = CommunityRules.CleanText(alias, 2, 24)) is null)
            return CommunityResult<bool>.Fail(CommunityError.InvalidAlias);
        return await LockedAsync(async () =>
        {
            var row = await db.CommunityMemberships.FirstOrDefaultAsync(m => m.Id == me.Id, ct);
            if (row is null) return CommunityResult<bool>.Fail(CommunityError.NotFound);
            if (cleanAlias is not null) row.Alias = cleanAlias;
            if (muted is { } m) row.Muted = m;
            if (sharing == true) row.SharingSince ??= clock.GetUtcNow();
            // Only on top of sharing the days, and only from now.
            if (detail == true && row.SharingSince != null) row.SharingDetailSince ??= clock.GetUtcNow();
            if (detail == false) row.SharingDetailSince = null;
            if (sharing == false)
            {
                row.SharingSince = null;
                row.SharingDetailSince = null;
                await db.CommunityKudos.Where(k => k.TargetMembershipId == me.Id).ExecuteDeleteAsync(ct);
            }
            await db.SaveChangesAsync(ct);
            return CommunityResult<bool>.Ok(true);
        }, ct, groupId);
    }

    public async Task<CommunityResult<bool>> LeaveAsync(Guid userId, Guid groupId, CancellationToken ct)
    {
        // Leaving is always possible, even suspended or with Community switched off.
        if (!await db.CommunityMemberships.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct))
            return CommunityResult<bool>.Fail(CommunityError.NotFound);
        return await LockedAsync(async () =>
        {
            await CommunityEraser.LeaveAsync(db, userId, groupId, ct);
            return CommunityResult<bool>.Ok(true);
        }, ct, groupId);
    }

    public async Task<CommunityResult<bool>> RemoveMemberAsync(Guid userId, Guid groupId, Guid memberId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        return await LockedAsync(async () =>
        {
            var target = await db.CommunityMemberships.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memberId && m.GroupId == groupId, ct);
            if (target is null || target.Id == me.Id) return CommunityResult<bool>.Fail(CommunityError.NotFound);
            await CommunityEraser.LeaveAsync(db, target.UserId, groupId, ct);
            if (!await db.CommunityBans.AnyAsync(b => b.GroupId == groupId && b.UserId == target.UserId, ct))
                db.CommunityBans.Add(new CommunityBan { Id = Guid.NewGuid(), GroupId = groupId, UserId = target.UserId, CreatedAt = clock.GetUtcNow() });
            await db.SaveChangesAsync(ct);
            return CommunityResult<bool>.Ok(true);
        }, ct, groupId);
    }

    public async Task<CommunityResult<bool>> TransferAdminAsync(Guid userId, Guid groupId, Guid memberId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        return await LockedAsync(async () =>
        {
            var mine = await db.CommunityMemberships.FirstOrDefaultAsync(m => m.Id == me.Id && m.Role == CommunityRoles.Admin, ct);
            var target = await db.CommunityMemberships.FirstOrDefaultAsync(m => m.Id == memberId && m.GroupId == groupId && m.Id != me.Id, ct);
            if (mine is null) return CommunityResult<bool>.Fail(CommunityError.Forbidden);
            if (target is null) return CommunityResult<bool>.Fail(CommunityError.NotFound);
            (mine.Role, target.Role) = (CommunityRoles.Member, CommunityRoles.Admin);
            await db.SaveChangesAsync(ct);
            return CommunityResult<bool>.Ok(true);
        }, ct, groupId);
    }

    // ---------------------------------------------------------------- invitations

    public async Task<CommunityResult<IReadOnlyList<InviteView>>> InvitesAsync(Guid userId, Guid groupId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<IReadOnlyList<InviteView>>.Fail(error!.Value);
        var now = clock.GetUtcNow();
        var rows = await db.CommunityInvites.AsNoTracking().Where(i => i.GroupId == groupId).OrderByDescending(i => i.CreatedAt).Take(20).ToListAsync(ct);
        return CommunityResult<IReadOnlyList<InviteView>>.Ok(rows.Select(i => new InviteView(i.Id, i.CreatedAt, i.ExpiresAt,
            i.UsedAt != null ? "used" : i.RevokedAt != null ? "revoked" : i.DeclinedAt != null ? "declined" : i.ExpiresAt <= now ? "expired" : "active")).ToList());
    }

    public async Task<CommunityResult<CreatedInvite>> CreateInviteAsync(Guid userId, Guid groupId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<CreatedInvite>.Fail(error!.Value);
        var config = await settings.GetAsync(ct);
        return await LockedAsync(async () =>
        {
            var now = clock.GetUtcNow();
            if (await db.CommunityMemberships.CountAsync(m => m.GroupId == groupId, ct) >= config.MaxMembers)
                return CommunityResult<CreatedInvite>.Fail(CommunityError.GroupFull);
            var dayAgo = now.AddDays(-1);
            var active = await db.CommunityInvites.CountAsync(i => i.GroupId == groupId && i.UsedAt == null && i.RevokedAt == null && i.DeclinedAt == null && i.ExpiresAt > now, ct);
            var today = await db.CommunityInvites.CountAsync(i => i.GroupId == groupId && i.CreatedAt > dayAgo, ct);
            if (active >= CommunityRules.MaxActiveInvites || today >= CommunityRules.MaxInvitesPerDay)
                return CommunityResult<CreatedInvite>.Fail(CommunityError.InviteLimit);
            var code = CommunityRules.NewCode();
            var invite = new CommunityInvite
            {
                Id = Guid.NewGuid(), GroupId = groupId, CodeHash = CommunityRules.Hash(code), CreatedByUserId = userId,
                CreatedAt = now, ExpiresAt = now.AddDays(CommunityRules.InviteDays)
            };
            db.CommunityInvites.Add(invite);
            await db.SaveChangesAsync(ct);
            return CommunityResult<CreatedInvite>.Ok(new(invite.Id, code, invite.ExpiresAt));
        }, ct, groupId);
    }

    public async Task<CommunityResult<bool>> RevokeInviteAsync(Guid userId, Guid groupId, Guid inviteId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        var now = clock.GetUtcNow();
        var changed = await db.CommunityInvites.Where(i => i.Id == inviteId && i.GroupId == groupId && i.RevokedAt == null && i.UsedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(i => i.RevokedAt, now), ct);
        return changed == 1 ? CommunityResult<bool>.Ok(true) : CommunityResult<bool>.Fail(CommunityError.NotFound);
    }

    /// <summary>
    /// Why a code that cannot be used is refused. Whoever got in with it and is still in the group is told so (opening the link again is
    /// common); everyone else gets the same answer as for an unknown code.
    /// </summary>
    private async Task<CommunityError> RefusalAsync(Guid userId, string? code, CancellationToken ct)
    {
        if (CommunityRules.NormalizeCode(code) is not { } normalized) return CommunityError.InviteInvalid;
        var hash = CommunityRules.Hash(normalized);
        var mine = await db.CommunityInvites.AnyAsync(i => i.CodeHash == hash && i.UsedByUserId == userId
            && db.CommunityMemberships.Any(m => m.GroupId == i.GroupId && m.UserId == userId), ct);
        return mine ? CommunityError.AlreadyMember : CommunityError.InviteInvalid;
    }

    /// <summary>
    /// The usable invitation behind a code, for this account. Unknown, expired, revoked, used, declined, banned and blocked all come out
    /// the same, so a code tells nothing to someone who should not have it.
    /// </summary>
    private async Task<CommunityInvite?> UsableInviteAsync(Guid userId, string? code, CancellationToken ct)
    {
        if (CommunityRules.NormalizeCode(code) is not { } normalized) return null;
        var hash = CommunityRules.Hash(normalized);
        var now = clock.GetUtcNow();
        var invite = await db.CommunityInvites.AsNoTracking().FirstOrDefaultAsync(
            i => i.CodeHash == hash && i.UsedAt == null && i.RevokedAt == null && i.DeclinedAt == null && i.ExpiresAt > now, ct);
        if (invite is null) return null;
        var groupId = invite.GroupId;
        if (await db.CommunityBans.AnyAsync(b => b.GroupId == groupId && b.UserId == userId, ct)) return null;
        var members = db.CommunityMemberships.Where(m => m.GroupId == groupId).Select(m => m.UserId);
        var blocked = await db.CommunityBlocks.AnyAsync(b =>
            (b.BlockerUserId == userId && members.Contains(b.BlockedUserId)) || (b.BlockedUserId == userId && members.Contains(b.BlockerUserId)), ct);
        return blocked ? null : invite;
    }

    public async Task<CommunityResult<InvitePreview>> PreviewInviteAsync(Guid userId, string? code, CancellationToken ct)
    {
        var config = await settings.GetAsync(ct);
        if (!config.Enabled) return CommunityResult<InvitePreview>.Fail(CommunityError.Disabled);
        if ((await ProfileAsync(userId, ct))?.SuspendedAt != null) return CommunityResult<InvitePreview>.Fail(CommunityError.Suspended);
        if (await UsableInviteAsync(userId, code, ct) is not { } invite) return CommunityResult<InvitePreview>.Fail(await RefusalAsync(userId, code, ct));
        if (await db.CommunityMemberships.AnyAsync(m => m.GroupId == invite.GroupId && m.UserId == userId, ct))
            return CommunityResult<InvitePreview>.Fail(CommunityError.AlreadyMember);
        var name = await db.CommunityGroups.Where(g => g.Id == invite.GroupId).Select(g => g.Name).FirstAsync(ct);
        var count = await db.CommunityMemberships.CountAsync(m => m.GroupId == invite.GroupId, ct);
        return CommunityResult<InvitePreview>.Ok(new(name, count, config.MaxMembers));
    }

    public async Task<CommunityResult<Guid>> AcceptInviteAsync(Guid userId, string? code, string? alias, bool share, CancellationToken ct)
    {
        if (await GateAsync(userId, ct) is { } gate) return CommunityResult<Guid>.Fail(gate);
        if (CommunityRules.CleanText(alias, 2, 24) is not { } cleanAlias) return CommunityResult<Guid>.Fail(CommunityError.InvalidAlias);
        if (await UsableInviteAsync(userId, code, ct) is not { } found) return CommunityResult<Guid>.Fail(await RefusalAsync(userId, code, ct));
        var config = await settings.GetAsync(ct);
        var groupId = found.GroupId;
        var notify = new List<Guid>();
        var result = await LockedAsync(async () =>
        {
            var now = clock.GetUtcNow();
            if (await db.CommunityMemberships.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct))
                return CommunityResult<Guid>.Fail(CommunityError.AlreadyMember);
            if (await db.CommunityMemberships.CountAsync(m => m.UserId == userId, ct) >= config.MaxGroups)
                return CommunityResult<Guid>.Fail(CommunityError.GroupLimit);
            if (await db.CommunityMemberships.CountAsync(m => m.GroupId == groupId, ct) >= config.MaxMembers)
                return CommunityResult<Guid>.Fail(CommunityError.GroupFull);
            // Consumed by a conditional update: two people with the same code cannot both get in.
            var consumed = await db.CommunityInvites
                .Where(i => i.Id == found.Id && i.UsedAt == null && i.RevokedAt == null && i.DeclinedAt == null && i.ExpiresAt > now)
                .ExecuteUpdateAsync(u => u.SetProperty(i => i.UsedAt, now).SetProperty(i => i.UsedByUserId, userId), ct);
            if (consumed != 1) return CommunityResult<Guid>.Fail(CommunityError.InviteInvalid);
            db.CommunityMemberships.Add(new CommunityMembership
            {
                Id = Guid.NewGuid(), GroupId = groupId, UserId = userId, Alias = cleanAlias, Role = CommunityRoles.Member,
                JoinedAt = now, SharingSince = share ? now : null
            });
            await db.SaveChangesAsync(ct);
            notify = await db.CommunityMemberships.Where(m => m.GroupId == groupId && m.Role == CommunityRoles.Admin && !m.Muted && m.UserId != userId
                    && db.CommunityProfiles.Any(p => p.UserId == m.UserId && p.NotifyMembers))
                .Select(m => m.UserId).ToListAsync(ct);
            return CommunityResult<Guid>.Ok(groupId);
        }, ct, userId, groupId);
        return result.Succeeded && notify.Count > 0 ? result with { Notice = new CommunityNotice(notify, "community-joined") } : result;
    }

    public async Task<CommunityResult<bool>> DeclineInviteAsync(Guid userId, string? code, CancellationToken ct)
    {
        if (!(await settings.GetAsync(ct)).Enabled) return CommunityResult<bool>.Fail(CommunityError.Disabled);
        if (await UsableInviteAsync(userId, code, ct) is not { } invite) return CommunityResult<bool>.Fail(await RefusalAsync(userId, code, ct));
        if (await db.CommunityMemberships.AnyAsync(m => m.GroupId == invite.GroupId && m.UserId == userId, ct))
            return CommunityResult<bool>.Fail(CommunityError.AlreadyMember);
        var now = clock.GetUtcNow();
        await db.CommunityInvites.Where(i => i.Id == invite.Id && i.UsedAt == null).ExecuteUpdateAsync(u => u.SetProperty(i => i.DeclinedAt, now), ct);
        return CommunityResult<bool>.Ok(true);
    }

    // ---------------------------------------------------------------- blocks and reports

    public async Task<CommunityResult<bool>> BlockAsync(Guid userId, Guid groupId, Guid memberId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        var target = await db.CommunityMemberships.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memberId && m.GroupId == groupId, ct);
        if (target is null || target.UserId == userId) return CommunityResult<bool>.Fail(CommunityError.NotFound);
        if (await db.CommunityBlocks.AnyAsync(b => b.BlockerUserId == userId && b.BlockedUserId == target.UserId, ct)) return CommunityResult<bool>.Ok(true);
        db.CommunityBlocks.Add(new CommunityBlock
        {
            Id = Guid.NewGuid(), BlockerUserId = userId, BlockedUserId = target.UserId, Label = target.Alias, CreatedAt = clock.GetUtcNow()
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex)) { db.ChangeTracker.Clear(); }
        // Kudos already exchanged between the two go too.
        var mine = db.CommunityMemberships.Where(m => m.UserId == userId).Select(m => m.Id);
        var theirs = db.CommunityMemberships.Where(m => m.UserId == target.UserId).Select(m => m.Id);
        await db.CommunityKudos.Where(k => (mine.Contains(k.FromMembershipId) && theirs.Contains(k.TargetMembershipId))
            || (theirs.Contains(k.FromMembershipId) && mine.Contains(k.TargetMembershipId))).ExecuteDeleteAsync(ct);
        return CommunityResult<bool>.Ok(true);
    }

    public async Task<CommunityResult<bool>> UnblockAsync(Guid userId, Guid blockId, CancellationToken ct)
    {
        var deleted = await db.CommunityBlocks.Where(b => b.Id == blockId && b.BlockerUserId == userId).ExecuteDeleteAsync(ct);
        return deleted == 1 ? CommunityResult<bool>.Ok(true) : CommunityResult<bool>.Fail(CommunityError.NotFound);
    }

    public async Task<CommunityResult<bool>> ReportAsync(Guid userId, Guid groupId, Guid? memberId, string? reason, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        if (reason is null || !CommunityReportReasons.All.Contains(reason)) return CommunityResult<bool>.Fail(CommunityError.InvalidReason);
        CommunityMembership? target = null;
        if (memberId is { } id)
        {
            target = await db.CommunityMemberships.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id && m.GroupId == groupId, ct);
            if (target is null || target.UserId == userId) return CommunityResult<bool>.Fail(CommunityError.NotFound);
        }
        var now = clock.GetUtcNow();
        await CommunityEraser.PurgeReportsAsync(db, now, ct);
        var reported = target?.UserId;
        // The same complaint again while the first is open adds nothing.
        if (await db.CommunityReports.AnyAsync(r => r.ReporterUserId == userId && r.GroupId == groupId && r.ReportedUserId == reported && r.ResolvedAt == null, ct))
            return CommunityResult<bool>.Ok(true);
        var name = await db.CommunityGroups.Where(g => g.Id == groupId).Select(g => g.Name).FirstAsync(ct);
        db.CommunityReports.Add(new CommunityReport
        {
            Id = Guid.NewGuid(), ReporterUserId = userId, GroupId = groupId, ReportedUserId = reported,
            GroupName = name, Alias = target?.Alias, Reason = reason, CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        // Only a new complaint is announced, to the team: they are not in the notice's list, the sender looks them up.
        return CommunityResult<bool>.Ok(true, new CommunityNotice([], CommunityNotice.Report));
    }
}

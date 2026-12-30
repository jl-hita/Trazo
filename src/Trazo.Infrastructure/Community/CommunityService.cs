using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.Localization;
using Trazo.Domain.Community;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;

namespace Trazo.Infrastructure.Community;

/// <summary>
/// TRAZO Community: private groups, invitations, the shared activity, kudos and monthly challenges (docs/community.md).
/// <para>
/// Authorization is here and only here: every operation on a group starts from the caller's membership, and a group the caller does not
/// belong to answers exactly like one that does not exist. The shared activity is not stored: it is read from the workout log, only for
/// members who share and only from the moment they turned it on, and nothing but the member, the day and counts ever leaves this class.
/// </para>
/// </summary>
public sealed partial class CommunityService(TrazoDbContext db, ICommunitySettings settings, IUserTimeZone zones, TimeProvider clock, RequestLanguage language) : ICommunityService
{
    // ---------------------------------------------------------------- overview and settings

    public async Task<CommunityResult<CommunityOverview>> OverviewAsync(Guid userId, CancellationToken ct)
    {
        var config = await settings.GetAsync(ct);
        var profile = await ProfileAsync(userId, ct);
        var empty = new ContributionView(0, 0);
        if (!config.Enabled || profile is null || profile.SuspendedAt is not null)
            return CommunityResult<CommunityOverview>.Ok(new(config.Enabled, profile is not null, profile?.SuspendedAt is not null,
                config.MaxGroups, [], [], [], empty));

        var today = await TodayAsync(userId, ct);
        var snapshot = await LoadAsync(userId, await GroupIdsAsync(userId, ct), today, ct);
        var challenges = new List<ChallengeView>();
        foreach (var challenge in snapshot.Challenges.Where(c => c.Month == CommunityRules.MonthOf(today)).OrderBy(c => c.CreatedAt))
            challenges.Add(View(snapshot, challenge, userId, today));
        var month = CommunityRules.MonthOf(today);
        var myDays = snapshot.Members.Where(m => m.UserId == userId).SelectMany(m => snapshot.DaysOf(m))
            .Where(d => d >= month && d <= today).Distinct().Count();
        return CommunityResult<CommunityOverview>.Ok(new(
            true, true, false, config.MaxGroups, Summaries(snapshot, userId), challenges,
            await WithDetailAsync(snapshot, Activity(snapshot, userId, today).Take(15).ToList(), ct),
            new ContributionView(myDays, challenges.Count(c => c.Sharing && c.Status != "ended"))));
    }

    public async Task<CommunityResult<bool>> AcceptRulesAsync(Guid userId, CancellationToken ct)
    {
        if (!(await settings.GetAsync(ct)).Enabled) return CommunityResult<bool>.Fail(CommunityError.Disabled);
        var profile = await db.CommunityProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is null)
            db.CommunityProfiles.Add(new CommunityProfile { UserId = userId, AcceptedAt = clock.GetUtcNow(), RulesVersion = CommunityRules.Version });
        else profile.RulesVersion = CommunityRules.Version;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex)) { db.ChangeTracker.Clear(); }
        return CommunityResult<bool>.Ok(true);
    }

    public async Task<CommunityResult<CommunitySettingsView>> SettingsAsync(Guid userId, CancellationToken ct)
    {
        if (!(await settings.GetAsync(ct)).Enabled) return CommunityResult<CommunitySettingsView>.Fail(CommunityError.Disabled);
        var profile = await ProfileAsync(userId, ct);
        var today = await TodayAsync(userId, ct);
        var snapshot = await LoadAsync(userId, await GroupIdsAsync(userId, ct), today, ct);
        var blocks = await db.CommunityBlocks.AsNoTracking().Where(b => b.BlockerUserId == userId)
            .Select(b => new { b.Id, b.Label, b.CreatedAt }).ToListAsync(ct);
        return CommunityResult<CommunitySettingsView>.Ok(new(
            profile is not null, profile?.NotifyKudos ?? true, profile?.NotifyMembers ?? true, profile?.NotifyChallenges ?? true,
            Summaries(snapshot, userId), blocks.OrderBy(b => b.CreatedAt).Select(b => new BlockView(b.Id, b.Label)).ToList()));
    }

    /// <summary>Which notices the account wants. Works even when Community is off, so they can always be turned off.</summary>
    public async Task<CommunityResult<bool>> SaveNotificationsAsync(Guid userId, bool kudos, bool members, bool challenges, CancellationToken ct)
    {
        var profile = await db.CommunityProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is null) return CommunityResult<bool>.Fail(CommunityError.RulesRequired);
        (profile.NotifyKudos, profile.NotifyMembers, profile.NotifyChallenges) = (kudos, members, challenges);
        await db.SaveChangesAsync(ct);
        return CommunityResult<bool>.Ok(true);
    }

    // ---------------------------------------------------------------- shared helpers

    private Task<CommunityProfile?> ProfileAsync(Guid userId, CancellationToken ct) =>
        db.CommunityProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);

    /// <summary>Null when the account can use Community now; otherwise why not.</summary>
    private async Task<CommunityError?> GateAsync(Guid userId, CancellationToken ct)
    {
        if (!(await settings.GetAsync(ct)).Enabled) return CommunityError.Disabled;
        var profile = await ProfileAsync(userId, ct);
        if (profile is null) return CommunityError.RulesRequired;
        return profile.SuspendedAt is not null ? CommunityError.Suspended : null;
    }

    /// <summary>The caller's membership of a group, after the gate. The single door to everything inside a group.</summary>
    private async Task<(CommunityMembership? Me, CommunityError? Error)> MemberAsync(Guid userId, Guid groupId, CancellationToken ct, bool admin = false)
    {
        if (await GateAsync(userId, ct) is { } error) return (null, error);
        var me = await db.CommunityMemberships.AsNoTracking().FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == userId, ct);
        if (me is null) return (null, CommunityError.NotFound);
        return admin && me.Role != CommunityRoles.Admin ? (null, CommunityError.Forbidden) : (me, null);
    }

    private Task<List<Guid>> GroupIdsAsync(Guid userId, CancellationToken ct) =>
        db.CommunityMemberships.AsNoTracking().Where(m => m.UserId == userId).Select(m => m.GroupId).ToListAsync(ct);

    private async Task<DateOnly> TodayAsync(Guid userId, CancellationToken ct)
    {
        var zone = await zones.ResolveAsync(userId, ct);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
    }

    /// <summary>A transaction holding a lock per key, always taken in the order given (account before group).</summary>
    private async Task<T> LockedAsync<T>(Func<Task<T>> work, CancellationToken ct, params Guid[] keys)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var key in keys) await UserWriteLock.AcquireAsync(db, key, ct);
        var result = await work();
        await transaction.CommitAsync(ct);
        return result;
    }

    // ---------------------------------------------------------------- reading a set of groups

    private sealed record Snapshot(
        List<CommunityGroup> Groups, List<CommunityMembership> Members, ILookup<Guid, (DateOnly Day, DateTimeOffset At)> Logs,
        HashSet<Guid> Hidden, List<CommunityKudos> Kudos, List<CommunityChallenge> Challenges)
    {
        /// <summary>The distinct days a member shares: from the moment sharing was turned on; nothing when it is off.</summary>
        public List<DateOnly> DaysOf(CommunityMembership member) => member.SharingSince is not { } since
            ? [] : Logs[member.UserId].Where(l => l.At >= since).Select(l => l.Day).Distinct().OrderBy(d => d).ToList();
    }

    private async Task<Snapshot> LoadAsync(Guid viewer, List<Guid> groupIds, DateOnly today, CancellationToken ct)
    {
        var groups = await db.CommunityGroups.AsNoTracking().Where(g => groupIds.Contains(g.Id)).ToListAsync(ct);
        var members = await db.CommunityMemberships.AsNoTracking()
            .Where(m => groupIds.Contains(m.GroupId) && db.Users.Any(u => u.Id == m.UserId && u.DisabledAt == null)).ToListAsync(ct);
        var sharing = members.Where(m => m.SharingSince != null).ToList();
        var logs = new List<(Guid UserId, DateOnly Day, DateTimeOffset At)>();
        if (sharing.Count > 0)
        {
            var ids = sharing.Select(m => m.UserId).Distinct().ToList();
            var since = sharing.Min(m => m.SharingSince!.Value);
            var now = clock.GetUtcNow();
            // A valid workout: performed (not in the future), not marked as not done, and with at least one completed set.
            var rows = await db.WorkoutLogs.AsNoTracking()
                .Where(l => ids.Contains(l.UserId) && l.PerformedAt >= since && l.PerformedAt <= now && l.Outcome != WorkoutOutcome.NotCompleted
                    && db.WorkoutSetLogs.Any(s => s.WorkoutLogId == l.Id && s.Completed))
                .Select(l => new { l.UserId, l.PerformedOn, l.PerformedAt }).ToListAsync(ct);
            logs = rows.Select(r => (r.UserId, r.PerformedOn, r.PerformedAt)).ToList();
        }
        var blocks = await db.CommunityBlocks.AsNoTracking().Where(b => b.BlockerUserId == viewer || b.BlockedUserId == viewer)
            .Select(b => new { b.BlockerUserId, b.BlockedUserId }).ToListAsync(ct);
        var hidden = blocks.Select(b => b.BlockerUserId == viewer ? b.BlockedUserId : b.BlockerUserId).ToHashSet();
        var kudos = await db.CommunityKudos.AsNoTracking().Where(k => groupIds.Contains(k.GroupId)).ToListAsync(ct);
        var challenges = await db.CommunityChallenges.AsNoTracking().Where(c => groupIds.Contains(c.GroupId)).ToListAsync(ct);
        var snapshot = new Snapshot(groups, members, logs.ToLookup(l => l.UserId, l => (l.Day, l.At)), hidden, kudos, challenges);
        await SettleAsync(snapshot, today, ct);
        return snapshot;
    }

    /// <summary>Records, once, that a challenge was reached, or closes the result of a past month. Returns the ones reached now.</summary>
    private async Task<List<CommunityChallenge>> SettleAsync(Snapshot snapshot, DateOnly today, CancellationToken ct)
    {
        var reached = new List<CommunityChallenge>();
        var now = clock.GetUtcNow();
        foreach (var challenge in snapshot.Challenges.Where(c => c.AchievedAt is null && c.ClosedAt is null))
        {
            var (progress, goal) = CommunityRules.Progress(challenge.Kind, challenge.Target, DaysByMember(snapshot, challenge));
            var id = challenge.Id;
            if (progress >= goal)
            {
                var changed = await db.CommunityChallenges.Where(c => c.Id == id && c.AchievedAt == null && c.ClosedAt == null)
                    .ExecuteUpdateAsync(u => u.SetProperty(c => c.AchievedAt, now).SetProperty(c => c.FinalValue, progress).SetProperty(c => c.FinalGoal, goal), ct);
                (challenge.AchievedAt, challenge.FinalValue, challenge.FinalGoal) = (now, progress, goal);
                if (changed == 1) reached.Add(challenge);
            }
            else if (today > CommunityRules.EndOf(challenge.Month).AddDays(CommunityRules.CloseAfterDays))
            {
                await db.CommunityChallenges.Where(c => c.Id == id && c.ClosedAt == null)
                    .ExecuteUpdateAsync(u => u.SetProperty(c => c.ClosedAt, now).SetProperty(c => c.FinalValue, progress).SetProperty(c => c.FinalGoal, goal), ct);
                (challenge.ClosedAt, challenge.FinalValue, challenge.FinalGoal) = (now, progress, goal);
            }
        }
        return reached;
    }

    private static List<IReadOnlyCollection<DateOnly>> DaysByMember(Snapshot snapshot, CommunityChallenge challenge)
    {
        var end = CommunityRules.EndOf(challenge.Month);
        return snapshot.Members.Where(m => m.GroupId == challenge.GroupId && m.SharingSince != null)
            .Select(m => (IReadOnlyCollection<DateOnly>)snapshot.DaysOf(m).Where(d => d >= challenge.Month && d <= end).ToList()).ToList();
    }

    private static bool Reachable(Snapshot snapshot, Guid groupId, string kind, int target, DateOnly today)
    {
        var month = CommunityRules.MonthOf(today);
        var end = CommunityRules.EndOf(month);
        return CommunityRules.Reachable(kind, target, snapshot.Members.Where(m => m.GroupId == groupId)
            .Select(m => ((IReadOnlyCollection<DateOnly>)snapshot.DaysOf(m).Where(d => d >= month && d <= end).ToList(), m.SharingSince != null))
            .ToList(), today, end);
    }

    private static ChallengeView View(Snapshot snapshot, CommunityChallenge challenge, Guid viewer, DateOnly today)
    {
        var group = snapshot.Groups.First(g => g.Id == challenge.GroupId);
        var end = CommunityRules.EndOf(challenge.Month);
        var members = snapshot.Members.Where(m => m.GroupId == challenge.GroupId).OrderBy(m => m.JoinedAt).ThenBy(m => m.Alias, StringComparer.Ordinal).ToList();
        var (progress, goal) = CommunityRules.Progress(challenge.Kind, challenge.Target, DaysByMember(snapshot, challenge));
        // A reached or closed result is what it was then: later departures do not rewrite it.
        if (challenge.FinalValue is { } final) (progress, goal) = (final, challenge.FinalGoal ?? goal);
        bool InMonth(DateOnly d) => d >= challenge.Month && d <= end;
        var me = members.FirstOrDefault(m => m.UserId == viewer);
        // Who has taken part, without figures and without naming anyone who has not.
        var participants = members.Where(m => !snapshot.Hidden.Contains(m.UserId) && snapshot.DaysOf(m).Any(InMonth)).Select(m => m.Alias).ToList();
        return new ChallengeView(
            challenge.Id, group.Id, group.Name, challenge.Kind, challenge.Target, progress, goal, CommunityRules.StatusOf(challenge, today),
            challenge.Month, end, CommunityRules.MemberCapDays, participants, members.Count(m => m.SharingSince != null),
            me is null ? 0 : snapshot.DaysOf(me).Count(InMonth), me?.SharingSince != null);
    }

    private static List<GroupSummary> Summaries(Snapshot snapshot, Guid viewer) =>
        snapshot.Members.Where(m => m.UserId == viewer).OrderBy(m => m.JoinedAt)
            .Select(me =>
            {
                var group = snapshot.Groups.First(g => g.Id == me.GroupId);
                return new GroupSummary(group.Id, group.Name, group.Description, me.Role,
                    snapshot.Members.Count(m => m.GroupId == group.Id), me.SharingSince != null);
            }).ToList();

    /// <summary>The first day of the recent activity: what the feed shows and what can still be recognised.</summary>
    private static DateOnly RecentFrom(DateOnly today) => today.AddDays(-(CommunityRules.ActivityDays - 1));

    /// <summary>The activity between two days (by default, the recent one), newest first, as this viewer may see it.</summary>
    private static List<ActivityView> Activity(Snapshot snapshot, Guid viewer, DateOnly today, DateOnly? since = null, DateOnly? until = null)
    {
        var recent = RecentFrom(today);
        var from = since ?? recent;
        var to = until ?? DateOnly.MaxValue;
        var items = new List<ActivityView>();
        foreach (var group in snapshot.Groups)
        {
            var members = snapshot.Members.Where(m => m.GroupId == group.Id).ToList();
            var mine = members.FirstOrDefault(m => m.UserId == viewer);
            if (mine is null) continue;
            var visible = members.Where(m => !snapshot.Hidden.Contains(m.UserId)).ToList();
            var aliases = visible.ToDictionary(m => m.Id, m => m.Alias);
            var kudos = snapshot.Kudos.Where(k => k.GroupId == group.Id && aliases.ContainsKey(k.FromMembershipId)).ToLookup(k => k.ActivityKey);

            ActivityView Item(string key, string type, CommunityMembership member, DateOnly date, int? value, bool recognisable)
            {
                var given = kudos[key].OrderBy(k => k.CreatedAt).ToList();
                var own = member.Id == mine.Id;
                return new ActivityView(key, type, group.Id, group.Name, member.Id, member.Alias, date, value, null, own,
                    given.Count, given.Select(k => aliases[k.FromMembershipId]).ToList(), given.Any(k => k.FromMembershipId == mine.Id), recognisable && !own && date >= recent);
            }

            foreach (var member in visible.Where(m => m.SharingSince != null))
            {
                var days = snapshot.DaysOf(member);
                items.AddRange(days.Where(d => d >= from && d <= to).Select(d => Item(CommunityRules.WorkoutKey(member.Id, d), "workout", member, d, null, true)));
                items.AddRange(CommunityRules.Milestones.Where(n => n <= days.Count && days[n - 1] >= from && days[n - 1] <= to)
                    .Select(n => Item(CommunityRules.MilestoneKey(member.Id, n), "milestone", member, days[n - 1], n, true)));
                var joined = DateOnly.FromDateTime(member.JoinedAt.UtcDateTime);
                if (joined >= from && joined <= to) items.Add(Item($"j:{member.Id:N}", "joined", member, joined, null, false));
            }
            foreach (var challenge in snapshot.Challenges.Where(c => c.GroupId == group.Id && c.AchievedAt != null))
            {
                var date = DateOnly.FromDateTime(challenge.AchievedAt!.Value.UtcDateTime);
                if (date >= from && date <= to)
                    items.Add(new ActivityView($"c:{challenge.Id:N}", "challenge", group.Id, group.Name, null, null, date, challenge.FinalValue,
                        challenge.Kind, false, 0, [], false, false));
            }
        }
        return items.OrderByDescending(i => i.Date).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
    }
}

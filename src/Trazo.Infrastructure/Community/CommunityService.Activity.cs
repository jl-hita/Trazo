using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Community;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Community;

/// <summary>The activity feed, kudos and challenges.</summary>
public sealed partial class CommunityService
{
    public const int MaxPage = 50;

    public async Task<CommunityResult<ActivityPage>> ActivityAsync(Guid userId, Guid groupId, string? cursor, int take, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<ActivityPage>.Fail(error!.Value);
        var today = await TodayAsync(userId, ct);
        var snapshot = await LoadAsync(userId, [groupId], today, ct);
        var items = Activity(snapshot, userId, today);
        // Keyset cursor "yyyyMMdd|id": stable while new days appear above.
        var parts = cursor?.Split('|', 2);
        if (parts is { Length: 2 } && DateOnly.TryParseExact(parts[0], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            items = items.Where(i => i.Date < date || (i.Date == date && string.CompareOrdinal(i.Id, parts[1]) > 0)).ToList();
        var size = Math.Clamp(take, 1, MaxPage);
        var page = items.Take(size).ToList();
        var next = items.Count > size ? $"{page[^1].Date:yyyyMMdd}|{page[^1].Id}" : null;
        return CommunityResult<ActivityPage>.Ok(new(await WithDetailAsync(snapshot, page, ct), next));
    }

    /// <summary>
    /// One month of the group's activity, whole: everything each member has shared since they turned sharing on. Read like the feed and with
    /// the same filters; older days can be seen but no longer recognised.
    /// </summary>
    public async Task<CommunityResult<ActivityMonth>> HistoryAsync(Guid userId, Guid groupId, string? month, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<ActivityMonth>.Fail(error!.Value);
        var today = await TodayAsync(userId, ct);
        var snapshot = await LoadAsync(userId, [groupId], today, ct);
        var current = CommunityRules.MonthOf(today);
        var created = DateOnly.FromDateTime(snapshot.Groups[0].CreatedAt.UtcDateTime);
        // Someone may have shared days logged in their own time zone before the group's creation day in UTC.
        var first = CommunityRules.MonthOf(snapshot.Members.SelectMany(snapshot.DaysOf).Append(created).Min());
        var asked = DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : current;
        var shown = asked < first ? first : asked > current ? current : asked;
        var items = Activity(snapshot, userId, today, shown, CommunityRules.EndOf(shown));
        return CommunityResult<ActivityMonth>.Ok(new(shown.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            first.ToString("yyyy-MM", CultureInfo.InvariantCulture), await WithDetailAsync(snapshot, items, ct)));
    }

    public async Task<CommunityResult<KudosView>> SetKudosAsync(Guid userId, Guid groupId, string activityId, bool give, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<KudosView>.Fail(error!.Value);
        var today = await TodayAsync(userId, ct);
        var snapshot = await LoadAsync(userId, [groupId], today, ct);
        // Only what this viewer can see in the feed can be recognised: the key is never trusted.
        var item = Activity(snapshot, userId, today).FirstOrDefault(i => i.Id == activityId);
        if (item is null || !item.CanKudos) return CommunityResult<KudosView>.Fail(CommunityError.ActivityNotFound);

        CommunityNotice? notice = null;
        if (give && !item.MyKudos)
        {
            db.CommunityKudos.Add(new CommunityKudos
            {
                Id = Guid.NewGuid(), GroupId = groupId, ActivityKey = activityId, TargetMembershipId = item.MemberId!.Value,
                FromMembershipId = me.Id, CreatedAt = clock.GetUtcNow()
            });
            try
            {
                await db.SaveChangesAsync(ct);
                notice = await KudosNoticeAsync(snapshot.Members.First(m => m.Id == item.MemberId), ct);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex)) { db.ChangeTracker.Clear(); }
        }
        else if (!give)
        {
            await db.CommunityKudos.Where(k => k.FromMembershipId == me.Id && k.ActivityKey == activityId).ExecuteDeleteAsync(ct);
        }

        var given = await db.CommunityKudos.AsNoTracking().Where(k => k.GroupId == groupId && k.ActivityKey == activityId).ToListAsync(ct);
        var visible = snapshot.Members.Where(m => m.GroupId == groupId && !snapshot.Hidden.Contains(m.UserId)).ToDictionary(m => m.Id, m => m.Alias);
        var names = given.Where(k => visible.ContainsKey(k.FromMembershipId)).OrderBy(k => k.CreatedAt).ToList();
        return CommunityResult<KudosView>.Ok(new(names.Count, names.Select(k => visible[k.FromMembershipId]).ToList(), names.Any(k => k.FromMembershipId == me.Id)), notice);
    }

    /// <summary>At most one kudos notice per person every few hours, whatever they receive.</summary>
    private async Task<CommunityNotice?> KudosNoticeAsync(CommunityMembership target, CancellationToken ct)
    {
        if (target.Muted) return null;
        var now = clock.GetUtcNow();
        var before = now - CommunityRules.KudosPushInterval;
        var claimed = await db.CommunityProfiles
            .Where(p => p.UserId == target.UserId && p.NotifyKudos && (p.LastKudosPushAt == null || p.LastKudosPushAt < before))
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.LastKudosPushAt, now), ct);
        return claimed == 1 ? new CommunityNotice([target.UserId], "community-kudos") : null;
    }

    public async Task<CommunityResult<ChallengeView>> ChallengeAsync(Guid userId, Guid groupId, Guid challengeId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct);
        if (me is null) return CommunityResult<ChallengeView>.Fail(error!.Value);
        var today = await TodayAsync(userId, ct);
        var snapshot = await LoadAsync(userId, [groupId], today, ct);
        var challenge = snapshot.Challenges.FirstOrDefault(c => c.Id == challengeId);
        return challenge is null ? CommunityResult<ChallengeView>.Fail(CommunityError.NotFound)
            : CommunityResult<ChallengeView>.Ok(View(snapshot, challenge, userId, today));
    }

    public async Task<CommunityResult<Guid>> CreateChallengeAsync(Guid userId, Guid groupId, string? kind, int target, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<Guid>.Fail(error!.Value);
        var today = await TodayAsync(userId, ct);
        var month = CommunityRules.MonthOf(today);
        var snapshot = await LoadAsync(userId, [groupId], today, ct);
        return await LockedAsync(async () =>
        {
            var members = await db.CommunityMemberships.CountAsync(m => m.GroupId == groupId, ct);
            if (kind is null || members < 2 || !CommunityRules.Targets(kind, members).Contains(target))
                return CommunityResult<Guid>.Fail(CommunityError.InvalidChallenge);
            var kinds = await db.CommunityChallenges.Where(c => c.GroupId == groupId && c.Month == month).Select(c => c.Kind).ToListAsync(ct);
            if (kinds.Contains(kind)) return CommunityResult<Guid>.Fail(CommunityError.ChallengeExists);
            if (kinds.Count >= CommunityRules.MaxChallengesPerMonth) return CommunityResult<Guid>.Fail(CommunityError.ChallengeLimit);
            if (!Reachable(snapshot, groupId, kind, target, today)) return CommunityResult<Guid>.Fail(CommunityError.InvalidChallenge);
            var challenge = new CommunityChallenge { Id = Guid.NewGuid(), GroupId = groupId, Kind = kind, Target = target, Month = month, CreatedAt = clock.GetUtcNow() };
            db.CommunityChallenges.Add(challenge);
            await db.SaveChangesAsync(ct);
            return CommunityResult<Guid>.Ok(challenge.Id);
        }, ct, groupId);
    }

    public async Task<CommunityResult<bool>> DeleteChallengeAsync(Guid userId, Guid groupId, Guid challengeId, CancellationToken ct)
    {
        var (me, error) = await MemberAsync(userId, groupId, ct, admin: true);
        if (me is null) return CommunityResult<bool>.Fail(error!.Value);
        var deleted = await db.CommunityChallenges.Where(c => c.Id == challengeId && c.GroupId == groupId && c.AchievedAt == null && c.ClosedAt == null)
            .ExecuteDeleteAsync(ct);
        return deleted == 1 ? CommunityResult<bool>.Ok(true) : CommunityResult<bool>.Fail(CommunityError.NotFound);
    }

    /// <summary>After a workout was registered: did a challenge of the person's groups just get reached?</summary>
    public async Task<IReadOnlyList<CommunityNotice>> AfterWorkoutAsync(Guid userId, CancellationToken ct)
    {
        if (!(await settings.GetAsync(ct)).Enabled) return [];
        var groupIds = await db.CommunityMemberships.Where(m => m.UserId == userId && m.SharingSince != null).Select(m => m.GroupId).ToListAsync(ct);
        if (groupIds.Count == 0 || !await db.CommunityChallenges.AnyAsync(c => groupIds.Contains(c.GroupId) && c.NotifiedAt == null && c.ClosedAt == null, ct))
            return [];
        await LoadAsync(userId, groupIds, await TodayAsync(userId, ct), ct); // settles
        return await ReachedNoticesAsync(groupIds, ct);
    }

    /// <summary>What the hourly worker sends: reached challenges nobody was told about, and the ones about to end.</summary>
    public async Task<IReadOnlyList<CommunityNotice>> DueNoticesAsync(CancellationToken ct)
    {
        if (!(await settings.GetAsync(ct)).Enabled) return [];
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var month = CommunityRules.MonthOf(today);
        var notices = new List<CommunityNotice>(await ReachedNoticesAsync(null, ct));
        if (today <= CommunityRules.EndOf(month).AddDays(-CommunityRules.ReminderDays)) return notices;

        var oldEnough = now.AddDays(-CommunityRules.ReminderMinAgeDays);
        var due = (await db.CommunityChallenges.AsNoTracking()
                .Where(c => c.Month == month && c.AchievedAt == null && c.ClosedAt == null && c.ReminderSentAt == null).ToListAsync(ct))
            .Where(c => c.CreatedAt <= oldEnough).ToList();
        if (due.Count == 0) return notices;
        var snapshot = await LoadAsync(Guid.Empty, due.Select(c => c.GroupId).Distinct().ToList(), today, ct);
        foreach (var challenge in due)
        {
            // Nothing to remind of when it was just reached, or can no longer be.
            if (snapshot.Challenges.First(c => c.Id == challenge.Id).AchievedAt != null
                || !Reachable(snapshot, challenge.GroupId, challenge.Kind, challenge.Target, today)) continue;
            var claimed = await db.CommunityChallenges.Where(c => c.Id == challenge.Id && c.ReminderSentAt == null)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.ReminderSentAt, now), ct);
            if (claimed == 1) await AddNoticeAsync(notices, challenge.GroupId, "community-ending", onlySharing: true, ct);
        }
        // Reading above may have settled one.
        notices.AddRange(await ReachedNoticesAsync(null, ct));
        return notices;
    }

    /// <summary>Claims each reached challenge once, whoever settled it, and addresses its notice.</summary>
    private async Task<List<CommunityNotice>> ReachedNoticesAsync(List<Guid>? groupIds, CancellationToken ct)
    {
        var reached = await db.CommunityChallenges.AsNoTracking()
            .Where(c => c.AchievedAt != null && c.NotifiedAt == null && (groupIds == null || groupIds.Contains(c.GroupId)))
            .Select(c => new { c.Id, c.GroupId }).ToListAsync(ct);
        var notices = new List<CommunityNotice>();
        var now = clock.GetUtcNow();
        foreach (var challenge in reached)
        {
            var claimed = await db.CommunityChallenges.Where(c => c.Id == challenge.Id && c.NotifiedAt == null)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.NotifiedAt, now), ct);
            if (claimed == 1) await AddNoticeAsync(notices, challenge.GroupId, "community-goal", onlySharing: false, ct);
        }
        return notices;
    }

    private async Task AddNoticeAsync(List<CommunityNotice> notices, Guid groupId, string kind, bool onlySharing, CancellationToken ct)
    {
        var recipients = await db.CommunityMemberships.Where(m => m.GroupId == groupId && !m.Muted && (!onlySharing || m.SharingSince != null)
                && db.CommunityProfiles.Any(p => p.UserId == m.UserId && p.NotifyChallenges && p.SuspendedAt == null))
            .Select(m => m.UserId).ToListAsync(ct);
        if (recipients.Count > 0) notices.Add(new CommunityNotice(recipients, kind));
    }
}

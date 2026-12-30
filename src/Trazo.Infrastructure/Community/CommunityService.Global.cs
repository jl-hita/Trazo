using Microsoft.EntityFrameworkCore;
using Trazo.Application.Localization;
using Trazo.Domain.Community;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Community;

/// <summary>A challenge for everyone as one person sees it. <see cref="Level"/> is how many targets they have reached.</summary>
public sealed record GlobalChallengeView(
    Guid Id, string Title, string Text, string Icon, string Color, string Metric, int MinPerWeek, DateOnly StartsOn, DateOnly EndsOn,
    IReadOnlyList<int> Targets, string Status, bool Joined, int Progress, int Level);
public sealed record BadgeView(Guid Id, string Title, string Text, string Icon, string Color, int Level, int Levels, DateTimeOffset AchievedAt);
public sealed record GlobalView(IReadOnlyList<GlobalChallengeView> Challenges, IReadOnlyList<BadgeView> Badges);

public sealed partial class CommunityService
{
    public async Task<CommunityResult<GlobalView>> GlobalAsync(Guid userId, CancellationToken ct)
    {
        if (await GateAsync(userId, ct) is { } error) return CommunityResult<GlobalView>.Fail(error);
        var today = await TodayAsync(userId, ct);
        var entries = await db.CommunityGlobalEntries.Where(e => e.UserId == userId).ToListAsync(ct);
        var mine = entries.Select(e => e.ChallengeId).ToList();
        var challenges = (await db.CommunityGlobalChallenges.AsNoTracking().Where(c => c.EndsOn >= today || mine.Contains(c.Id)).ToListAsync(ct))
            .ToDictionary(c => c.Id);
        var progress = await SettleGlobalAsync(userId, today, entries, challenges, ct);
        var english = language.Current != AppLanguage.Es;

        var open = challenges.Values.Where(c => c.EndsOn >= today).OrderBy(c => c.StartsOn > today).ThenBy(c => c.EndsOn).ThenBy(c => c.CreatedAt)
            .Select(c =>
            {
                var entry = entries.FirstOrDefault(e => e.ChallengeId == c.Id);
                return new GlobalChallengeView(c.Id, english ? c.TitleEn : c.TitleEs, english ? c.TextEn : c.TextEs, c.Icon, c.Color, c.Metric,
                    c.MinPerWeek, c.StartsOn, c.EndsOn, GlobalChallengeRules.Targets(c), c.StartsOn > today ? "upcoming" : "active",
                    entry is not null, progress.GetValueOrDefault(c.Id), entry?.Level ?? 0);
            }).ToList();
        var badges = entries.Where(e => e.Level > 0 && challenges.ContainsKey(e.ChallengeId)).OrderByDescending(e => e.AchievedAt)
            .Select(e =>
            {
                var c = challenges[e.ChallengeId];
                return new BadgeView(c.Id, english ? c.TitleEn : c.TitleEs, english ? c.TextEn : c.TextEs, c.Icon, c.Color, e.Level,
                    GlobalChallengeRules.Targets(c).Length, e.AchievedAt ?? e.JoinedAt);
            }).ToList();
        return CommunityResult<GlobalView>.Ok(new(open, badges));
    }

    public async Task<CommunityResult<bool>> JoinGlobalAsync(Guid userId, Guid challengeId, CancellationToken ct)
    {
        if (await GateAsync(userId, ct) is { } error) return CommunityResult<bool>.Fail(error);
        var today = await TodayAsync(userId, ct);
        if (!await db.CommunityGlobalChallenges.AnyAsync(c => c.Id == challengeId && c.EndsOn >= today, ct))
            return CommunityResult<bool>.Fail(CommunityError.NotFound);
        if (await db.CommunityGlobalEntries.AnyAsync(e => e.ChallengeId == challengeId && e.UserId == userId, ct))
            return CommunityResult<bool>.Ok(true);
        db.CommunityGlobalEntries.Add(new CommunityGlobalEntry { Id = Guid.NewGuid(), ChallengeId = challengeId, UserId = userId, JoinedAt = clock.GetUtcNow() });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex)) { db.ChangeTracker.Clear(); }
        return CommunityResult<bool>.Ok(true);
    }

    /// <summary>Leaving a challenge. A badge already earned stays: there is nothing left to leave.</summary>
    public async Task<CommunityResult<bool>> LeaveGlobalAsync(Guid userId, Guid challengeId, CancellationToken ct)
    {
        if (await GateAsync(userId, ct) is { } error) return CommunityResult<bool>.Fail(error);
        await db.CommunityGlobalEntries.Where(e => e.ChallengeId == challengeId && e.UserId == userId && e.Level == 0).ExecuteDeleteAsync(ct);
        return CommunityResult<bool>.Ok(true);
    }

    /// <summary>
    /// Works out how far the person is in each challenge they joined and records the levels reached. Everything is counted from the workout
    /// and cardio logs of the period; entries registered long after the period ended do not count. Returns the progress per challenge.
    /// </summary>
    private async Task<Dictionary<Guid, int>> SettleGlobalAsync(Guid userId, DateOnly today, List<CommunityGlobalEntry> entries,
        Dictionary<Guid, CommunityGlobalChallenge> challenges, CancellationToken ct)
    {
        var progress = new Dictionary<Guid, int>();
        var live = entries.Where(e => challenges.TryGetValue(e.ChallengeId, out var c) && c.StartsOn <= today
            && (c.EndsOn >= today || e.Level < GlobalChallengeRules.Targets(c).Length)).ToList();
        if (live.Count == 0) return progress;
        var from = live.Min(e => challenges[e.ChallengeId].StartsOn);
        var now = clock.GetUtcNow();
        var workouts = (await db.WorkoutLogs.AsNoTracking()
                .Where(l => l.UserId == userId && l.PerformedOn >= from && l.PerformedOn <= today && l.Outcome != WorkoutOutcome.NotCompleted
                    && db.WorkoutSetLogs.Any(s => s.WorkoutLogId == l.Id && s.Completed))
                .Select(l => new { l.PerformedOn, l.PerformedAt, l.LoggedAt }).ToListAsync(ct))
            .Where(l => l.PerformedAt <= now).ToList();
        var cardio = await db.CardioActivities.AsNoTracking().Where(a => a.UserId == userId && a.Date >= from && a.Date <= today)
            .Select(a => new { a.Date, a.Minutes, a.DistanceMeters, a.CreatedAt }).ToListAsync(ct);
        var changed = false;
        foreach (var entry in live)
        {
            var c = challenges[entry.ChallengeId];
            // Offline logs arrive late; a few days are allowed, as for the group challenges.
            var latest = c.EndsOn.AddDays(CommunityRules.CloseAfterDays);
            bool InTime(DateTimeOffset registered) => DateOnly.FromDateTime(registered.UtcDateTime) <= latest;
            var value = GlobalChallengeRules.Progress(c.Metric, c.MinPerWeek,
                workouts.Where(w => w.PerformedOn >= c.StartsOn && w.PerformedOn <= c.EndsOn && InTime(w.LoggedAt)).Select(w => w.PerformedOn).ToList(),
                cardio.Where(a => a.Date >= c.StartsOn && a.Date <= c.EndsOn && InTime(a.CreatedAt))
                    .Select(a => new GlobalChallengeRules.Cardio(a.Date, a.Minutes, a.DistanceMeters ?? 0)).ToList());
            progress[c.Id] = value;
            var level = GlobalChallengeRules.LevelOf(value, GlobalChallengeRules.Targets(c));
            if (level <= entry.Level) continue;
            (entry.Level, entry.AchievedAt, changed) = (level, now, true);
        }
        if (changed) await db.SaveChangesAsync(ct);
        return progress;
    }
}

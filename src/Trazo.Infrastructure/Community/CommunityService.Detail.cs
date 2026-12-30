using Microsoft.EntityFrameworkCore;
using Trazo.Application.Localization;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Planning;

namespace Trazo.Infrastructure.Community;

/// <summary>The muscles and exercises of the workouts of members who chose to show them (docs/community.md).</summary>
public sealed partial class CommunityService
{
    /// <summary>
    /// Fills in the workout cards of a page that is already filtered for this viewer (sharing on, not blocked, still a member). Like the rest of
    /// the activity nothing is stored: turning the permission off removes the detail from every card at once. A day with several workouts is one card.
    /// </summary>
    private async Task<List<ActivityView>> WithDetailAsync(Snapshot snapshot, List<ActivityView> items, CancellationToken ct)
    {
        var members = snapshot.Members.Where(m => m.SharingSince != null && m.SharingDetailSince != null).ToDictionary(m => m.Id);
        var wanted = items.Where(i => i.Type == "workout" && i.MemberId is { } id && members.ContainsKey(id)).ToList();
        if (wanted.Count == 0) return items;

        var userIds = wanted.Select(i => members[i.MemberId!.Value].UserId).Distinct().ToList();
        var dates = wanted.Select(i => i.Date).Distinct().ToList();
        var now = clock.GetUtcNow();
        var logs = await db.WorkoutLogs.AsNoTracking()
            .Where(l => userIds.Contains(l.UserId) && dates.Contains(l.PerformedOn) && l.PerformedAt <= now && l.Outcome != WorkoutOutcome.NotCompleted)
            .Select(l => new { l.Id, l.UserId, l.PerformedOn, l.PerformedAt }).ToListAsync(ct);
        var logIds = logs.Select(l => l.Id).ToList();
        var sets = (await db.WorkoutSetLogs.AsNoTracking().Where(s => logIds.Contains(s.WorkoutLogId) && s.Completed)
            .Select(s => new { s.WorkoutLogId, s.ExerciseId }).ToListAsync(ct)).ToLookup(s => s.WorkoutLogId, s => s.ExerciseId);
        var exerciseIds = sets.SelectMany(g => g).Distinct().ToList();
        var catalog = (await db.ExerciseCatalog.AsNoTracking().Where(e => exerciseIds.Contains(e.Id))
            .Select(e => new { e.Id, e.NameEs, e.NameEn, e.PrimaryMuscles, e.EffectiveSecondaryMuscles }).ToListAsync(ct))
            .ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);

        var lang = language.Current;
        var translated = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (lang is not (AppLanguage.Es or AppLanguage.En))
        {
            var code = lang.Code();
            foreach (var t in await db.ExerciseCatalogTranslations.AsNoTracking()
                .Where(t => exerciseIds.Contains(t.ExerciseId) && t.LanguageCode == code && t.Status == "published" && t.Name != null)
                .Select(t => new { t.ExerciseId, t.Name }).ToListAsync(ct))
                translated[t.ExerciseId] = t.Name!;
        }
        string NameOf(string id) => lang == AppLanguage.Es ? catalog[id].NameEs
            : translated.TryGetValue(id, out var name) ? name
            : string.IsNullOrWhiteSpace(catalog[id].NameEn) ? catalog[id].NameEs : catalog[id].NameEn;

        WorkoutDetail? DetailOf(ActivityView item)
        {
            var member = members[item.MemberId!.Value];
            var since = member.SharingDetailSince > member.SharingSince ? member.SharingDetailSince!.Value : member.SharingSince!.Value;
            // An exercise the catalog no longer has is left out: there is nothing safe to call it.
            var done = logs.Where(l => l.UserId == member.UserId && l.PerformedOn == item.Date && l.PerformedAt >= since)
                .OrderBy(l => l.PerformedAt).SelectMany(l => sets[l.Id]).Where(catalog.ContainsKey).ToList();
            if (done.Count == 0) return null;
            var exercises = done.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            // The muscles with more completed sets first.
            var primary = done.SelectMany(id => catalog[id].PrimaryMuscles).GroupBy(m => m)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToList();
            var secondary = done.SelectMany(id => catalog[id].EffectiveSecondaryMuscles).Distinct()
                .Except(primary).Order(StringComparer.Ordinal).ToList();
            return new WorkoutDetail(primary, secondary, exercises.Select(NameOf).ToList());
        }

        var ids = wanted.Select(i => (i.GroupId, i.Id)).ToHashSet();
        return items.Select(i => ids.Contains((i.GroupId, i.Id)) ? i with { Workout = DetailOf(i) } : i).ToList();
    }
}

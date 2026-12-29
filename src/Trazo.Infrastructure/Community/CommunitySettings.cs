using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Settings;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Community;

public interface ICommunitySettings
{
    Task<CommunityConfig> GetAsync(CancellationToken ct);
    /// <returns>False when a limit is out of range; nothing is saved then.</returns>
    Task<bool> SaveAsync(CommunityConfig config, CancellationToken ct);
}

/// <summary>The switch and the limits, in the settings table. Off until an administrator turns it on.</summary>
public sealed class CommunitySettings(TrazoDbContext db, TimeProvider clock) : ICommunitySettings
{
    public const string EnabledKey = "Community:Enabled";
    public const string MaxMembersKey = "Community:MaxMembers";
    public const string MaxGroupsKey = "Community:MaxGroups";
    private CommunityConfig? _cached;

    public async Task<CommunityConfig> GetAsync(CancellationToken ct)
    {
        if (_cached is not null) return _cached;
        var rows = await db.AppSettings.AsNoTracking().Where(s => s.Key == EnabledKey || s.Key == MaxMembersKey || s.Key == MaxGroupsKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        int Number(string key, int fallback, int min, int max) =>
            int.TryParse(rows.GetValueOrDefault(key), NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max ? v : fallback;
        var d = CommunityConfig.Default;
        return _cached = new CommunityConfig(
            bool.TryParse(rows.GetValueOrDefault(EnabledKey), out var on) ? on : d.Enabled,
            Number(MaxMembersKey, d.MaxMembers, 2, 20), Number(MaxGroupsKey, d.MaxGroups, 1, 10));
    }

    public async Task<bool> SaveAsync(CommunityConfig config, CancellationToken ct)
    {
        if (config.MaxMembers is < 2 or > 20 || config.MaxGroups is < 1 or > 10) return false;
        foreach (var (key, value) in new[]
                 {
                     (EnabledKey, config.Enabled ? "true" : "false"),
                     (MaxMembersKey, config.MaxMembers.ToString(CultureInfo.InvariantCulture)),
                     (MaxGroupsKey, config.MaxGroups.ToString(CultureInfo.InvariantCulture))
                 })
        {
            var row = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
            if (row is null) db.AppSettings.Add(new AppSetting { Key = key, Value = value, UpdatedAt = clock.GetUtcNow() });
            else (row.Value, row.UpdatedAt) = (value, clock.GetUtcNow());
        }
        await db.SaveChangesAsync(ct);
        _cached = config;
        return true;
    }
}

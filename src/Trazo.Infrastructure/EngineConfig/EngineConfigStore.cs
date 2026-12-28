using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>Sealed content by version. It never changes, so it is read once and kept for the life of the process (register it as a singleton).</summary>
public sealed class EngineConfigCache
{
    internal ConcurrentDictionary<int, ContributionSetContent> Sets { get; } = new();
    internal ConcurrentDictionary<int, PriorityModelContent> Models { get; } = new();
    internal ConcurrentDictionary<int, SelectionRuleContent> Rules { get; } = new();
    /// <summary>The set a (model, rule) pair resolved to, once its content has been parsed and its hashes checked (the catalog is checked every time).</summary>
    internal ConcurrentDictionary<(int Model, int Rule), PriorityCandidateSet> ObjectiveSets { get; } = new();
}

/// <summary>Reads the stored engine configuration. Sealed content never changes, so it is read once per version and kept.</summary>
public sealed class EngineConfigStore(TrazoDbContext db, EngineConfigCache? cache = null)
{
    private readonly EngineConfigCache cache = cache ?? new();

    public async Task<IReadOnlyList<ActivationRecord>> LoadLogAsync(CancellationToken ct = default) =>
        // Ordered by position in the log (the log is small); the resolver orders by instant itself.
        (await db.EngineActivations.AsNoTracking().OrderBy(a => a.Id).ToListAsync(ct))
        .Select(a => new ActivationRecord(a.Id, a.ActivationId, a.ConfigId, a.Scope, a.ActivatedAt, a.Shadow)).ToList();

    public async Task<IReadOnlySet<int>> ConfigIdsAsync(CancellationToken ct = default) =>
        (await db.EngineConfigs.AsNoTracking().Select(c => c.ConfigId).ToListAsync(ct)).ToHashSet();

    /// <summary>Whether any configuration or sealed contribution set exists (false on an installation whose legacy configuration has not been captured yet).</summary>
    public async Task<bool> AnyConfigurationAsync(CancellationToken ct = default) =>
        await db.EngineConfigs.AsNoTracking().AnyAsync(ct) || await db.EngineContributionSets.AsNoTracking().AnyAsync(ct);

    public Task<EngineConfigRow?> GetConfigAsync(int configId, CancellationToken ct = default) =>
        db.EngineConfigs.AsNoTracking().SingleOrDefaultAsync(c => c.ConfigId == configId, ct);

    /// <summary>The content of a set, checked against its hash the first time it is read; a stored set that does not match is never used.</summary>
    public async Task<ContributionSetContent?> GetContributionSetAsync(int version, CancellationToken ct = default)
    {
        if (cache.Sets.TryGetValue(version, out var cached)) return cached;
        var row = await db.EngineContributionSets.AsNoTracking().SingleOrDefaultAsync(s => s.Version == version, ct);
        if (row is null) return null;
        if (EngineCanonical.Sha256Hex(row.ContentJson) != row.ContentHash)
            throw new InvalidDataException($"The stored contribution set {version} does not match its hash.");
        return cache.Sets.GetOrAdd(version, ContributionSetContent.Parse(row.ContentJson, out _));
    }

    public async Task<PriorityModelContent?> GetPriorityModelAsync(int version, CancellationToken ct = default)
    {
        if (cache.Models.TryGetValue(version, out var cached)) return cached;
        var row = await db.EnginePriorityModels.AsNoTracking().SingleOrDefaultAsync(s => s.Version == version, ct);
        if (row is null) return null;
        if (EngineCanonical.Sha256Hex(row.ContentJson) != row.ContentHash)
            throw new InvalidDataException($"The stored priority model {version} does not match its hash.");
        return cache.Models.GetOrAdd(version, PriorityModelContent.Parse(row.ContentJson));
    }

    /// <summary>The selection rule stored under a version, checked against its hash the first time it is read.</summary>
    public async Task<SelectionRuleContent?> GetSelectionRuleAsync(int version, CancellationToken ct = default)
    {
        if (cache.Rules.TryGetValue(version, out var cached)) return cached;
        var row = await db.EngineSelectionRules.AsNoTracking().SingleOrDefaultAsync(s => s.Version == version, ct);
        if (row is null) return null;
        if (EngineCanonical.Sha256Hex(row.ContentJson) != row.ContentHash)
            throw new InvalidDataException($"The stored selection rule {version} does not match its hash.");
        return cache.Rules.GetOrAdd(version, SelectionRuleContent.Parse(row.ContentJson));
    }

    /// <summary>The id, movement pattern and active flag of every row of the catalog table as it is now: what a candidate's catalog identity is computed from.</summary>
    public async Task<IReadOnlyDictionary<string, CatalogEntry>> CatalogEntriesAsync(CancellationToken ct = default) =>
        (await db.ExerciseCatalog.AsNoTracking().Select(e => new { e.Id, e.MovementPattern, e.IsActive, e.SeedVersion, e.PrimaryMuscles }).ToListAsync(ct))
        .ToDictionary(e => e.Id, e => new CatalogEntry(e.MovementPattern, e.IsActive, e.SeedVersion, e.PrimaryMuscles), StringComparer.Ordinal);

    internal EngineConfigCache Cache => cache;
}

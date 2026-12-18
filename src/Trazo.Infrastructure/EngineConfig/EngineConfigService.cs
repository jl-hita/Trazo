using Microsoft.Extensions.Logging;
using Trazo.Application.EngineConfig;
using Trazo.Training;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>The configuration found, with how it was found.</summary>
public sealed record ResolvedEngineConfig(EngineConfigManifest? Manifest, ConfigResolution Resolution);

/// <summary>Resolves which engine configuration applies, now or to a stored record. It only reads; nothing here activates anything.</summary>
public sealed class EngineConfigService(EngineConfigStore store, TimeProvider clock, ILogger<EngineConfigService> logger)
{
    /// <summary>The configuration for a generation now. With an empty or unusable log it is the legacy one, and says so.</summary>
    public async Task<ResolvedEngineConfig> CurrentAsync(string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        var known = await store.ConfigIdsAsync(ct);
        var resolution = EngineConfigResolver.At(await store.LoadLogAsync(ct), scope, clock.GetUtcNow(), known);
        if (resolution.Source == ConfigSource.LegacyFallback)
            logger.LogWarning("The engine configuration log has no usable line: the legacy configuration {ConfigId} is used.", resolution.ConfigId);
        return await WithManifestAsync(resolution, ct);
    }

    /// <summary>The configuration of a record: its own id if it has one, else its date, else none (never another configuration).</summary>
    public async Task<ResolvedEngineConfig> ForRecordAsync(
        int? storedConfigId, DateTimeOffset? recordDate, string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        var known = await store.ConfigIdsAsync(ct);
        var resolution = EngineConfigResolver.ForRecord(storedConfigId, recordDate, await store.LoadLogAsync(ct), scope, known);
        if (!resolution.Reconstructible)
            logger.LogWarning("The engine configuration of a record cannot be reconstructed (stored id {ConfigId}).", storedConfigId);
        return await WithManifestAsync(resolution, ct);
    }

    /// <summary>
    /// The providers of the configuration in force now. The legacy set and model are read from the catalog columns (parity with engine 0.42.0);
    /// any other one is read only from its sealed content. If the configuration cannot be read at all, the engine goes on with the legacy one and
    /// the error is logged: no request is lost because the log is unreadable (and in this stage the legacy one is the only one that exists).
    /// </summary>
    public async Task<EngineContext> CurrentContextAsync(string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        try { return await ContextAsync(await CurrentAsync(scope, ct), ct); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The engine configuration in force could not be read; the legacy configuration is used.");
            return EngineContext.Legacy;
        }
    }

    /// <summary>The configuration in force, as the trace of a block records it; null when it cannot be resolved (the block is then traced without it).</summary>
    public async Task<EngineConfigStamp?> CurrentStampAsync(string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        try
        {
            var current = await CurrentAsync(scope, ct);
            return current.Manifest is { } m && current.Resolution.ConfigId is not null
                ? new EngineConfigStamp(m.ConfigId, m.ContributionSet, m.PriorityModel, m.SelectionRule, m.Hash(), current.Resolution.Source.ToString())
                : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The engine configuration could not be resolved for the trace of a block.");
            return null;
        }
    }

    public async Task<EngineContext> ContextAsync(ResolvedEngineConfig config, CancellationToken ct = default)
    {
        var manifest = config.Manifest ?? throw new InvalidOperationException("There is no engine configuration to apply: it cannot be reconstructed.");
        IMuscleContributionProvider contributions = manifest.ContributionSet == 1
            ? LegacyContributionProvider.Instance
            : new SealedContributionProvider(await store.GetContributionSetAsync(manifest.ContributionSet, ct)
                ?? throw new InvalidOperationException($"Contribution set {manifest.ContributionSet} does not exist."));
        IExercisePriorityProvider priorities = manifest.PriorityModel == 0
            ? LegacyContributionProvider.Instance
            : new SealedPriorityProvider(await store.GetPriorityModelAsync(manifest.PriorityModel, ct)
                ?? throw new InvalidOperationException($"Priority model {manifest.PriorityModel} does not exist."));
        return new EngineContext(contributions, priorities);
    }

    private async Task<ResolvedEngineConfig> WithManifestAsync(ConfigResolution resolution, CancellationToken ct)
    {
        if (resolution.ConfigId is not { } id) return new(null, resolution);
        var row = await store.GetConfigAsync(id, ct);
        var manifest = row is null
            ? (id == EngineConfigManifest.LegacyConfigId ? EngineConfigManifest.Legacy(TrainingProgramGenerator.EngineVersion) : null)
            : new EngineConfigManifest(row.ConfigId, row.SchemaVersion, row.ContributionSet, row.PriorityModel, row.SelectionRule, row.EngineMin, row.ParentConfigId, row.ChangeKind);
        return new(manifest, manifest is null ? new(null, ConfigSource.NotReconstructible) : resolution);
    }
}

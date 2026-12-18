using Microsoft.Extensions.Logging;
using Trazo.Application.EngineConfig;
using Trazo.Training;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>The configuration found, with how it was found.</summary>
public sealed record ResolvedEngineConfig(EngineConfigManifest? Manifest, ConfigResolution Resolution);

/// <summary>Resolves which engine configuration applies, now or to a stored record. It only reads; nothing here activates anything.</summary>
public sealed class EngineConfigService(EngineConfigStore store, TimeProvider clock, ILogger<EngineConfigService> logger) : IEngineFieldGuard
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
    /// The providers of the configuration in force now, from its sealed content. If it cannot be read (it has not been sealed yet, or the
    /// store fails) the engine goes on with the live catalog columns, as it did before the configuration existed, and the error is logged.
    /// </summary>
    public async Task<EngineContext> CurrentContextAsync(string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        try
        {
            var context = await TryContextAsync(await CurrentAsync(scope, ct), ct);
            if (context is not null) return context;
            // Nothing sealed yet (before the first capture, for instance a new installation that has not been seeded): the live catalog columns
            // are what the engine used before the configuration existed. Logged each time (docs/engine-configuration.md, "Where the live columns are still read").
            logger.LogWarning("The engine configuration in force has not been sealed yet; the live catalog columns are used.");
            return EngineContext.Live;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The engine configuration in force could not be read; the live catalog columns are used.");
            return EngineContext.Live;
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

    /// <summary>
    /// The providers of a configuration, from its sealed content only: the catalog columns are not read for an exercise the configuration knows.
    /// Throws when the sealed content is not there (for instance before the first capture); callers decide what to do then.
    /// </summary>
    public async Task<EngineContext> ContextAsync(ResolvedEngineConfig config, CancellationToken ct = default) =>
        await TryContextAsync(config, ct) ?? throw new InvalidOperationException("The engine configuration has not been sealed yet.");

    private async Task<EngineContext?> TryContextAsync(ResolvedEngineConfig config, CancellationToken ct)
    {
        var manifest = config.Manifest ?? throw new InvalidOperationException("There is no engine configuration to apply: it cannot be reconstructed.");
        var set = await store.GetContributionSetAsync(manifest.ContributionSet, ct);
        var model = await store.GetPriorityModelAsync(manifest.PriorityModel, ct);
        return set is null || model is null ? null : new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(model));
    }

    /// <summary>
    /// The exercises whose coefficients, priority and lift specificity are the configuration's (the three catalog columns are a cache of
    /// them and are not to be changed). <c>null</c> when it cannot be known: every existing row is then protected.
    /// </summary>
    public async Task<IReadOnlySet<string>?> ProtectedExerciseIdsAsync(CancellationToken ct = default)
    {
        try
        {
            var current = await CurrentAsync(ct: ct);
            if (current.Manifest is not { } manifest) return null;
            var set = await store.GetContributionSetAsync(manifest.ContributionSet, ct);
            var model = await store.GetPriorityModelAsync(manifest.PriorityModel, ct);
            if (set is null || model is null) return null;
            return set.Exercises.Keys.Where(model.LegacyPriority.ContainsKey).ToHashSet(StringComparer.Ordinal);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The exercises sealed in the engine configuration could not be read; every existing row is protected.");
            return null;
        }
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

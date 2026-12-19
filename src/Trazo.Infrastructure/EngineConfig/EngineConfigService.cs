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
    /// The configuration in force now, resolved ONCE: its context (the sealed providers) and its stamp (what the trace records) are built from the same
    /// manifest and the same stored content. Whatever cannot be resolved or applied is an <see cref="EngineConfigurationUnavailableException"/> that says
    /// which of four things failed; no other configuration, and not the catalog columns, is ever put in its place.
    /// </summary>
    public async Task<EngineSnapshot> SnapshotAsync(string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        try { return await ResolveSnapshotAsync(scope, ct); }
        catch (OperationCanceledException) { throw; }
        catch (EngineConfigurationUnavailableException failure)
        {
            logger.LogError(failure, "The engine configuration in force cannot be applied: {Failure}.", failure.Failure);
            throw;
        }
        catch (InvalidDataException exception)
        {
            var failure = new EngineConfigurationUnavailableException(EngineConfigFailure.Corrupt, exception.Message, null, exception);
            logger.LogError(failure, "The engine configuration in force cannot be applied: {Failure}.", failure.Failure);
            throw failure;
        }
        catch (Exception exception)
        {
            var failure = new EngineConfigurationUnavailableException(EngineConfigFailure.Technical, exception.Message, null, exception);
            logger.LogError(failure, "The engine configuration in force cannot be applied: {Failure}.", failure.Failure);
            throw failure;
        }
    }

    private async Task<EngineSnapshot> ResolveSnapshotAsync(string scope, CancellationToken ct)
    {
        var log = await store.LoadLogAsync(ct);
        var known = await store.ConfigIdsAsync(ct);
        var now = clock.GetUtcNow();

        // The line in force, even if its configuration does not exist: filtering such a line out (as a record's history does) would silently
        // answer with an older configuration, or the legacy one, for something that is broken.
        var line = EngineConfigResolver.At(log, scope, now);
        if (line.Source == ConfigSource.Activation && line.ConfigId is { } active && !known.Contains(active))
            throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, "the activation log points at a configuration that does not exist.", active);
        var resolution = EngineConfigResolver.At(log, scope, now, known);
        if (resolution.Source == ConfigSource.LegacyFallback)
            logger.LogWarning("The engine configuration log has no usable line: the legacy configuration {ConfigId} is used.", resolution.ConfigId);

        var id = resolution.ConfigId ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, "no configuration could be resolved.");
        var row = await store.GetConfigAsync(id, ct);
        EngineConfigManifest manifest;
        if (row is null)
        {
            // Only the legacy configuration before anything was published has no row; its sealed content is checked below.
            if (id != EngineConfigManifest.LegacyConfigId)
                throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, "the configuration has no manifest.", id);
            manifest = EngineConfigManifest.Legacy(TrainingProgramGenerator.EngineVersion);
        }
        else
        {
            manifest = new EngineConfigManifest(row.ConfigId, row.SchemaVersion, row.ContributionSet, row.PriorityModel, row.SelectionRule, row.EngineMin, row.ParentConfigId, row.ChangeKind);
            if (row.SchemaVersion != EngineConfigManifest.CurrentSchemaVersion)
                throw new EngineConfigurationUnavailableException(EngineConfigFailure.Incompatible, $"schema version {row.SchemaVersion} is not supported (this build reads {EngineConfigManifest.CurrentSchemaVersion}).", id);
            if (Version.TryParse(row.EngineMin, out var minimum) && Version.TryParse(TrainingProgramGenerator.EngineVersion, out var engine) && minimum > engine)
                throw new EngineConfigurationUnavailableException(EngineConfigFailure.Incompatible, $"it needs engine {row.EngineMin} and this is {TrainingProgramGenerator.EngineVersion}.", id);
            // After the compatibility checks: a manifest of another schema cannot be hashed with this build's rules, so its hash says nothing.
            if (!string.Equals(row.ConfigHash, manifest.Hash(), StringComparison.Ordinal))
                throw new EngineConfigurationUnavailableException(EngineConfigFailure.Corrupt, "the manifest does not match its hash.", id);
        }

        var set = await store.GetContributionSetAsync(manifest.ContributionSet, ct)
            ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, $"contribution set {manifest.ContributionSet} has not been sealed.", id);
        var model = await store.GetPriorityModelAsync(manifest.PriorityModel, ct)
            ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, $"priority model {manifest.PriorityModel} has not been sealed.", id);
        return new EngineSnapshot(
            new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(model)),
            new EngineConfigStamp(manifest.ConfigId, manifest.ContributionSet, manifest.PriorityModel, manifest.SelectionRule, manifest.Hash(), resolution.Source.ToString()),
            resolution);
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

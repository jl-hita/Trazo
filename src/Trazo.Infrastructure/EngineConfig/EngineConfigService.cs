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
    public async Task<EngineSnapshot> SnapshotAsync(string scope = EngineConfigResolver.Global, CancellationToken ct = default) =>
        await GuardedAsync(() => ResolveSnapshotAsync(scope, ct), "in force");

    /// <summary>
    /// F5.3: the configuration in force (A) and a published configuration named by the caller (B), resolved together for a comparison in shadow
    /// mode. A is what <see cref="SnapshotAsync"/> answers; B is built by the same code from the id given, which may be A's own (then the two
    /// contexts are the same). A candidate that does not exist, is incompatible, does not match its hash or has unsealed sets is an
    /// <see cref="EngineConfigurationUnavailableException"/>: it is never answered with A, with the legacy configuration or with the catalog
    /// columns. It reads only; it writes nothing, activates nothing and takes no lock.
    /// </summary>
    public async Task<ShadowSnapshotPair> ShadowSnapshotsAsync(int candidateConfigId, string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        var active = await GuardedAsync(() => ResolveSnapshotAsync(scope, ct), "in force");
        // An id with no manifest is Missing inside the build; there is no earlier "is it known" read that could disagree with it.
        var candidate = await GuardedAsync(() => BuildSnapshotAsync(new ConfigResolution(candidateConfigId, ConfigSource.Shadow), ct), "chosen as the shadow candidate");
        return new ShadowSnapshotPair(active, candidate);
    }

    private async Task<EngineSnapshot> GuardedAsync(Func<Task<EngineSnapshot>> resolve, string which)
    {
        try { return await resolve(); }
        catch (OperationCanceledException) { throw; }
        catch (EngineConfigurationUnavailableException failure)
        {
            logger.LogError(failure, "The engine configuration {Which} cannot be applied: {Failure}.", which, failure.Failure);
            throw;
        }
        catch (InvalidDataException exception)
        {
            var failure = new EngineConfigurationUnavailableException(EngineConfigFailure.Corrupt, exception.Message, null, exception);
            logger.LogError(failure, "The engine configuration {Which} cannot be applied: {Failure}.", which, failure.Failure);
            throw failure;
        }
        catch (Exception exception)
        {
            var failure = new EngineConfigurationUnavailableException(EngineConfigFailure.Technical, exception.Message, null, exception);
            logger.LogError(failure, "The engine configuration {Which} cannot be applied: {Failure}.", which, failure.Failure);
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

        return await BuildSnapshotAsync(resolution, ct);
    }

    /// <summary>
    /// The manifest of a published configuration, checked: it exists (only the legacy one may have no row, before anything was published), its schema is one this build reads,
    /// the engine it needs is not newer than this one and it matches its own hash. Shared by every way of resolving a configuration, so none of them can accept a manifest
    /// another would refuse.
    /// </summary>
    private async Task<EngineConfigManifest> ReadManifestAsync(int id, CancellationToken ct)
    {

        var row = await store.GetConfigAsync(id, ct);
        EngineConfigManifest manifest;
        if (row is null)
        {
            // Only the legacy configuration before anything was published has no row; its sealed content is checked below.
            if (id != EngineConfigManifest.LegacyConfigId)
                throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, "the configuration has no manifest.", id);
            manifest = EngineConfigManifest.Legacy(EngineConfigManifest.LegacyEngineVersion);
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
        return manifest;
    }

    /// <summary>
    /// Everything that turns a resolved configuration id into a snapshot: its manifest, the compatibility and hash checks and the sealed content of
    /// its two sets. The configuration in force and a shadow candidate go through exactly this code, so that two snapshots of the same configuration
    /// cannot differ in how they were built.
    /// </summary>
    private async Task<EngineSnapshot> BuildSnapshotAsync(ConfigResolution resolution, CancellationToken ct)
    {
        var id = resolution.ConfigId ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, "no configuration could be resolved.");
        var manifest = await ReadManifestAsync(id, ct);

        var set = await store.GetContributionSetAsync(manifest.ContributionSet, ct)
            ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, $"contribution set {manifest.ContributionSet} has not been sealed.", id);
        var model = await store.GetPriorityModelAsync(manifest.PriorityModel, ct)
            ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, $"priority model {manifest.PriorityModel} has not been sealed.", id);
        var objective = await ResolveObjectiveAsync(manifest, set, model, ct);
        return new EngineSnapshot(
            new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(model), objective),
            new EngineConfigStamp(manifest.ConfigId, manifest.ContributionSet, manifest.PriorityModel, manifest.SelectionRule, manifest.Hash(), resolution.Source.ToString()),
            resolution);
    }

    /// <summary>
    /// F9.2: the selection rule of the configuration. Rule 0 is the code of the engine: nothing to steer, and no read at all, so a legacy configuration resolves
    /// exactly as it did. Any other rule must be one this engine knows, must match the section of its priority model, and the model must have been classified
    /// against THIS contribution set and THIS catalog; whatever does not is an <see cref="EngineConfigurationUnavailableException"/>, never the legacy rule.
    /// </summary>
    private async Task<ObjectiveSelection?> ResolveObjectiveAsync(EngineConfigManifest manifest, ContributionSetContent set, PriorityModelContent model, CancellationToken ct)
    {
        var id = manifest.ConfigId;
        if (manifest.SelectionRule == 0)
        {
            if (model.Objective is not null)
                throw new EngineConfigurationUnavailableException(EngineConfigFailure.Incompatible, "the priority model carries objective priorities and the rule is the legacy one.", id);
            return null;
        }
        var rule = await store.GetSelectionRuleAsync(manifest.SelectionRule, ct)
            ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, $"selection rule {manifest.SelectionRule} has not been published.", id);
        if (!ObjectiveCandidateBuilder.KnownRules.Contains(rule.Rule, StringComparer.Ordinal) || rule.Rule == SelectionRuleContent.LegacyName)
            throw new EngineConfigurationUnavailableException(EngineConfigFailure.Incompatible, $"the selection rule '{rule.Rule}' is not one this engine can apply.", id);
        if (Version.TryParse(rule.EngineVersion, out var ruleEngine) && Version.TryParse(TrainingProgramGenerator.EngineVersion, out var engine) && ruleEngine > engine)
            throw new EngineConfigurationUnavailableException(EngineConfigFailure.Incompatible, $"the rule was written for engine {rule.EngineVersion} and this is {TrainingProgramGenerator.EngineVersion}.", id);
        var catalog = await store.CatalogEntriesAsync(ct);
        var issues = EngineConfigValidator.ObjectivePriorities(model, set, catalog, rule);
        if (issues.Count > 0)
            throw new EngineConfigurationUnavailableException(EngineConfigFailure.Incompatible, "the objective priorities do not hold: " + string.Join("; ", issues.Take(5).Select(i => $"{i.Code} {i.Message}")) + (issues.Count > 5 ? $" (+{issues.Count - 5})" : ""), id);
        var section = model.Objective!;
        return new ObjectiveSelection(store.Cache.ObjectiveSets.GetOrAdd((manifest.PriorityModel, manifest.SelectionRule), _ => section.ParseCells()), section.RuleVersion, section.SetHash, section.CatalogHash);
    }

    /// <summary>
    /// The exercises whose coefficients, priority and lift specificity are the configuration's (the three catalog columns are a cache of
    /// them and are not to be changed). <c>null</c> when it cannot be known: every existing row is then protected.
    /// </summary>
    public async Task<ExerciseCoverage?> CoverageAsync(CancellationToken ct = default)
    {
        // A new installation has no sealed content until the legacy configuration is captured after the first seed: nothing can be uncovered yet.
        if (!await store.AnyConfigurationAsync(ct)) return new ExerciseCoverage(true, new HashSet<string>());
        var covered = await ProtectedExerciseIdsAsync(ct);
        return covered is null ? null : new ExerciseCoverage(false, covered);
    }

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

    /// <summary>
    /// F9.3: resolves a published configuration by id through exactly the code that resolves the one in force (manifest, compatibility, every hash, both sealed sets,
    /// the selection rule and the catalog identity). It reads only. A configuration that cannot be resolved is an <see cref="EngineConfigurationUnavailableException"/>.
    /// </summary>
    public async Task<EngineSnapshot> VerifyConfigurationAsync(int configId, CancellationToken ct = default) =>
        await GuardedAsync(() => BuildSnapshotAsync(new ConfigResolution(configId, ConfigSource.Shadow), ct), $"under verification ({configId})");

    /// <summary>
    /// F10: the muscle contributions that applied to a RECORD (a block, a workout), for reading history. The configuration is the one stamped on the record; with no stamp, the one
    /// the activation log had in force at the record's date; with neither, or with a stamp that names no configuration, the answer is <c>null</c> ("it cannot be known"), never
    /// the configuration in force now and never the catalog columns. Only what a statistic needs is read (the manifest, checked, and its sealed contribution set): a later
    /// change of the catalog or of the priorities cannot make an old statistic unreadable, and a later contribution set cannot change it.
    /// A configuration that exists but cannot be applied (incompatible, corrupt, set not sealed) is an <see cref="EngineConfigurationUnavailableException"/>.
    /// </summary>
    public async Task<IMuscleContributionProvider?> ContributionsForRecordAsync(
        int? storedConfigId, DateTimeOffset? recordDate, string scope = EngineConfigResolver.Global, CancellationToken ct = default)
    {
        var known = await store.ConfigIdsAsync(ct);
        var resolution = EngineConfigResolver.ForRecord(storedConfigId, recordDate, await store.LoadLogAsync(ct), scope, known);
        if (resolution.ConfigId is not { } id) return null;
        try
        {
            var manifest = await ReadManifestAsync(id, ct);
            var set = await store.GetContributionSetAsync(manifest.ContributionSet, ct)
                ?? throw new EngineConfigurationUnavailableException(EngineConfigFailure.Missing, $"contribution set {manifest.ContributionSet} has not been sealed.", id);
            return new SealedContributionProvider(set);
        }
        catch (OperationCanceledException) { throw; }
        catch (EngineConfigurationUnavailableException failure)
        {
            logger.LogError(failure, "The contributions of a record cannot be read: {Failure}.", failure.Failure);
            throw;
        }
        catch (InvalidDataException exception)
        {
            throw new EngineConfigurationUnavailableException(EngineConfigFailure.Corrupt, exception.Message, id, exception);
        }
    }

    private async Task<ResolvedEngineConfig> WithManifestAsync(ConfigResolution resolution, CancellationToken ct)
    {
        if (resolution.ConfigId is not { } id) return new(null, resolution);
        var row = await store.GetConfigAsync(id, ct);
        var manifest = row is null
            ? (id == EngineConfigManifest.LegacyConfigId ? EngineConfigManifest.Legacy(EngineConfigManifest.LegacyEngineVersion) : null)
            : new EngineConfigManifest(row.ConfigId, row.SchemaVersion, row.ContributionSet, row.PriorityModel, row.SelectionRule, row.EngineMin, row.ParentConfigId, row.ChangeKind);
        return new(manifest, manifest is null ? new(null, ConfigSource.NotReconstructible) : resolution);
    }
}

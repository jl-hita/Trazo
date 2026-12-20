namespace Trazo.Application.EngineConfig;

/// <summary>Why the engine configuration in force could not be applied. None of them is ever answered with another configuration.</summary>
public enum EngineConfigFailure
{
    /// <summary>The log points at a configuration that does not exist, or its sealed content has not been published.</summary>
    Missing,
    /// <summary>Stored content that does not match its hash.</summary>
    Corrupt,
    /// <summary>A schema version or a minimum engine version this build does not support.</summary>
    Incompatible,
    /// <summary>The store could not be read or interpreted (database, serialization).</summary>
    Technical
}

/// <summary>
/// The engine configuration could not be resolved or applied. It is not an expected condition: it reaches the error handler (a ticket and a
/// 500 with a trace id) and the log, so it is diagnosed instead of being hidden behind the legacy behaviour.
/// </summary>
public sealed class EngineConfigurationUnavailableException(EngineConfigFailure failure, string detail, int? configId = null, Exception? inner = null)
    : InvalidOperationException($"The engine configuration cannot be applied ({failure}{(configId is null ? "" : $", configuration {configId}")}): {detail}", inner)
{
    public EngineConfigFailure Failure { get; } = failure;
    public int? ConfigId { get; } = configId;
}

/// <summary>
/// One resolution of the engine configuration: what the calculation applies (<see cref="Context"/>) and what the trace records
/// (<see cref="Stamp"/>) come from the same manifest, read once, so they cannot name different configurations.
/// </summary>
public sealed record EngineSnapshot(EngineContext Context, EngineConfigStamp Stamp, ConfigResolution Resolution);

/// <summary>
/// The two configurations of a shadow comparison (F5.3), resolved together: <see cref="Active"/> is the one in force (what is applied) and
/// <see cref="Candidate"/> a published one that is only compared. They are ordinary snapshots; the candidate's stamp says
/// <see cref="ConfigSource.Shadow"/> as its source, so a trace can never take it for the configuration in force.
/// </summary>
public sealed record ShadowSnapshotPair(EngineSnapshot Active, EngineSnapshot Candidate)
{
    /// <summary>The candidate is the configuration in force itself (the comparison of a configuration with itself).</summary>
    public bool SameConfiguration => Active.Stamp.ConfigId == Candidate.Stamp.ConfigId && Active.Stamp.ManifestHash == Candidate.Stamp.ManifestHash;
}

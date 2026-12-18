namespace Trazo.Domain.Engine;

// Versioned engine configuration (see docs/engine-configuration.md). Every row of these five tables is written once and never
// changed or deleted: a correction is a new version, a reversal is a new activation. Publishing a row does not change what the engine
// does; only an activation does.

/// <summary>An immutable set of muscle contributions: for every exercise, the value (0, 0.5 or 1) of each muscle group.</summary>
public sealed class EngineContributionSet
{
    public int Version { get; set; }
    /// <summary>The canonical content (see <c>EngineCanonical</c>); stored in full, not only as a hash, because a hash does not say what was there.</summary>
    public required string ContentJson { get; set; }
    /// <summary>SHA-256 of <see cref="ContentJson"/>.</summary>
    public required string ContentHash { get; set; }
    public int? ParentVersion { get; set; }
    /// <summary>Where the values come from. "inherited" is the seed as it was when the versioning began.</summary>
    public required string Basis { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
    public string Note { get; set; } = "";
    /// <summary>Where the values were read from and how they were checked (see <c>CaptureProvenance</c>); outside the hash. Null for a set published without capture.</summary>
    public string? ProvenanceJson { get; set; }
}

/// <summary>An immutable priority model: the legacy <c>selectionPriority</c> of each exercise and its lift specificity.</summary>
public sealed class EnginePriorityModel
{
    public int Version { get; set; }
    public required string ContentJson { get; set; }
    public required string ContentHash { get; set; }
    public int? ParentVersion { get; set; }
    public required string Basis { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
    public string Note { get; set; } = "";
    /// <summary>As in <see cref="EngineContributionSet.ProvenanceJson"/>.</summary>
    public string? ProvenanceJson { get; set; }
}

/// <summary>An immutable record of the selection rule: its parameters. Rule 0 is the code of the engine itself.</summary>
public sealed class EngineSelectionRule
{
    public int Version { get; set; }
    public required string ContentJson { get; set; }
    public required string ContentHash { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
    public string Note { get; set; } = "";
}

/// <summary>The manifest: exactly one set, one model and one rule. Immutable.</summary>
public sealed class EngineConfigRow
{
    public int ConfigId { get; set; }
    public int SchemaVersion { get; set; }
    public int ContributionSet { get; set; }
    public int PriorityModel { get; set; }
    public int SelectionRule { get; set; }
    /// <summary>Lowest engine version that can interpret it.</summary>
    public required string EngineMin { get; set; }
    public int? ParentConfigId { get; set; }
    /// <summary>legacy | selection | priorities | coefficients: exactly one, so priorities and coefficients never change together.</summary>
    public required string ChangeKind { get; set; }
    public required string ConfigHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string AuthorRole { get; set; }
    public string Note { get; set; } = "";
}

/// <summary>
/// One line of the activation log. The log is append-only: a configuration stays in force until the next line of the same scope,
/// so there is no end date to edit. A shadow line records an evaluation and never takes effect.
/// </summary>
public sealed class EngineActivation
{
    /// <summary>Position in the log; the order of lines with the same instant.</summary>
    public long Id { get; set; }
    public required string ActivationId { get; set; }
    public int ConfigId { get; set; }
    public required string Scope { get; set; }
    public DateTimeOffset ActivatedAt { get; set; }
    public required string ActorRole { get; set; }
    public required string Reason { get; set; }
    public bool Shadow { get; set; }
}

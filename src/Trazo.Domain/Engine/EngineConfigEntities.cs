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

/// <summary>
/// One line of the governance audit of the engine: who asked for what, on which configuration, and how it ended. It is written for
/// every operation that publishes, activates or rolls back (executed, rehearsed with execute=false, or refused), and for every
/// validation a superadmin runs. The table is append-only in the application and, on PostgreSQL, in the database itself.
/// It never holds a password, a one-use code, a token or any proof: only the KIND of proof that was accepted.
/// </summary>
public sealed class EngineAuditEvent
{
    public long Id { get; set; }
    /// <summary>Public identifier of the event (what the panel shows and filters by).</summary>
    public required string EventId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>validate | validate_catalog_addition | publish | publish_catalog_addition | activate | rollback.</summary>
    public required string Operation { get; set; }
    /// <summary>The part of the engine the operation is about: configuration | contribution_set | priority_model | selection_rule | catalog.</summary>
    public required string Component { get; set; }
    /// <summary>
    /// Legacy: events written before the audit pseudonym existed carried the account id here. New events never do (it stays null), so an event
    /// cannot be tied to an account. See <see cref="AuditActorId"/>.
    /// </summary>
    public Guid? ActorUserId { get; set; }
    /// <summary>
    /// The actor as the audit knows them: a random identifier that is not derived from the account id and is not stored anywhere next to it once the account is
    /// deleted (<see cref="EngineAuditActor"/> is removed with the account). Null when the request could not be tied to an account.
    /// </summary>
    public string? AuditActorId { get; set; }
    public required string ActorRole { get; set; }
    /// <summary>password+totp | google+totp | none (the request was refused before a proof was accepted).</summary>
    public required string ProofKind { get; set; }
    /// <summary>The configuration the operation is about (the one published or activated); null when it does not name one.</summary>
    public int? ConfigId { get; set; }
    /// <summary>The configuration that was in force, or the parent the new one is built on.</summary>
    public int? PreviousConfigId { get; set; }
    /// <summary>The hashes involved as a small JSON object (manifest, parent set, parent model, the ones the operator reviewed); never content.</summary>
    public string HashesJson { get; set; } = "{}";
    /// <summary>executed | rehearsed | refused | validated | not_valid.</summary>
    public required string Outcome { get; set; }
    /// <summary>The first reason the operation was not accepted (a finding code or an authentication code); empty when it was.</summary>
    public string RejectionReason { get; set; } = "";
    /// <summary>Reference the operator typed (a decision id); a note, never a proof.</summary>
    public string Reference { get; set; } = "";
    /// <summary>Request correlation id, to find the same request in the application log.</summary>
    public required string CorrelationId { get; set; }
}

/// <summary>
/// The only link between an account and its audit pseudonym. It is NOT append-only on purpose: it is deleted with the account (the foreign key cascades, so even a
/// delete that bypasses the application removes it, and a row cannot be created for an account that no longer exists). Once it is gone, nothing in the database
/// says which person an <see cref="EngineAuditEvent.AuditActorId"/> was.
/// </summary>
public sealed class EngineAuditActor
{
    public Guid UserId { get; set; }
    /// <summary>"aa-" followed by 24 hexadecimal characters of random data.</summary>
    public required string AuditActorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

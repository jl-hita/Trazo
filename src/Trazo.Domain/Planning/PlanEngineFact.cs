namespace Trazo.Domain.Planning;

/// <summary>
/// What the selection engine itself recorded when it placed an exercise in a session (F13.5): one row per session and exercise, written in the same save as the sessions it explains and never
/// changed afterwards (append-only: a trigger refuses UPDATE on PostgreSQL and the context refuses it for every provider). Deleting a session or its plan deletes its rows with it; nothing else does.
/// The facts are only ever those the engine emitted during that generation: nothing is reconstructed later, a manual choice never gets a row, and an exercise that took the place of another does not inherit its row.
/// </summary>
public sealed class PlanEngineFact
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public Guid SessionId { get; set; }
    public required string ExerciseId { get; set; }
    /// <summary>The generation run that produced the row: every row of one run shares it.</summary>
    public Guid GenerationId { get; set; }
    /// <summary>What caused the generation: <c>initial</c> (a new plan), <c>block</c> (the next block), <c>days</c> (a change of training days) or <c>session_time</c>.</summary>
    public required string Origin { get; set; }
    /// <summary>The decision (plan adaptation) that originated the generation, when there is one: a days change, a session-time change. Null for a new plan and for the next block.</summary>
    public Guid? AdaptationId { get; set; }
    public required string EngineVersion { get; set; }
    /// <summary>Layout of <see cref="FactsJson"/>.</summary>
    public int SchemaVersion { get; set; }
    /// <summary>The run was cut or an observer faulted: the facts are incomplete and the explanation says so.</summary>
    public bool Truncated { get; set; }
    public required string FactsJson { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
}

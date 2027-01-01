namespace Trazo.Domain.Planning;

/// <summary>
/// A workout brought from another app (docs/history-import.md). It is history, not evidence: the journal, the statistics and the progress screens
/// show it, and neither the plans, the engine, the community nor the analyses read it. Notes are never imported.
/// </summary>
public sealed class ImportedWorkout
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>"strong" or "hevy".</summary>
    public required string Source { get; set; }
    /// <summary>Identifies the workout in its source (hash of its start and title): importing the same file again adds nothing.</summary>
    public required string Key { get; set; }
    public required string Title { get; set; }
    public DateTimeOffset PerformedAt { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public List<ImportedSet> Sets { get; set; } = [];
}

public sealed class ImportedSet
{
    public Guid Id { get; set; }
    public Guid ImportedWorkoutId { get; set; }
    /// <summary>The catalog exercise it was matched to; null when it keeps only its own name.</summary>
    public string? ExerciseId { get; set; }
    /// <summary>The name in the source file.</summary>
    public required string ExerciseName { get; set; }
    /// <summary>Place of the set in the workout of the file, so exercises keep their order.</summary>
    public int Position { get; set; }
    public int SetNumber { get; set; }
    public decimal? WeightKg { get; set; }
    public int Repetitions { get; set; }
    public decimal? Rir { get; set; }
}

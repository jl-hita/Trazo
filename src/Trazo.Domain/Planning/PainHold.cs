namespace Trazo.Domain.Planning;

/// <summary>
/// A pain report that holds increases back until the person says the pain is gone. No amount of time or of later sessions closes
/// it: silence is not recovery. Health data, kept only with that consent.
/// </summary>
public sealed class PainHold
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>The exercise that hurt; null for pain reported about a whole session, which holds every exercise.</summary>
    public string? ExerciseId { get; set; }
    public DateTimeOffset OpenedAt { get; set; }
    /// <summary>The workout whose report opened it, so taking that workout back takes the hold with it.</summary>
    public Guid? SourceWorkoutLogId { get; set; }
    /// <summary>When the person confirmed the pain was gone; null while it holds.</summary>
    public DateTimeOffset? ResolvedAt { get; set; }
}

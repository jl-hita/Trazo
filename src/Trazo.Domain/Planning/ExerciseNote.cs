namespace Trazo.Domain.Planning;

/// <summary>
/// What a person wrote to themself about an exercise ("wider grip", "bench at 3"). It may hold anything they typed, so neither the plans,
/// the engine, the community nor the analyses read it.
/// </summary>
public sealed class ExerciseNote
{
    public const int MaxLength = 200;

    public Guid UserId { get; set; }
    public required string ExerciseId { get; set; }
    public required string Text { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

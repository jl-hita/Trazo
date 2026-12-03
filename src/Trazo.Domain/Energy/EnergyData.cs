namespace Trazo.Domain.Energy;

/// <summary>What the user chose to say about their body, only to estimate energy expenditure. Health data: it needs the consent for it.</summary>
public sealed class BodyProfile
{
    public Guid UserId { get; set; }
    public decimal WeightKg { get; set; }
    public int? HeightCm { get; set; }
    /// <summary>"female", "male" or null when not given.</summary>
    public string? Sex { get; set; }
    public int? BirthYear { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>A run, walk, ride or swim the user added to a day, next to (and apart from) the sessions of the plan.</summary>
public sealed class CardioActivity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>The day it was or will be done.</summary>
    public DateOnly Date { get; set; }
    /// <summary>"run", "walk", "bike" or "swim".</summary>
    public required string Kind { get; set; }
    public int Minutes { get; set; }
    public int? DistanceMeters { get; set; }
    public int? AverageWatts { get; set; }
    public string? BikeType { get; set; }
    /// <summary>"crawl", "breaststroke", "backstroke" or "butterfly".</summary>
    public string? Stroke { get; set; }
    public bool Hard { get; set; }
    /// <summary>Sent by the app so a repeated request does not add the activity twice.</summary>
    public Guid ClientRequestId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

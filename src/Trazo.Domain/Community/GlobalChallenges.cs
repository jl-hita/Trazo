namespace Trazo.Domain.Community;

/// <summary>A challenge published by TRAZO for everyone. Joining is voluntary, there is no ranking and nobody else sees the progress.</summary>
public sealed class CommunityGlobalChallenge
{
    public Guid Id { get; set; }
    public required string TitleEs { get; set; }
    public required string TitleEn { get; set; }
    public string TextEs { get; set; } = "";
    public string TextEn { get; set; } = "";
    /// <summary>A motif and a colour of the catalog the app draws (GlobalChallengeRules). No images are uploaded.</summary>
    public required string Icon { get; set; }
    public required string Color { get; set; }
    public required string Metric { get; set; }
    /// <summary>Only for active weeks: the training days a week needs to count.</summary>
    public int MinPerWeek { get; set; } = 1;
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    /// <summary>One to three targets, ascending: bronze, silver, gold.</summary>
    public int Target1 { get; set; }
    public int? Target2 { get; set; }
    public int? Target3 { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>One account in one global challenge. With a level above zero it is a badge, kept until the account is deleted.</summary>
public sealed class CommunityGlobalEntry
{
    public Guid Id { get; set; }
    public Guid ChallengeId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
    /// <summary>Targets reached so far. It never goes down.</summary>
    public int Level { get; set; }
    public DateTimeOffset? AchievedAt { get; set; }
}

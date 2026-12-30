namespace Trazo.Domain.Community;

/// <summary>One account's standing in TRAZO Community: the rules it accepted and which notices it wants. Without a row the account has no social presence.</summary>
public sealed class CommunityProfile
{
    public Guid UserId { get; set; }
    public DateTimeOffset AcceptedAt { get; set; }
    public int RulesVersion { get; set; }
    public bool NotifyKudos { get; set; } = true;
    public bool NotifyMembers { get; set; } = true;
    public bool NotifyChallenges { get; set; } = true;
    public DateTimeOffset? LastKudosPushAt { get; set; }
    /// <summary>Set by an administrator: the account cannot use Community.</summary>
    public DateTimeOffset? SuspendedAt { get; set; }
}

/// <summary>A private, invite-only group.</summary>
public sealed class CommunityGroup
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public static class CommunityRoles
{
    public const string Admin = "admin";
    public const string Member = "member";
}

public sealed class CommunityMembership
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }
    /// <summary>The name shown inside this group. Never the account's name or e-mail.</summary>
    public required string Alias { get; set; }
    public required string Role { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
    /// <summary>Null: nothing is shared. Otherwise only workouts performed from this moment on count and are shown.</summary>
    public DateTimeOffset? SharingSince { get; set; }
    /// <summary>
    /// Null: only the days are shared. Otherwise the muscles and exercises of workouts performed from this moment on are shown too. A separate
    /// consent: it needs <see cref="SharingSince"/> and is dropped with it. Never weights, repetitions, sets, notes or pain.
    /// </summary>
    public DateTimeOffset? SharingDetailSince { get; set; }
    public bool Muted { get; set; }
}

/// <summary>A single-use invitation. Only the hash of the code is stored.</summary>
public sealed class CommunityInvite
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public required string CodeHash { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public Guid? UsedByUserId { get; set; }
    public DateTimeOffset? DeclinedAt { get; set; }
}

/// <summary>Someone removed from a group by its administrator: no invitation lets them back in.</summary>
public sealed class CommunityBan
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>One recognition of one activity by one member. The activity itself is derived from the workout log, never copied.</summary>
public sealed class CommunityKudos
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public required string ActivityKey { get; set; }
    public Guid TargetMembershipId { get; set; }
    public Guid FromMembershipId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CommunityBlock
{
    public Guid Id { get; set; }
    public Guid BlockerUserId { get; set; }
    public Guid BlockedUserId { get; set; }
    /// <summary>The alias seen when blocking, so the list can be read after that person leaves.</summary>
    public required string Label { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public static class CommunityReportReasons
{
    public static readonly string[] All = ["offensive_name", "harassment", "spam", "impersonation", "other"];
}

/// <summary>A complaint about a group or a member, for the administrators. Kept 12 months.</summary>
public sealed class CommunityReport
{
    public Guid Id { get; set; }
    public Guid? ReporterUserId { get; set; }
    /// <summary>No foreign key: the report outlives the group.</summary>
    public Guid GroupId { get; set; }
    public Guid? ReportedUserId { get; set; }
    public required string GroupName { get; set; }
    public string? Alias { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? Resolution { get; set; }
}

public static class CommunityChallengeKinds
{
    /// <summary>Training days of the whole group in the month; each member counts up to a cap.</summary>
    public const string TeamDays = "team_days";
    /// <summary>A number of members who train in at least three different weeks of the month.</summary>
    public const string SteadyWeeks = "steady_weeks";
    /// <summary>Every member who shares reaches the same, modest number of days.</summary>
    public const string SharedGoal = "shared_goal";
    public static readonly string[] All = [TeamDays, SteadyWeeks, SharedGoal];
}

public sealed class CommunityChallenge
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public required string Kind { get; set; }
    public int Target { get; set; }
    /// <summary>First day of the month the challenge covers.</summary>
    public DateOnly Month { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? AchievedAt { get; set; }
    /// <summary>When the group was told it was reached, and that it was about to end. Once each.</summary>
    public DateTimeOffset? NotifiedAt { get; set; }
    public DateTimeOffset? ReminderSentAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    /// <summary>The group's figure when it was achieved or closed. Aggregate only.</summary>
    public int? FinalValue { get; set; }
    public int? FinalGoal { get; set; }
}

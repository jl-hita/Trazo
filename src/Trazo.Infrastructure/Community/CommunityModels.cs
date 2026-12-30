namespace Trazo.Infrastructure.Community;

/// <summary>Limits and the general switch, read from the settings table (see <see cref="CommunitySettings"/>).</summary>
public sealed record CommunityConfig(bool Enabled, int MaxMembers, int MaxGroups)
{
    public static readonly CommunityConfig Default = new(false, 8, 3);
}

/// <summary>Why an operation did not happen. The API turns each into a status and the code <c>community_*</c>.</summary>
public enum CommunityError
{
    Disabled, RulesRequired, Suspended, NotFound, Forbidden, GroupLimit, GroupFull, InviteInvalid, InviteLimit, AlreadyMember,
    InvalidName, InvalidAlias, InvalidDescription, InvalidChallenge, ChallengeExists, ChallengeLimit, ActivityNotFound, InvalidReason
}

/// <summary>A notification to send after the change was committed. It carries no name and no training data.</summary>
public sealed record CommunityNotice(IReadOnlyList<Guid> UserIds, string Kind)
{
    /// <summary>A new complaint, for the team (the recipients are the staff, looked up when sending).</summary>
    public const string Report = "community-report";
}

public sealed record CommunityResult<T>(T? Value, CommunityError? Error, CommunityNotice? Notice = null)
{
    public bool Succeeded => Error is null;
    public static CommunityResult<T> Ok(T value, CommunityNotice? notice = null) => new(value, null, notice);
    public static CommunityResult<T> Fail(CommunityError error) => new(default, error);
}

public sealed record CommunityOverview(
    bool Enabled, bool Accepted, bool Suspended, int MaxGroups, IReadOnlyList<GroupSummary> Groups,
    IReadOnlyList<ChallengeView> Challenges, IReadOnlyList<ActivityView> Activity, ContributionView Contribution);

public sealed record GroupSummary(Guid Id, string Name, string? Description, string Role, int MemberCount, bool Sharing);
/// <summary>The viewer's own part in the current month: days that count in some group, and challenges they are part of.</summary>
public sealed record ContributionView(int DaysThisMonth, int ActiveChallenges);

public sealed record GroupDetail(
    Guid Id, string Name, string? Description, int MaxMembers, MeView Me, IReadOnlyList<MemberView> Members,
    IReadOnlyList<ChallengeView> Challenges, IReadOnlyList<ChallengeTemplate> Templates);

public sealed record MeView(Guid MemberId, string Alias, string Role, bool Sharing, bool Muted, bool Detail);
/// <summary>Others' sharing choice is not told: only the viewer sees their own.</summary>
public sealed record MemberView(Guid MemberId, string Alias, string Role, bool IsMe, bool Blocked);

/// <summary>A challenge an administrator can start now: the kind and the allowed targets.</summary>
public sealed record ChallengeTemplate(string Kind, IReadOnlyList<int> Targets);

public sealed record ChallengeView(
    Guid Id, Guid GroupId, string GroupName, string Kind, int Target, int Progress, int Goal, string Status, DateOnly Month, DateOnly EndsOn,
    int MemberCapDays, IReadOnlyList<string> Participants, int SharingMembers, int MyDays, bool Sharing);

public sealed record ActivityView(
    string Id, string Type, Guid GroupId, string GroupName, Guid? MemberId, string? Alias, DateOnly Date, int? Value, string? ChallengeKind,
    bool Mine, int Kudos, IReadOnlyList<string> KudosBy, bool MyKudos, bool CanKudos, WorkoutDetail? Workout = null);

/// <summary>
/// What a member who chose to show it trained that day: muscle codes and exercise names in the viewer's language. There is deliberately no
/// field for a weight, a repetition, a set, a duration, a note or anything about how it felt.
/// </summary>
public sealed record WorkoutDetail(IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> SecondaryMuscles, IReadOnlyList<string> Exercises);

public sealed record ActivityPage(IReadOnlyList<ActivityView> Items, string? NextCursor);
public sealed record ActivityMonth(string Month, string FirstMonth, IReadOnlyList<ActivityView> Items);
public sealed record KudosView(int Kudos, IReadOnlyList<string> KudosBy, bool MyKudos);

public sealed record CreatedInvite(Guid Id, string Code, DateTimeOffset ExpiresAt);
public sealed record InviteView(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, string Status);
/// <summary>All an invitation shows before it is accepted.</summary>
public sealed record InvitePreview(string GroupName, int MemberCount, int MaxMembers);

public sealed record CommunitySettingsView(
    bool Accepted, bool NotifyKudos, bool NotifyMembers, bool NotifyChallenges, IReadOnlyList<GroupSummary> Groups, IReadOnlyList<BlockView> Blocks);
public sealed record BlockView(Guid Id, string Label);

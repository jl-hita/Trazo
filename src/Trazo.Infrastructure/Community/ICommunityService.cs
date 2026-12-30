namespace Trazo.Infrastructure.Community;

public interface ICommunityService
{
    Task<CommunityResult<CommunityOverview>> OverviewAsync(Guid userId, CancellationToken ct);
    Task<CommunityResult<bool>> AcceptRulesAsync(Guid userId, CancellationToken ct);
    Task<CommunityResult<CommunitySettingsView>> SettingsAsync(Guid userId, CancellationToken ct);
    Task<CommunityResult<bool>> SaveNotificationsAsync(Guid userId, bool kudos, bool members, bool challenges, CancellationToken ct);
    Task<CommunityResult<GroupDetail>> GroupAsync(Guid userId, Guid groupId, CancellationToken ct);
    Task<CommunityResult<Guid>> CreateGroupAsync(Guid userId, string? name, string? description, string? alias, bool share, CancellationToken ct);
    Task<CommunityResult<bool>> UpdateGroupAsync(Guid userId, Guid groupId, string? name, string? description, CancellationToken ct);
    Task<CommunityResult<bool>> DeleteGroupAsync(Guid userId, Guid groupId, CancellationToken ct);
    Task<CommunityResult<bool>> UpdateMeAsync(Guid userId, Guid groupId, string? alias, bool? sharing, bool? muted, CancellationToken ct, bool? detail = null);
    Task<CommunityResult<bool>> LeaveAsync(Guid userId, Guid groupId, CancellationToken ct);
    Task<CommunityResult<bool>> RemoveMemberAsync(Guid userId, Guid groupId, Guid memberId, CancellationToken ct);
    Task<CommunityResult<bool>> TransferAdminAsync(Guid userId, Guid groupId, Guid memberId, CancellationToken ct);
    Task<CommunityResult<IReadOnlyList<InviteView>>> InvitesAsync(Guid userId, Guid groupId, CancellationToken ct);
    Task<CommunityResult<CreatedInvite>> CreateInviteAsync(Guid userId, Guid groupId, CancellationToken ct);
    Task<CommunityResult<bool>> RevokeInviteAsync(Guid userId, Guid groupId, Guid inviteId, CancellationToken ct);
    Task<CommunityResult<InvitePreview>> PreviewInviteAsync(Guid userId, string? code, CancellationToken ct);
    Task<CommunityResult<Guid>> AcceptInviteAsync(Guid userId, string? code, string? alias, bool share, CancellationToken ct);
    Task<CommunityResult<bool>> DeclineInviteAsync(Guid userId, string? code, CancellationToken ct);
    Task<CommunityResult<bool>> BlockAsync(Guid userId, Guid groupId, Guid memberId, CancellationToken ct);
    Task<CommunityResult<bool>> UnblockAsync(Guid userId, Guid blockId, CancellationToken ct);
    Task<CommunityResult<bool>> ReportAsync(Guid userId, Guid groupId, Guid? memberId, string? reason, CancellationToken ct);
    Task<CommunityResult<ActivityPage>> ActivityAsync(Guid userId, Guid groupId, string? cursor, int take, CancellationToken ct);
    Task<CommunityResult<KudosView>> SetKudosAsync(Guid userId, Guid groupId, string activityId, bool give, CancellationToken ct);
    Task<CommunityResult<ChallengeView>> ChallengeAsync(Guid userId, Guid groupId, Guid challengeId, CancellationToken ct);
    Task<CommunityResult<Guid>> CreateChallengeAsync(Guid userId, Guid groupId, string? kind, int target, CancellationToken ct);
    Task<CommunityResult<bool>> DeleteChallengeAsync(Guid userId, Guid groupId, Guid challengeId, CancellationToken ct);
    Task<IReadOnlyList<CommunityNotice>> AfterWorkoutAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<CommunityNotice>> DueNoticesAsync(CancellationToken ct);
    Task<CommunityResult<ActivityMonth>> HistoryAsync(Guid userId, Guid groupId, string? month, CancellationToken ct);
    Task<CommunityResult<GlobalView>> GlobalAsync(Guid userId, CancellationToken ct);
    Task<CommunityResult<bool>> JoinGlobalAsync(Guid userId, Guid challengeId, CancellationToken ct);
    Task<CommunityResult<bool>> LeaveGlobalAsync(Guid userId, Guid challengeId, CancellationToken ct);
}

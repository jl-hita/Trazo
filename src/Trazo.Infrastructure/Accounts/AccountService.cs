using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Billing;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Domain.Settings;
using Trazo.Domain.Training;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;

namespace Trazo.Infrastructure.Accounts;

/// <summary>
/// The entity types of the model, split by what account deletion does with them. A test walks the EF model and fails when a
/// type is in neither list, so a new table with user data cannot be forgotten (docs/account-deletion.md).
/// </summary>
public static class AccountData
{
    /// <summary>
    /// Where each table of <see cref="UserOwned"/> appears in the data export (a property of <see cref="AccountExport"/>), or null
    /// when it is left out on purpose because it only holds secrets. A test keeps both lists equal, so a new table cannot be
    /// forgotten by the export.
    /// </summary>
    public static readonly IReadOnlyDictionary<Type, string?> Exported = new Dictionary<Type, string?>
    {
        [typeof(TrazoUser)] = nameof(AccountExport.Account),
        [typeof(RefreshToken)] = nameof(AccountExport.Devices),
        [typeof(AuthChallenge)] = null, [typeof(AuthRecoveryCode)] = null, [typeof(EmailActionToken)] = null,
        // The link between an account and its audit pseudonym: exported (a superadmin can see which pseudonym their governance events carry) and deleted with the account.
        [typeof(Trazo.Domain.Engine.EngineAuditActor)] = nameof(AccountExport.EngineAuditPseudonym),
        [typeof(Subscription)] = nameof(AccountExport.Subscriptions),
        [typeof(TrainingPlan)] = nameof(AccountExport.Plans), [typeof(TrainingPlanPhase)] = nameof(AccountExport.Plans),
        [typeof(PlannedSession)] = nameof(AccountExport.Plans),
        [typeof(TrainingMesocycle)] = nameof(AccountExport.Blocks),
        [typeof(WorkoutLog)] = nameof(AccountExport.WorkoutLogs), [typeof(WorkoutSetLog)] = nameof(AccountExport.WorkoutLogs),
        [typeof(PlanAdaptation)] = nameof(AccountExport.Adaptations),
        [typeof(ImportedWorkout)] = nameof(AccountExport.ImportedWorkouts), [typeof(ImportedSet)] = nameof(AccountExport.ImportedWorkouts),
        [typeof(Trazo.Domain.Planning.ExerciseNote)] = nameof(AccountExport.ExerciseNotes),
        [typeof(PlanEngineFact)] = nameof(AccountExport.EngineFacts),
        [typeof(PlanReviewRequest)] = nameof(AccountExport.Reviews), [typeof(PlanReviewMessage)] = nameof(AccountExport.Reviews),
        [typeof(MuscleWeekObservation)] = nameof(AccountExport.MuscleObservations),
        [typeof(LongitudinalDecision)] = nameof(AccountExport.LongitudinalDecisions),
        [typeof(FrequencyProposal)] = nameof(AccountExport.FrequencyProposals),
        [typeof(PlanSessionAdjustment)] = nameof(AccountExport.SessionAdjustments),
        [typeof(Trazo.Domain.Push.DeviceToken)] = nameof(AccountExport.NotificationDevices),
        [typeof(Trazo.Domain.Support.FeedbackEntry)] = nameof(AccountExport.Feedback),
        [typeof(Trazo.Domain.Energy.BodyProfile)] = nameof(AccountExport.BodyData),
        [typeof(Trazo.Domain.Energy.CardioActivity)] = nameof(AccountExport.Activities),
        [typeof(Trazo.Domain.Planning.PainHold)] = nameof(AccountExport.PainHolds),
        [typeof(Trazo.Domain.Growth.PremiumGrant)] = nameof(AccountExport.PremiumGrants),
        [typeof(Trazo.Domain.Growth.GrowthEvent)] = nameof(AccountExport.ProductEvents),
        [typeof(Trazo.Domain.Growth.ReferralCode)] = nameof(AccountExport.Referrals),
        [typeof(Trazo.Domain.Growth.ReferralRelationship)] = nameof(AccountExport.Referrals),
        [typeof(Trazo.Domain.Marketing.CampaignAttribution)] = nameof(AccountExport.Campaign),
        [typeof(Trazo.Domain.Waitlist.WaitlistEntry)] = nameof(AccountExport.Waitlist),
        [typeof(Trazo.Domain.Community.CommunityGlobalEntry)] = nameof(AccountExport.Community),
        [typeof(Trazo.Domain.Community.CommunityProfile)] = nameof(AccountExport.Community),
        [typeof(Trazo.Domain.Community.CommunityMembership)] = nameof(AccountExport.Community),
        [typeof(Trazo.Domain.Community.CommunityKudos)] = nameof(AccountExport.Community),
        [typeof(Trazo.Domain.Community.CommunityBlock)] = nameof(AccountExport.Community),
        [typeof(Trazo.Domain.Community.CommunityReport)] = nameof(AccountExport.Community),
        [typeof(Trazo.Domain.Community.CommunityInvite)] = nameof(AccountExport.Community),
        [typeof(Trazo.Domain.Community.CommunityBan)] = nameof(AccountExport.Community),
    };

    /// <summary>Tables with data about a user, directly (a <c>UserId</c> column) or through their plan. All are deleted with the account.</summary>
    public static readonly IReadOnlySet<Type> UserOwned = new HashSet<Type>
    {
        typeof(TrazoUser), typeof(RefreshToken), typeof(AuthChallenge), typeof(AuthRecoveryCode), typeof(EmailActionToken), typeof(Trazo.Domain.Engine.EngineAuditActor),
        typeof(Subscription), typeof(TrainingPlan), typeof(TrainingPlanPhase), typeof(TrainingMesocycle), typeof(PlannedSession),
        typeof(WorkoutLog), typeof(WorkoutSetLog), typeof(PlanAdaptation), typeof(PlanEngineFact), typeof(PlanReviewRequest), typeof(PlanReviewMessage),
        typeof(MuscleWeekObservation), typeof(LongitudinalDecision), typeof(FrequencyProposal), typeof(PlanSessionAdjustment),
        typeof(Trazo.Domain.Push.DeviceToken), typeof(Trazo.Domain.Support.FeedbackEntry),
        typeof(Trazo.Domain.Energy.BodyProfile), typeof(Trazo.Domain.Energy.CardioActivity), typeof(Trazo.Domain.Planning.PainHold),
        typeof(ImportedWorkout), typeof(ImportedSet), typeof(Trazo.Domain.Planning.ExerciseNote),
        // The Premium-time ledger is deleted; funnel events are anonymised (their user id is cleared, the rest holds no personal data).
        typeof(Trazo.Domain.Growth.PremiumGrant), typeof(Trazo.Domain.Growth.GrowthEvent),
        typeof(Trazo.Domain.Growth.ReferralCode), typeof(Trazo.Domain.Growth.ReferralRelationship),
        // The campaign a person came from is deleted with them.
        typeof(Trazo.Domain.Marketing.CampaignAttribution),
        // Not linked to the account: matched by the account's email (the person may have joined the waitlist before registering).
        typeof(Trazo.Domain.Waitlist.WaitlistEntry),
        // TRAZO Community: all of it goes or is unlinked with the account (CommunityEraser).
        typeof(Trazo.Domain.Community.CommunityGlobalEntry), typeof(Trazo.Domain.Community.CommunityProfile), typeof(Trazo.Domain.Community.CommunityMembership), typeof(Trazo.Domain.Community.CommunityKudos),
        typeof(Trazo.Domain.Community.CommunityBlock), typeof(Trazo.Domain.Community.CommunityReport), typeof(Trazo.Domain.Community.CommunityInvite),
        typeof(Trazo.Domain.Community.CommunityBan)
    };

    /// <summary>
    /// Tables that hold no personal data (shared catalog, application settings and anonymous error tickets: they carry no user
    /// and their stack traces are scrubbed of emails, ids and tokens before they are stored).
    /// </summary>
    public static readonly IReadOnlySet<Type> NotPersonal = new HashSet<Type>
    {
        typeof(ExerciseCatalogItem), typeof(ExerciseCatalogTranslation), typeof(AppSetting), typeof(Trazo.Domain.Support.ErrorTicket), typeof(Trazo.Domain.Support.ErrorReportOutboxItem),
        typeof(Trazo.Domain.Analytics.PaywallView),
        // Marketing campaigns, their anonymous daily counters and the owner-entered spend: no user in any of them.
        typeof(Trazo.Domain.Marketing.MarketingCampaign), typeof(Trazo.Domain.Marketing.CampaignDailyStat), typeof(Trazo.Domain.Marketing.CampaignSpend), typeof(Trazo.Domain.Marketing.StoreDownloads),
        // Anonymous engine research, written when an account is deleted. Not personal data because (1) each row has its own random id and
        // no user id, plan id, original id, date or free text (EngineResearchSampler is an allow-list; a test walks the model and fails on
        // such a column); (2) no mapping from the original ids is stored, so it is anonymised and not pseudonymised; (3) the plan context
        // is generalised (closed vocabularies, plan length in bands of four, no limitations, equipment, priorities, seed or dates).
        // SampleGroupId is a new random value, filled only with the user's research consent. See docs/account-deletion.md.
        typeof(EngineResearchObservation), typeof(EngineResearchDecision),
        // The engine configuration: coefficients, priorities, rules, manifests and the log of which one was activated when. Content of the engine
        // and the role (never the person) that activated it; no user in any of them.
        typeof(Trazo.Domain.Engine.EngineContributionSet), typeof(Trazo.Domain.Engine.EnginePriorityModel), typeof(Trazo.Domain.Engine.EngineSelectionRule),
        typeof(Trazo.Domain.Engine.EngineConfigRow), typeof(Trazo.Domain.Engine.EngineActivation),
        // The governance audit of the engine is a security record of what administrators did. It is append-only (not even the database can delete a line), so it is NOT removed with
        // the account: it keeps only a random audit pseudonym (not derived from the account id; the table that links it to the account, engine_audit_actors, is deleted with the account) and the role of a superadmin, never the email and never a proof.
        // See docs/engine-governance.md and docs/account-deletion.md.
        typeof(Trazo.Domain.Engine.EngineAuditEvent),
        // Business books of the owner: they refer to suppliers and customers, never to app users.
        typeof(Trazo.Domain.Fiscal.FiscalEntry), typeof(Trazo.Domain.Fiscal.FiscalClosure), typeof(Trazo.Domain.Fiscal.FiscalAuditEntry),
        // A group's name and its monthly challenge carry no user; the group is deleted when its last member leaves.
        typeof(Trazo.Domain.Community.CommunityGroup), typeof(Trazo.Domain.Community.CommunityChallenge), typeof(Trazo.Domain.Community.CommunityGlobalChallenge)
    };
}

public enum AccountDeletionBlock { NotFound, LastSuperadmin }

/// <summary>Result of a deletion. <see cref="SubjectHash"/> identifies the account in the audit log without being reversible.</summary>
public sealed record AccountDeletionResult(bool Deleted, AccountDeletionBlock? Blocked, int RowsDeleted, string SubjectHash, bool PlaySubscriptionNotCancelled);

public sealed record PlaySubscriptionNotice(string Status, DateTimeOffset ExpiresAt, bool AutoRenewing);

/// <summary>What the app needs before it offers account deletion.</summary>
public sealed record AccountInfo(
    Guid Id, string Email, string DisplayName, string Role, string TimeZone, bool HasPassword, bool GoogleLinked, bool TwoFactorEnabled,
    bool CanDelete, string? CannotDeleteReason, DeletionRequirements Deletion, PlaySubscriptionNotice? PlaySubscription, string? Language = null, bool ResearchConsent = false, bool HealthConsent = false);

/// <summary>
/// What a deletion request must prove. <c>RequiresPassword</c> and <c>RequiresGoogleIdToken</c> are alternatives (one is enough);
/// the two-factor code is required in addition when the account has it.
/// </summary>
public sealed record DeletionRequirements(
    bool RequiresPassword, bool RequiresGoogleIdToken, bool RequiresTwoFactorCode, bool PlaySubscriptionNotCancelled, string? Warning, string? ManageSubscriptionUrl);

public interface IAccountService
{
    Task<AccountInfo?> GetInfoAsync(Guid userId, CancellationToken ct);
    Task<AccountExport?> ExportAsync(Guid userId, CancellationToken ct);
    Task<AccountDeletionResult> DeleteAsync(Guid userId, CancellationToken ct);
    /// <summary>Saves the IANA time zone. Returns false when it is not a valid zone or the user does not exist.</summary>
    Task<bool> SetTimeZoneAsync(Guid userId, string timeZone, CancellationToken ct);
    /// <summary>Saves the language the user chose ("es", "en", or null for automatic).</summary>
    Task<bool> SetLanguageAsync(Guid userId, string? language, CancellationToken ct);
    /// <summary>Saves the optional consent to group the anonymous research rows of a future deletion per plan. Revocable at any time.</summary>
    Task<bool> SetResearchConsentAsync(Guid userId, bool consent, CancellationToken ct);
    /// <summary>Gives the explicit consent for health data, or withdraws it and erases that data in the same transaction.</summary>
    Task<bool> SetHealthConsentAsync(Guid userId, bool consent, CancellationToken ct);
}

/// <summary>
/// Account information, the data export (right of access and portability) and the deletion of the account with all of its
/// data (right to erasure). Deletion is explicit and transactional: either every row of the user disappears or none does.
/// </summary>
public sealed class AccountService(TrazoDbContext db, TimeProvider clock, Microsoft.Extensions.Logging.ILogger<AccountService>? logger = null) : IAccountService
{
    public const string ManageSubscriptionsUrl = "https://play.google.com/store/account/subscriptions";
    private const string SuperadminRole = "superadmin";
    private static readonly SubscriptionStatus[] StillBilling =
        [SubscriptionStatus.Trial, SubscriptionStatus.Active, SubscriptionStatus.GracePeriod, SubscriptionStatus.OnHold];

    // ---------------------------------------------------------------- information

    public async Task<AccountInfo?> GetInfoAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return null;
        var notice = await PlaySubscriptionAsync(userId, ct);
        var lastSuperadmin = await IsLastSuperadminAsync(user, ct);
        var zone = UserTimeZone.TryParse(user.TimeZoneId, out _) ? user.TimeZoneId! : UserTimeZone.DefaultId;
        var warning = notice is null ? null
            : "Tu suscripción de Google Play NO se cancela al eliminar la cuenta: seguirás pagando hasta que la canceles en Google Play.";
        return new AccountInfo(
            user.Id, user.Email, user.DisplayName, user.Role, zone, user.PasswordHash is not null, user.GoogleSubject is not null,
            user.TwoFactorEnabled, !lastSuperadmin,
            lastSuperadmin ? "Eres el último superadministrador: nombra a otro antes de eliminar la cuenta." : null,
            new DeletionRequirements(user.PasswordHash is not null, user.GoogleSubject is not null && user.PasswordHash is null,
                user.TwoFactorEnabled, notice is not null, warning, notice is null ? null : ManageSubscriptionsUrl),
            notice, user.Language, user.ResearchConsent, user.HealthConsentAt is not null);
    }

    private async Task<PlaySubscriptionNotice?> PlaySubscriptionAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var rows = await db.Subscriptions.AsNoTracking().Where(s => s.UserId == userId && s.AutoRenewing).ToListAsync(ct);
        var billing = rows.Where(s => StillBilling.Contains(s.Status) && (s.ExpiresAt > now || s.Status == SubscriptionStatus.OnHold))
            .OrderByDescending(s => s.ExpiresAt).FirstOrDefault();
        return billing is null ? null : new PlaySubscriptionNotice(billing.Status.ToString(), billing.ExpiresAt, billing.AutoRenewing);
    }

    private async Task<bool> IsLastSuperadminAsync(TrazoUser user, CancellationToken ct) =>
        user.Role == SuperadminRole
        && !await db.Users.AnyAsync(x => x.Role == SuperadminRole && x.DisabledAt == null && x.Id != user.Id, ct);

    // ---------------------------------------------------------------- time zone

    public async Task<bool> SetTimeZoneAsync(Guid userId, string timeZone, CancellationToken ct)
    {
        if (!UserTimeZone.TryParse(timeZone, out _)) return false;
        var changed = await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.TimeZoneId, timeZone.Trim()).SetProperty(u => u.UpdatedAt, clock.GetUtcNow()), ct);
        return changed == 1;
    }

    public async Task<bool> SetLanguageAsync(Guid userId, string? language, CancellationToken ct)
    {
        if (!Trazo.Application.Localization.LanguageNegotiation.TryNormalizeChoice(language, out var stored)) return false;
        var changed = await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Language, stored).SetProperty(u => u.UpdatedAt, clock.GetUtcNow()), ct);
        return changed == 1;
    }

    public async Task<bool> SetResearchConsentAsync(Guid userId, bool consent, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.ResearchConsent, consent).SetProperty(u => u.UpdatedAt, clock.GetUtcNow()), ct);
        if (changed != 1) return false;
        // The reasons for archiving plans are collected only for research, so they go with the consent. UpdatedAt of the plans stays:
        // it is when they were archived.
        if (!consent)
            await db.TrainingPlans.Where(p => p.UserId == userId && p.ArchiveReason != null)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ArchiveReason, (PlanArchiveReason?)null), ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    // ---------------------------------------------------------------- health data

    public async Task<bool> SetHealthConsentAsync(Guid userId, bool consent, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await UserWriteLock.AcquireAsync(db, userId, ct); // what a load recommendation may say depends on it
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return false;
        var now = clock.GetUtcNow();
        if (consent)
        {
            // Giving it again keeps the date it was first given.
            user.HealthConsentAt ??= now;
        }
        else
        {
            user.HealthConsentAt = null;
            user.HealthConsentWithdrawnAt = now;
            await HealthDataEraser.EraseAsync(db, userId, ct);
        }
        user.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    // ---------------------------------------------------------------- deletion

    public async Task<AccountDeletionResult> DeleteAsync(Guid userId, CancellationToken ct)
    {
        var hash = SubjectHash(userId);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return new(false, AccountDeletionBlock.NotFound, 0, hash, false);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Checked inside the transaction so two superadmins deleting each other at once cannot leave none.
        if (await IsLastSuperadminAsync(user, ct)) return new(false, AccountDeletionBlock.LastSuperadmin, 0, hash, false);
        var playPending = await PlaySubscriptionAsync(userId, ct) is not null;

        var plans = db.TrainingPlans.Where(p => p.UserId == userId).Select(p => p.Id);
        var rows = 0;
        // Anonymous research rows are written FIRST and in the same transaction: if any delete below fails, they roll back with it and
        // no orphan sample is left for an account that still exists.
        await WriteResearchSamplesAsync(user, ct);
        // Children first. Every step deletes and then checks that nothing is left.
        // Manual plan reviews. The user's own conversations (which may hold health information) are deleted. When the account
        // belongs to an administrator, the conversations of other users stay: only the reference to this administrator goes.
        var reviews = db.PlanReviewRequests.Where(r => r.UserId == userId).Select(r => r.Id);
        await db.PlanReviewMessages.Where(m => m.AuthorUserId == userId && !reviews.Contains(m.RequestId))
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.AuthorUserId, (Guid?)null), ct);
        await db.PlanReviewRequests.Where(r => r.AssignedToUserId == userId && r.UserId != userId && r.Status == PlanReviewStatus.InProgress)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.Status, PlanReviewStatus.Pending), ct);
        await db.PlanReviewRequests.Where(r => r.AssignedToUserId == userId && r.UserId != userId)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.AssignedToUserId, (Guid?)null).SetProperty(r => r.AssignedAt, (DateTimeOffset?)null), ct);
        rows += await StepAsync(db.PlanReviewMessages.Where(m => reviews.Contains(m.RequestId)), ct);
        rows += await StepAsync(db.PlanReviewRequests.Where(r => r.UserId == userId), ct);
        rows += await StepAsync(db.WorkoutSetLogs.Where(s => db.WorkoutLogs.Any(l => l.Id == s.WorkoutLogId && l.UserId == userId)), ct);
        rows += await StepAsync(db.WorkoutLogs.Where(l => l.UserId == userId), ct);
        rows += await StepAsync(db.ImportedSets.Where(s => db.ImportedWorkouts.Any(w => w.Id == s.ImportedWorkoutId && w.UserId == userId)), ct);
        rows += await StepAsync(db.ImportedWorkouts.Where(w => w.UserId == userId), ct);
        rows += await StepAsync(db.ExerciseNotes.Where(n => n.UserId == userId), ct);
        rows += await StepAsync(db.PainHolds.Where(h => h.UserId == userId), ct);
        rows += await StepAsync(db.FrequencyProposals.Where(p => p.UserId == userId), ct);
        rows += await StepAsync(db.LongitudinalDecisions.Where(d => d.UserId == userId), ct);
        rows += await StepAsync(db.MuscleWeekObservations.Where(o => o.UserId == userId), ct);
        rows += await StepAsync(db.PlanEngineFacts.Where(f => plans.Contains(f.PlanId)), ct);
        rows += await StepAsync(db.PlanAdaptations.Where(a => plans.Contains(a.PlanId)), ct);
        rows += await StepAsync(db.PlanSessionAdjustments.Where(a => plans.Contains(a.PlanId)), ct);
        rows += await StepAsync(db.PlannedSessions.Where(s => plans.Contains(s.PlanId)), ct);
        rows += await StepAsync(db.TrainingMesocycles.Where(m => plans.Contains(m.PlanId)), ct);
        rows += await StepAsync(db.TrainingPlanPhases.Where(p => plans.Contains(p.PlanId)), ct);
        rows += await StepAsync(db.TrainingPlans.Where(p => p.UserId == userId), ct);
        rows += await StepAsync(db.Subscriptions.Where(s => s.UserId == userId), ct);
        // Funnel events keep no person: the user id is cleared and the anonymous row still counts in the aggregates.
        rows += await db.GrowthEvents.Where(e => e.UserId == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(e => e.UserId, (Guid?)null), ct);
        // A reward earned by someone else because of this account stays theirs; only the link to this person goes.
        await db.PremiumGrants.Where(g => g.OriginUserId == userId && g.UserId != userId)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.OriginUserId, (Guid?)null).SetProperty(g => g.OriginSubscriptionId, (Guid?)null), ct);
        rows += await StepAsync(db.PremiumGrants.Where(g => g.UserId == userId), ct);
        rows += await StepAsync(db.ReferralRelationships.Where(r => r.ReferrerUserId == userId || r.ReferredUserId == userId), ct);
        rows += await StepAsync(db.ReferralCodes.Where(c => c.UserId == userId), ct);
        // Which campaign the person came from is theirs; the campaign itself and its anonymous counters stay.
        rows += await StepAsync(db.CampaignAttributions.Where(a => a.UserId == userId), ct);
        rows += await StepAsync(db.RefreshTokens.Where(t => t.UserId == userId), ct);
        rows += await StepAsync(db.FeedbackEntries.Where(f => f.UserId == userId), ct);
        rows += await StepAsync(db.BodyProfiles.Where(b => b.UserId == userId), ct);
        rows += await StepAsync(db.CardioActivities.Where(a => a.UserId == userId), ct);
        rows += await StepAsync(db.DeviceTokens.Where(t => t.UserId == userId), ct);
        // The only link between this account and its engine audit pseudonym: after this the pseudonym in the audit names nobody.
        rows += await StepAsync(db.EngineAuditActors.Where(t => t.UserId == userId), ct);
        rows += await StepAsync(db.AuthChallenges.Where(c => c.UserId == userId), ct);
        rows += await StepAsync(db.AuthRecoveryCodes.Where(c => c.UserId == userId), ct);
        rows += await StepAsync(db.EmailActionTokens.Where(t => t.UserId == userId), ct);
        var waitlistEmail = Trazo.Infrastructure.Waitlist.WaitlistService.Normalize(user.Email);
        rows += await StepAsync(db.WaitlistEntries.Where(w => w.Email == waitlistEmail), ct);
        rows += await Trazo.Infrastructure.Community.CommunityEraser.EraseAccountAsync(db, userId, ct);
        rows += await StepAsync(db.Users.Where(u => u.Id == userId), ct);
        await transaction.CommitAsync(ct);

        await ScrubLogsAsync(userId, ct);
        return new(true, null, rows, hash, playPending);
    }

    /// <summary>Copies the allowed, anonymised fields of the user's learning data into the research tables (see <see cref="EngineResearchSampler"/>).</summary>
    private async Task WriteResearchSamplesAsync(TrazoUser user, CancellationToken ct)
    {
        var plans = await db.TrainingPlans.AsNoTracking().Where(p => p.UserId == user.Id).ToListAsync(ct);
        var observations = await db.MuscleWeekObservations.AsNoTracking().Where(o => o.UserId == user.Id).ToListAsync(ct);
        var decisions = await db.LongitudinalDecisions.AsNoTracking().Where(d => d.UserId == user.Id).ToListAsync(ct);
        var sample = EngineResearchSampler.Build(plans, observations, decisions, grouped: user.ResearchConsent);
        if (sample.Observations.Count == 0 && sample.Decisions.Count == 0) return;
        db.EngineResearchObservations.AddRange(sample.Observations);
        db.EngineResearchDecisions.AddRange(sample.Decisions);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private static async Task<int> StepAsync<T>(IQueryable<T> rows, CancellationToken ct) where T : class
    {
        var deleted = await rows.ExecuteDeleteAsync(ct);
        if (await rows.AnyAsync(ct))
            throw new InvalidOperationException($"Account deletion left rows in {typeof(T).Name}; the transaction was rolled back.");
        return deleted;
    }

    /// <summary>
    /// The application log never stores emails, but a few messages carry the user's id (for example a rejected purchase).
    /// Those lines are removed so the id no longer points anywhere. Best effort and PostgreSQL only: the log table is not part
    /// of the EF model, and logs are in any case purged after the retention period (30 days by default).
    /// </summary>
    private async Task ScrubLogsAsync(Guid userId, CancellationToken ct)
    {
        if (db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) != true) return;
        try
        {
            var pattern = $"%{userId}%";
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM app_logs WHERE message LIKE {pattern} OR exception LIKE {pattern}", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Logs are purged by retention anyway, so failing here must not undo a completed erasure; but the erasure of personal data is
            // not silently incomplete either: it is logged as an error, which becomes a ticket.
            logger?.LogError(ex, "The logs of a deleted account could not be scrubbed.");
        }
    }

    /// <summary>A short, non-reversible tag for the audit log (the user id itself is never logged for a deleted account).</summary>
    public static string SubjectHash(Guid userId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"trazo-account-deletion:{userId}")))[..16].ToLowerInvariant();

    // ---------------------------------------------------------------- export

    public async Task<AccountExport?> ExportAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return null;

        var plans = await db.TrainingPlans.AsNoTracking().Include(p => p.Phases).Where(p => p.UserId == userId)
            .OrderBy(p => p.CreatedAt).ToListAsync(ct);
        var planIds = plans.Select(p => p.Id).ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => planIds.Contains(s.PlanId)).OrderBy(s => s.Date).ToListAsync(ct);
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.UserId == userId).OrderBy(l => l.LoggedAt).ToListAsync(ct);
        var adaptations = await db.PlanAdaptations.AsNoTracking().Where(a => planIds.Contains(a.PlanId)).OrderBy(a => a.AppliedAt).ToListAsync(ct);
        var engineFacts = (await db.PlanEngineFacts.AsNoTracking().Where(f => planIds.Contains(f.PlanId)).ToListAsync(ct))
            .OrderBy(f => f.RecordedAt).ThenBy(f => f.SessionId).ThenBy(f => f.ExerciseId, StringComparer.Ordinal).ToList();
        var decisions = (await db.LongitudinalDecisions.AsNoTracking().Where(d => d.UserId == userId).ToListAsync(ct))
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Muscle, StringComparer.Ordinal).ToList();
        var observations = (await db.MuscleWeekObservations.AsNoTracking().Where(o => o.UserId == userId).ToListAsync(ct))
            .OrderBy(o => o.PlanId).ThenBy(o => o.Period).ThenBy(o => o.Muscle, StringComparer.Ordinal).ToList();
        var proposals = (await db.FrequencyProposals.AsNoTracking().Where(p => p.UserId == userId).ToListAsync(ct)).OrderBy(p => p.CreatedAt).ToList();
        var subscriptions = await db.Subscriptions.AsNoTracking().Where(s => s.UserId == userId).OrderBy(s => s.StartedAt).ToListAsync(ct);
        var adjustments = (await db.PlanSessionAdjustments.AsNoTracking().Where(a => planIds.Contains(a.PlanId)).ToListAsync(ct))
            .OrderBy(a => a.UpdatedAt).ToList();
        var devices = await db.RefreshTokens.AsNoTracking().Where(t => t.UserId == userId).OrderBy(t => t.CreatedAt).ToListAsync(ct);
        var premiumGrants = await db.PremiumGrants.AsNoTracking().Where(g => g.UserId == userId).OrderBy(g => g.GrantedAt).ToListAsync(ct);
        var feedback = (await db.FeedbackEntries.AsNoTracking().Where(f => f.UserId == userId).ToListAsync(ct)).OrderBy(f => f.CreatedAt).ToList();

        var blocks = await db.TrainingMesocycles.AsNoTracking().Where(m => planIds.Contains(m.PlanId)).ToListAsync(ct);
        var reviewRequests = await db.PlanReviewRequests.AsNoTracking().Where(r => r.UserId == userId).ToListAsync(ct);
        var reviewIds = reviewRequests.Select(r => r.Id).ToList();
        // The internal audit lines of the team are not part of the conversation, and the person never learns who answered.
        var messages = await db.PlanReviewMessages.AsNoTracking()
            .Where(m => reviewIds.Contains(m.RequestId) && m.Author != PlanReviewAuthors.System).ToListAsync(ct);
        var notificationDevices = await db.DeviceTokens.AsNoTracking().Where(d => d.UserId == userId).ToListAsync(ct);
        var events = await db.GrowthEvents.AsNoTracking().Where(e => e.UserId == userId).ToListAsync(ct);
        var code = await db.ReferralCodes.AsNoTracking().Where(c => c.UserId == userId).Select(c => c.Code).FirstOrDefaultAsync(ct);
        // Other people stay anonymous: only the dates and outcome of the invitations this account is part of.
        var invitations = await db.ReferralRelationships.AsNoTracking()
            .Where(r => r.ReferrerUserId == userId || r.ReferredUserId == userId).ToListAsync(ct);
        var attribution = await db.CampaignAttributions.AsNoTracking().Where(a => a.UserId == userId).ToListAsync(ct);
        var campaignIds = attribution.Select(a => a.CampaignId).ToList();
        var campaigns = await db.MarketingCampaigns.AsNoTracking().Where(c => campaignIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Slug }).ToDictionaryAsync(c => c.Id, c => c.Slug, ct);
        var waitlistEmail = Trazo.Infrastructure.Waitlist.WaitlistService.Normalize(user.Email);
        var waitlist = await db.WaitlistEntries.AsNoTracking().Where(w => w.Email == waitlistEmail).ToListAsync(ct);
        var invited = invitations.FirstOrDefault(r => r.ReferredUserId == userId);

        var body = await db.BodyProfiles.AsNoTracking().FirstOrDefaultAsync(b => b.UserId == userId, ct);
        var painHolds = (await db.PainHolds.AsNoTracking().Where(h => h.UserId == userId).ToListAsync(ct)).OrderBy(h => h.OpenedAt).ToList();
        var activities = (await db.CardioActivities.AsNoTracking().Where(a => a.UserId == userId).ToListAsync(ct)).OrderBy(a => a.Date).ToList();

        var imported = (await db.ImportedWorkouts.AsNoTracking().Include(w => w.Sets).Where(w => w.UserId == userId).ToListAsync(ct)).OrderBy(w => w.PerformedAt).ToList();

        var notes = await db.ExerciseNotes.AsNoTracking().Where(n => n.UserId == userId).OrderBy(n => n.ExerciseId).ToListAsync(ct);

        return new AccountExport(
            clock.GetUtcNow(), "2",
            new ExportAccount(user.Id, user.Email, user.DisplayName, user.Role, user.EmailVerifiedAt, user.PasswordHash is not null,
                user.GoogleSubject is not null, user.TwoFactorEnabled, user.TimeZoneId, user.CreatedAt, user.LastLoginAt,
                user.HealthConsentAt, user.HealthConsentWithdrawnAt, user.Language, user.ResearchConsent),
            plans.Select(p => new ExportPlan(
                p.Id, p.Status.ToString(), p.DeclaredGoal, p.DeclaredExperience, p.Split, p.StartDate, p.TotalWeeks, p.TrainingDays, p.MaxSessionMinutes,
                p.AvailableEquipment, p.ExcludedExerciseIds, p.Limitations, p.IncludeDeloadPhases, p.DeloadEveryTrainingWeeks,
                p.MacrocycleName, p.MacrocycleNotes, p.CreatedAt,
                p.Phases.OrderBy(x => x.SequenceNumber).Select(x => new ExportPhase(x.SequenceNumber, x.Name, x.PhaseType, x.StartDate, x.EndDate, x.Objective)).ToList(),
                sessions.Where(s => s.PlanId == p.Id).Select(s => new ExportSession(
                    s.Id, s.WeekNumber, s.Date, s.Title, s.Status.ToString(), s.EstimatedDurationMinutes, ParseJson(s.PrescriptionJson))).ToList(),
                p.MusclePriorities, p.ArchiveReason?.ToString(), p.Origin.ToString(), p.SchedulingMode.ToString(),
                p.GenerationStrategyJson is { } strategy ? ParseJson(strategy) : null,
                (p.Origin == TrainingPlanOrigin.Generated ? ObjectiveDeclaration.Declared : p.ObjectiveDeclaration).ToString(), p.PriorityLifts))
                .ToList(),
            logs.Select(l => new ExportWorkoutLog(
                l.Id, l.PlanId, l.PlannedSessionId, l.LoggedAt, l.Outcome.ToString(), l.NonCompletionReason, l.Recovery, l.SessionRpe,
                l.PainReported, l.Notes,
                l.Sets.OrderBy(s => s.ExerciseId, StringComparer.Ordinal).ThenBy(s => s.SetNumber).ThenBy(s => s.SegmentIndex)
                    .Select(s => new ExportSet(s.ExerciseId, s.SetNumber, s.WeightKg, s.Repetitions, s.Rir, s.Completed, s.SkippedReason, s.PainReported, s.SegmentIndex)).ToList(),
                l.PerformedAt, l.PerformedOn, l.ExerciseFeedbackJson is { } answers ? ParseJson(answers) : null,
                l.MuscleFeedbackJson is { } muscleAnswers ? ParseJson(muscleAnswers) : null,
                l.LoadAnswersJson is { } loadAnswers ? ParseJson(loadAnswers) : null))
                .ToList(),
            adaptations.Select(a => new ExportAdaptation(a.PlanId, a.WorkoutLogId, a.Kind, a.ExerciseIds, a.SessionsChanged, a.Explanation, a.AppliedAt)).ToList(),
            subscriptions.Select(s => new ExportSubscription(
                s.Source, s.ProductId, s.Status.ToString(), s.StartedAt, s.ExpiresAt, s.AutoRenewing, s.LatestOrderId, s.IsTestPurchase)).ToList(),
            devices.Select(d => new ExportDevice(d.DeviceName, d.CreatedAt, d.ExpiresAt, d.RevokedAt)).ToList(),
            premiumGrants.Select(g => new ExportPremiumGrant(g.Kind, g.Days, g.Status, g.GrantedAt, g.StartsAt, g.EndsAt)).ToList(),
            decisions.Select(d => new ExportLongitudinalDecision(
                d.PlanId, d.MesocycleSequence, d.Muscle, d.Action, d.BaselineSets, d.PreviousSets, d.ProposedSets,
                d.AnalyzedFromPeriod, d.AnalyzedToPeriod, d.Reason, d.PolicyVersion, d.CreatedAt)).ToList(),
            observations.Select(o => new ExportMuscleObservation(
                o.PlanId, o.Period, o.Muscle, o.Quality, o.Reason, o.PrescribedSets, o.PerformedSets, o.Exposures, o.PerformanceChangePercent,
                o.FatigueSignals, o.PainSessions)).ToList(),
            proposals.Select(p => new ExportFrequencyProposal(
                p.PlanId, p.Kind, p.Status, p.FromDays, p.ToDays, p.WeeksAnalysed, p.LowWeeks, p.Reason, p.PolicyVersion, p.CreatedAt, p.DecidedAt)).ToList(),
            SessionAdjustments: adjustments.Select(a => new ExportSessionAdjustment(a.PlanId, a.SessionTitle, a.AdjustmentJson, a.UpdatedAt)).ToList(),
            Feedback: feedback.Select(f => new ExportFeedback(f.CreatedAt, f.Category, f.Message, f.Screen, f.AppVersion, f.Device)).ToList(),
            Blocks: blocks.OrderBy(b => b.PlanId).ThenBy(b => b.Sequence).Select(b => new ExportBlock(
                b.PlanId, b.Sequence, b.PhaseType, b.IsDeload, b.StartWeek, b.Weeks, b.CreatedAt, b.EngineVersion,
                b.GenerationSnapshotJson is { } snapshot ? ParseJson(snapshot) : null,
                b.RegenerationsJson is { } regenerated ? ParseJson(regenerated) : null)).ToList(),
            Reviews: reviewRequests.OrderBy(r => r.CreatedAt).Select(r => new ExportReview(
                r.PlanId, r.Status.ToString(), r.CreatedAt, r.ReviewedAt,
                messages.Where(m => m.RequestId == r.Id).OrderBy(m => m.CreatedAt)
                    .Select(m => new ExportReviewMessage(m.Author, m.Body, m.CreatedAt)).ToList())).ToList(),
            NotificationDevices: notificationDevices.OrderBy(d => d.CreatedAt)
                .Select(d => new ExportNotificationDevice(d.Platform, d.CreatedAt, d.LastSeenAt)).ToList(),
            ProductEvents: events.OrderBy(e => e.OccurredAt)
                .Select(e => new ExportProductEvent(e.Name, e.OccurredAt, e.Channel, e.Plan, e.AppVersion)).ToList(),
            Referrals: new ExportReferrals(
                code,
                invited is null ? null : new ExportInvitation(invited.AttributedAt, invited.Status, invited.Code, invited.Source, invited.RewardDays),
                invitations.Where(r => r.ReferrerUserId == userId).OrderBy(r => r.AttributedAt)
                    .Select(r => new ExportInvitation(r.AttributedAt, r.Status, null, null, r.RewardDays)).ToList()),
            Campaign: attribution.Select(a => new ExportCampaign(campaigns.GetValueOrDefault(a.CampaignId), a.Source, a.AttributedAt)).ToList(),
            Waitlist: waitlist.Select(w => new ExportWaitlist(w.Language, w.CreatedAt, w.ConsentAt, w.ConfirmedAt, w.InvitedAt)).ToList(),
            BodyData: body is null ? null : new ExportBodyData(body.WeightKg, body.HeightCm, body.Sex, body.BirthYear, body.UpdatedAt),
            Activities: activities.Select(a => new ExportActivity(a.Date, a.Kind, a.Minutes, a.DistanceMeters, a.AverageWatts, a.Stroke, a.Hard, a.BikeType)).ToList(),
            PainHolds: painHolds.Select(h => new ExportPainHold(h.ExerciseId, h.OpenedAt, h.ResolvedAt)).ToList(),
            ImportedWorkouts: imported.Select(w => new ExportImportedWorkout(w.Source, w.Title, w.PerformedAt, w.ImportedAt,
                w.Sets.OrderBy(s => s.Position).Select(s => new ExportImportedSet(s.ExerciseName, s.ExerciseId, s.SetNumber, s.WeightKg, s.Repetitions, s.Rir)).ToList())).ToList(),
            ExerciseNotes: notes.Select(n => new ExportExerciseNote(n.ExerciseId, n.Text, n.UpdatedAt)).ToList(),
            EngineFacts: engineFacts.Select(f => new ExportEngineFact(f.PlanId, f.SessionId, f.ExerciseId, f.Origin, f.RecordedAt, f.EngineVersion, f.Truncated, ParseJson(f.FactsJson))).ToList(),
            EngineAuditPseudonym: await db.EngineAuditActors.AsNoTracking().Where(x => x.UserId == userId).Select(x => x.AuditActorId).SingleOrDefaultAsync(ct),
            Community: await ExportCommunityAsync(userId, ct));
    }

    /// <summary>The account's own part of Community; null when it has none.</summary>
    private async Task<ExportCommunity?> ExportCommunityAsync(Guid userId, CancellationToken ct)
    {
        var profile = await db.CommunityProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        var memberships = await db.CommunityMemberships.AsNoTracking().Where(m => m.UserId == userId).ToListAsync(ct);
        var groupIds = memberships.Select(m => m.GroupId).ToList();
        var names = await db.CommunityGroups.AsNoTracking().Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Name, ct);
        var mine = memberships.Select(m => m.Id).ToList();
        var given = await db.CommunityKudos.AsNoTracking().Where(k => mine.Contains(k.FromMembershipId)).Select(k => k.CreatedAt).ToListAsync(ct);
        var received = await db.CommunityKudos.CountAsync(k => mine.Contains(k.TargetMembershipId), ct);
        var blocks = await db.CommunityBlocks.AsNoTracking().Where(b => b.BlockerUserId == userId).ToListAsync(ct);
        var reports = await db.CommunityReports.AsNoTracking().Where(r => r.ReporterUserId == userId).ToListAsync(ct);
        var created = await db.CommunityInvites.AsNoTracking().Where(i => i.CreatedByUserId == userId).Select(i => i.CreatedAt).ToListAsync(ct);
        var used = await db.CommunityInvites.AsNoTracking().Where(i => i.UsedByUserId == userId && i.UsedAt != null).Select(i => i.UsedAt!.Value).ToListAsync(ct);
        var removed = await db.CommunityBans.AsNoTracking().Where(b => b.UserId == userId).Select(b => b.CreatedAt).ToListAsync(ct);
        var challenges = await (from e in db.CommunityGlobalEntries.AsNoTracking()
                                join c in db.CommunityGlobalChallenges on e.ChallengeId equals c.Id
                                where e.UserId == userId
                                select new ExportCommunityChallenge(c.TitleEs, e.JoinedAt, e.Level, e.AchievedAt)).ToListAsync(ct);
        if (profile is null && memberships.Count == 0 && reports.Count == 0 && removed.Count == 0 && challenges.Count == 0) return null;
        return new ExportCommunity(
            profile?.AcceptedAt, profile?.NotifyKudos ?? true, profile?.NotifyMembers ?? true, profile?.NotifyChallenges ?? true, profile?.SuspendedAt,
            memberships.Select(m => new ExportCommunityGroup(names.GetValueOrDefault(m.GroupId, ""), m.Alias, m.Role, m.JoinedAt, m.SharingSince, m.Muted, m.SharingDetailSince)).ToList(),
            given, received, blocks.Select(b => new ExportCommunityBlock(b.Label, b.CreatedAt)).ToList(),
            reports.Select(r => new ExportCommunityReport(r.GroupName, r.Alias, r.Reason, r.CreatedAt)).ToList(), created, used, removed, challenges);
    }

    private static JsonElement ParseJson(string json)
    {
        try { using var document = JsonDocument.Parse(json); return document.RootElement.Clone(); }
        catch (JsonException) { return JsonSerializer.SerializeToElement(json); }
    }
}

// The export contains the user's own data only. It never contains password hashes, the authenticator key, recovery codes,
// refresh or action tokens, or Google Play purchase tokens.
/// <summary>A pain hold: what it was about (null for a whole session), when it started and when the person closed it.</summary>
/// <summary>What the engine recorded when it placed an exercise (F13.5): the session and exercise, where and when it was recorded, and the facts as stored.</summary>
public sealed record ExportEngineFact(
    Guid PlanId, Guid SessionId, string ExerciseId, string Origin, DateTimeOffset RecordedAt, string EngineVersion, bool Truncated, JsonElement? Facts);
public sealed record ExportPainHold(string? ExerciseId, DateTimeOffset OpenedAt, DateTimeOffset? ResolvedAt);

public sealed record AccountExport(
    DateTimeOffset GeneratedAt, string Version, ExportAccount Account, IReadOnlyList<ExportPlan> Plans,
    IReadOnlyList<ExportWorkoutLog> WorkoutLogs, IReadOnlyList<ExportAdaptation> Adaptations,
    IReadOnlyList<ExportSubscription> Subscriptions, IReadOnlyList<ExportDevice> Devices,
    IReadOnlyList<ExportPremiumGrant> PremiumGrants,
    IReadOnlyList<ExportLongitudinalDecision>? LongitudinalDecisions = null,
    IReadOnlyList<ExportMuscleObservation>? MuscleObservations = null,
    IReadOnlyList<ExportFrequencyProposal>? FrequencyProposals = null,
    IReadOnlyList<ExportSessionAdjustment>? SessionAdjustments = null,
    IReadOnlyList<ExportFeedback>? Feedback = null,
    IReadOnlyList<ExportBlock>? Blocks = null,
    IReadOnlyList<ExportReview>? Reviews = null,
    IReadOnlyList<ExportNotificationDevice>? NotificationDevices = null,
    IReadOnlyList<ExportProductEvent>? ProductEvents = null,
    ExportReferrals? Referrals = null,
    IReadOnlyList<ExportCampaign>? Campaign = null,
    IReadOnlyList<ExportWaitlist>? Waitlist = null,
    ExportBodyData? BodyData = null,
    IReadOnlyList<ExportActivity>? Activities = null,
    IReadOnlyList<ExportPainHold>? PainHolds = null,
    IReadOnlyList<ExportEngineFact>? EngineFacts = null,
    string? EngineAuditPseudonym = null,
    IReadOnlyList<ExportImportedWorkout>? ImportedWorkouts = null,
    ExportCommunity? Community = null,
    IReadOnlyList<ExportExerciseNote>? ExerciseNotes = null);

/// <summary>What the account wrote and chose in Community. Nobody else is identified.</summary>
public sealed record ExportCommunity(
    DateTimeOffset? RulesAcceptedAt, bool NotifyKudos, bool NotifyMembers, bool NotifyChallenges, DateTimeOffset? SuspendedAt,
    IReadOnlyList<ExportCommunityGroup> Groups, IReadOnlyList<DateTimeOffset> KudosGiven, int KudosReceived, IReadOnlyList<ExportCommunityBlock> Blocks,
    IReadOnlyList<ExportCommunityReport> Reports, IReadOnlyList<DateTimeOffset> InvitationsCreated, IReadOnlyList<DateTimeOffset> InvitationsUsed,
    IReadOnlyList<DateTimeOffset> RemovedFromGroups, IReadOnlyList<ExportCommunityChallenge> Challenges);
public sealed record ExportCommunityChallenge(string Challenge, DateTimeOffset JoinedAt, int Level, DateTimeOffset? AchievedAt);
public sealed record ExportCommunityGroup(string Group, string Alias, string Role, DateTimeOffset JoinedAt, DateTimeOffset? SharingSince, bool Muted, DateTimeOffset? SharingDetailSince);
public sealed record ExportCommunityBlock(string Alias, DateTimeOffset At);
public sealed record ExportCommunityReport(string Group, string? Alias, string Reason, DateTimeOffset At);

public sealed record ExportExerciseNote(string ExerciseId, string Text, DateTimeOffset UpdatedAt);
public sealed record ExportBodyData(decimal WeightKg, int? HeightCm, string? Sex, int? BirthYear, DateTimeOffset UpdatedAt);
public sealed record ExportActivity(DateOnly Date, string Kind, int Minutes, int? DistanceMeters, int? AverageWatts, string? Stroke, bool Hard, string? BikeType = null);

public sealed record ExportImportedSet(string ExerciseName, string? ExerciseId, int SetNumber, decimal? WeightKg, int Repetitions, decimal? Rir);
public sealed record ExportImportedWorkout(string Source, string Title, DateTimeOffset PerformedAt, DateTimeOffset ImportedAt, IReadOnlyList<ExportImportedSet> Sets);

public sealed record ExportBlock(
    Guid PlanId, int Sequence, string Type, bool IsDeload, int StartWeek, int Weeks, DateTimeOffset CreatedAt, string? EngineVersion,
    JsonElement? GeneratedFrom, JsonElement? Regenerations = null);
public sealed record ExportReview(Guid PlanId, string Status, DateTimeOffset RequestedAt, DateTimeOffset? ReviewedAt, IReadOnlyList<ExportReviewMessage> Messages);
/// <summary>Author is "user" or "staff".</summary>
public sealed record ExportReviewMessage(string Author, string Text, DateTimeOffset SentAt);
public sealed record ExportNotificationDevice(string Platform, DateTimeOffset RegisteredAt, DateTimeOffset LastSeenAt);
public sealed record ExportProductEvent(string Name, DateTimeOffset OccurredAt, string? Channel, string? Plan, string? AppVersion);
public sealed record ExportReferrals(string? MyCode, ExportInvitation? InvitedBy, IReadOnlyList<ExportInvitation> MyInvitations);
public sealed record ExportInvitation(DateTimeOffset At, string Status, string? Code, string? Source, int? RewardDays);
public sealed record ExportCampaign(string? Campaign, string Source, DateTimeOffset At);
public sealed record ExportWaitlist(string Language, DateTimeOffset JoinedAt, DateTimeOffset ConsentAt, DateTimeOffset? ConfirmedAt, DateTimeOffset? InvitedAt);

public sealed record ExportFeedback(DateTimeOffset CreatedAt, string Category, string Message, string? Screen, string? AppVersion, string? Device);

public sealed record ExportSessionAdjustment(Guid PlanId, string SessionTitle, string AdjustmentJson, DateTimeOffset UpdatedAt);

public sealed record ExportFrequencyProposal(
    Guid PlanId, string Kind, string Status, string FromDays, string ToDays, int WeeksAnalysed, int LowWeeks, string Reason,
    string PolicyVersion, DateTimeOffset CreatedAt, DateTimeOffset? DecidedAt);

public sealed record ExportLongitudinalDecision(
    Guid PlanId, int MesocycleSequence, string Muscle, string Action, decimal BaselineSets, decimal PreviousSets, decimal ProposedSets,
    int AnalyzedFromPeriod, int AnalyzedToPeriod, string Reason, string PolicyVersion, DateTimeOffset CreatedAt);

public sealed record ExportMuscleObservation(
    Guid PlanId, int Period, string Muscle, string Quality, string? Reason, decimal PrescribedSets, decimal PerformedSets, int Exposures,
    decimal? PerformanceChangePercent, int FatigueSignals, int PainSessions);

public sealed record ExportPremiumGrant(string Kind, int Days, string Status, DateTimeOffset GrantedAt, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt);

public sealed record ExportAccount(
    Guid Id, string Email, string DisplayName, string Role, DateTimeOffset? EmailVerifiedAt, bool HasPassword, bool GoogleLinked,
    bool TwoFactorEnabled, string? TimeZone, DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt,
    DateTimeOffset? HealthConsentAt = null, DateTimeOffset? HealthConsentWithdrawnAt = null,
    string? Language = null, bool ResearchConsent = false);

public sealed record ExportPlan(
    Guid Id, string Status, string? Goal, string? Experience, string Split, DateOnly StartDate, int TotalWeeks, string[] TrainingDays,
    int MaxSessionMinutes, string[] AvailableEquipment, string[] ExcludedExerciseIds, string[] Limitations, bool IncludeDeloadPhases,
    int DeloadEveryTrainingWeeks, string MacrocycleName, string MacrocycleNotes, DateTimeOffset CreatedAt,
    IReadOnlyList<ExportPhase> Phases, IReadOnlyList<ExportSession> Sessions, string[]? MusclePriorities = null,
    string? ArchiveReason = null, string? Origin = null, string? Scheduling = null, JsonElement? Strategy = null, string? ObjectiveDeclaration = null,
    string[]? PriorityLifts = null);

public sealed record ExportPhase(int Sequence, string Name, string Type, DateOnly? StartDate, DateOnly? EndDate, string Objective);
public sealed record ExportSession(Guid Id, int Week, DateOnly? Date, string Title, string Status, int EstimatedDurationMinutes, JsonElement Prescription);

public sealed record ExportWorkoutLog(
    Guid Id, Guid PlanId, Guid SessionId, DateTimeOffset LoggedAt, string Outcome, string NonCompletionReason, string Recovery,
    decimal? SessionRpe, bool PainReported, string? Notes, IReadOnlyList<ExportSet> Sets,
    DateTimeOffset? PerformedAt = null, DateOnly? PerformedOn = null, JsonElement? ExerciseAnswers = null, JsonElement? MuscleAnswers = null,
    JsonElement? LoadAnswers = null);

public sealed record ExportSet(string ExerciseId, int SetNumber, decimal? WeightKg, int? Repetitions, decimal? Rir, bool Completed, string? SkippedReason, bool PainReported, int Segment = 0);
public sealed record ExportAdaptation(Guid PlanId, Guid? WorkoutLogId, string Kind, string[] ExerciseIds, int SessionsChanged, string Explanation, DateTimeOffset AppliedAt);
public sealed record ExportSubscription(string Source, string ProductId, string Status, DateTimeOffset StartedAt, DateTimeOffset ExpiresAt, bool AutoRenewing, string? LatestOrderId, bool IsTestPurchase);
public sealed record ExportDevice(string? DeviceName, DateTimeOffset SignedInAt, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt);

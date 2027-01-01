using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Training;
using Trazo.Domain.Identity;

namespace Trazo.Infrastructure.Persistence;

/// <summary>
/// Database context for TRAZO. The database is intentionally independent from DietoExpress.
/// </summary>
public sealed class TrazoDbContext(DbContextOptions<TrazoDbContext> options) : DbContext(options)
{
    public DbSet<ExerciseCatalogItem> ExerciseCatalog => Set<ExerciseCatalogItem>();
    public DbSet<ExerciseCatalogTranslation> ExerciseCatalogTranslations => Set<ExerciseCatalogTranslation>();
    public DbSet<TrazoUser> Users => Set<TrazoUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuthChallenge> AuthChallenges => Set<AuthChallenge>();
    public DbSet<AuthRecoveryCode> AuthRecoveryCodes => Set<AuthRecoveryCode>();
    public DbSet<EmailActionToken> EmailActionTokens => Set<EmailActionToken>();
    public DbSet<Trazo.Domain.Billing.Subscription> Subscriptions => Set<Trazo.Domain.Billing.Subscription>();
    public DbSet<Trazo.Domain.Planning.TrainingPlan> TrainingPlans => Set<Trazo.Domain.Planning.TrainingPlan>();
    public DbSet<Trazo.Domain.Planning.TrainingPlanPhase> TrainingPlanPhases => Set<Trazo.Domain.Planning.TrainingPlanPhase>();
    public DbSet<Trazo.Domain.Planning.TrainingMesocycle> TrainingMesocycles => Set<Trazo.Domain.Planning.TrainingMesocycle>();
    public DbSet<Trazo.Domain.Planning.PlannedSession> PlannedSessions => Set<Trazo.Domain.Planning.PlannedSession>();
    public DbSet<Trazo.Domain.Planning.WorkoutLog> WorkoutLogs => Set<Trazo.Domain.Planning.WorkoutLog>();
    public DbSet<Trazo.Domain.Planning.WorkoutSetLog> WorkoutSetLogs => Set<Trazo.Domain.Planning.WorkoutSetLog>();
    public DbSet<Trazo.Domain.Planning.PlanAdaptation> PlanAdaptations => Set<Trazo.Domain.Planning.PlanAdaptation>();
    public DbSet<Trazo.Domain.Planning.PlanEngineFact> PlanEngineFacts => Set<Trazo.Domain.Planning.PlanEngineFact>();
    public DbSet<Trazo.Domain.Planning.PlanSessionAdjustment> PlanSessionAdjustments => Set<Trazo.Domain.Planning.PlanSessionAdjustment>();
    public DbSet<Trazo.Domain.Planning.MuscleWeekObservation> MuscleWeekObservations => Set<Trazo.Domain.Planning.MuscleWeekObservation>();
    public DbSet<Trazo.Domain.Planning.LongitudinalDecision> LongitudinalDecisions => Set<Trazo.Domain.Planning.LongitudinalDecision>();
    public DbSet<Trazo.Domain.Planning.EngineResearchObservation> EngineResearchObservations => Set<Trazo.Domain.Planning.EngineResearchObservation>();
    public DbSet<Trazo.Domain.Planning.EngineResearchDecision> EngineResearchDecisions => Set<Trazo.Domain.Planning.EngineResearchDecision>();
    public DbSet<Trazo.Domain.Planning.FrequencyProposal> FrequencyProposals => Set<Trazo.Domain.Planning.FrequencyProposal>();
    public DbSet<Trazo.Domain.Planning.PlanReviewRequest> PlanReviewRequests => Set<Trazo.Domain.Planning.PlanReviewRequest>();
    public DbSet<Trazo.Domain.Planning.PlanReviewMessage> PlanReviewMessages => Set<Trazo.Domain.Planning.PlanReviewMessage>();
    public DbSet<Trazo.Domain.Settings.AppSetting> AppSettings => Set<Trazo.Domain.Settings.AppSetting>();
    public DbSet<Trazo.Domain.Push.DeviceToken> DeviceTokens => Set<Trazo.Domain.Push.DeviceToken>();
    public DbSet<Trazo.Domain.Community.CommunityProfile> CommunityProfiles => Set<Trazo.Domain.Community.CommunityProfile>();
    public DbSet<Trazo.Domain.Community.CommunityGroup> CommunityGroups => Set<Trazo.Domain.Community.CommunityGroup>();
    public DbSet<Trazo.Domain.Community.CommunityMembership> CommunityMemberships => Set<Trazo.Domain.Community.CommunityMembership>();
    public DbSet<Trazo.Domain.Community.CommunityInvite> CommunityInvites => Set<Trazo.Domain.Community.CommunityInvite>();
    public DbSet<Trazo.Domain.Community.CommunityBan> CommunityBans => Set<Trazo.Domain.Community.CommunityBan>();
    public DbSet<Trazo.Domain.Community.CommunityKudos> CommunityKudos => Set<Trazo.Domain.Community.CommunityKudos>();
    public DbSet<Trazo.Domain.Community.CommunityBlock> CommunityBlocks => Set<Trazo.Domain.Community.CommunityBlock>();
    public DbSet<Trazo.Domain.Community.CommunityReport> CommunityReports => Set<Trazo.Domain.Community.CommunityReport>();
    public DbSet<Trazo.Domain.Community.CommunityChallenge> CommunityChallenges => Set<Trazo.Domain.Community.CommunityChallenge>();
    public DbSet<Trazo.Domain.Community.CommunityGlobalChallenge> CommunityGlobalChallenges => Set<Trazo.Domain.Community.CommunityGlobalChallenge>();
    public DbSet<Trazo.Domain.Community.CommunityGlobalEntry> CommunityGlobalEntries => Set<Trazo.Domain.Community.CommunityGlobalEntry>();
    public DbSet<Trazo.Domain.Waitlist.WaitlistEntry> WaitlistEntries => Set<Trazo.Domain.Waitlist.WaitlistEntry>();
    public DbSet<Trazo.Domain.Support.ErrorTicket> ErrorTickets => Set<Trazo.Domain.Support.ErrorTicket>();
    public DbSet<Trazo.Domain.Support.ErrorReportOutboxItem> ErrorReportOutbox => Set<Trazo.Domain.Support.ErrorReportOutboxItem>();
    public DbSet<Trazo.Domain.Energy.BodyProfile> BodyProfiles => Set<Trazo.Domain.Energy.BodyProfile>();
    public DbSet<Trazo.Domain.Energy.CardioActivity> CardioActivities => Set<Trazo.Domain.Energy.CardioActivity>();
    public DbSet<Trazo.Domain.Planning.ImportedWorkout> ImportedWorkouts => Set<Trazo.Domain.Planning.ImportedWorkout>();
    public DbSet<Trazo.Domain.Planning.ImportedSet> ImportedSets => Set<Trazo.Domain.Planning.ImportedSet>();
    public DbSet<Trazo.Domain.Planning.ExerciseNote> ExerciseNotes => Set<Trazo.Domain.Planning.ExerciseNote>();
    public DbSet<Trazo.Domain.Support.FeedbackEntry> FeedbackEntries => Set<Trazo.Domain.Support.FeedbackEntry>();
    public DbSet<Trazo.Domain.Analytics.PaywallView> PaywallViews => Set<Trazo.Domain.Analytics.PaywallView>();

    public DbSet<Trazo.Domain.Growth.PremiumGrant> PremiumGrants => Set<Trazo.Domain.Growth.PremiumGrant>();
    public DbSet<Trazo.Domain.Growth.ReferralCode> ReferralCodes => Set<Trazo.Domain.Growth.ReferralCode>();
    public DbSet<Trazo.Domain.Growth.ReferralRelationship> ReferralRelationships => Set<Trazo.Domain.Growth.ReferralRelationship>();
    public DbSet<Trazo.Domain.Growth.GrowthEvent> GrowthEvents => Set<Trazo.Domain.Growth.GrowthEvent>();

    public DbSet<Trazo.Domain.Marketing.MarketingCampaign> MarketingCampaigns => Set<Trazo.Domain.Marketing.MarketingCampaign>();
    public DbSet<Trazo.Domain.Marketing.CampaignAttribution> CampaignAttributions => Set<Trazo.Domain.Marketing.CampaignAttribution>();
    public DbSet<Trazo.Domain.Marketing.CampaignDailyStat> CampaignDailyStats => Set<Trazo.Domain.Marketing.CampaignDailyStat>();
    public DbSet<Trazo.Domain.Marketing.CampaignSpend> CampaignSpends => Set<Trazo.Domain.Marketing.CampaignSpend>();
    public DbSet<Trazo.Domain.Marketing.StoreDownloads> StoreDownloads => Set<Trazo.Domain.Marketing.StoreDownloads>();

    public DbSet<Trazo.Domain.Planning.PainHold> PainHolds => Set<Trazo.Domain.Planning.PainHold>();
    public DbSet<Trazo.Domain.Fiscal.FiscalEntry> FiscalEntries => Set<Trazo.Domain.Fiscal.FiscalEntry>();
    public DbSet<Trazo.Domain.Fiscal.FiscalClosure> FiscalClosures => Set<Trazo.Domain.Fiscal.FiscalClosure>();
    public DbSet<Trazo.Domain.Fiscal.FiscalAuditEntry> FiscalAudit => Set<Trazo.Domain.Fiscal.FiscalAuditEntry>();

    public DbSet<Trazo.Domain.Engine.EngineContributionSet> EngineContributionSets => Set<Trazo.Domain.Engine.EngineContributionSet>();
    public DbSet<Trazo.Domain.Engine.EnginePriorityModel> EnginePriorityModels => Set<Trazo.Domain.Engine.EnginePriorityModel>();
    public DbSet<Trazo.Domain.Engine.EngineSelectionRule> EngineSelectionRules => Set<Trazo.Domain.Engine.EngineSelectionRule>();
    public DbSet<Trazo.Domain.Engine.EngineConfigRow> EngineConfigs => Set<Trazo.Domain.Engine.EngineConfigRow>();
    public DbSet<Trazo.Domain.Engine.EngineActivation> EngineActivations => Set<Trazo.Domain.Engine.EngineActivation>();
    public DbSet<Trazo.Domain.Engine.EngineAuditEvent> EngineAuditEvents => Set<Trazo.Domain.Engine.EngineAuditEvent>();
    public DbSet<Trazo.Domain.Engine.EngineAuditActor> EngineAuditActors => Set<Trazo.Domain.Engine.EngineAuditActor>();

    // Marking a property as a concurrency token only makes EF compare it; it never advances it. The counter of a planned session is advanced here,
    // in the one place every save goes through (every SaveChanges overload ends in one of these two), so no write
    // path can modify a session without bumping it, and nothing has to remember to do it.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AdvanceSessionVersions();
        RejectEngineConfigChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AdvanceSessionVersions();
        RejectEngineConfigChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// The engine configuration is append-only: rows are added and never changed or removed. This stops it in the application for every
    /// provider; on PostgreSQL the same rule is also enforced by triggers, so a statement outside the application cannot break it either.
    /// </summary>
    private void RejectEngineConfigChanges()
    {
        ChangeTracker.DetectChanges();
        var changed = ChangeTracker.Entries().FirstOrDefault(e => e.State is EntityState.Modified or EntityState.Deleted && e.Entity is
            Trazo.Domain.Engine.EngineContributionSet or Trazo.Domain.Engine.EnginePriorityModel or Trazo.Domain.Engine.EngineSelectionRule
            or Trazo.Domain.Engine.EngineConfigRow or Trazo.Domain.Engine.EngineActivation or Trazo.Domain.Engine.EngineAuditEvent);
        if (changed is not null)
            throw new InvalidOperationException($"The engine configuration is append-only: a {changed.Entity.GetType().Name} cannot be {changed.State.ToString().ToLowerInvariant()}.");
    }

    private void AdvanceSessionVersions()
    {
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries<Trazo.Domain.Planning.PlannedSession>().Where(e => e.State == EntityState.Modified))
        {
            var version = entry.Property(s => s.Version);
            // The next value is derived from the one EF will compare against (the one read from the database), never from the current value, so
            // saving twice with the same instance, or a value assigned by mistake, cannot skip or repeat a number.
            version.CurrentValue = version.OriginalValue + 1;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TrazoDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}

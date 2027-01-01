using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Trazo.Infrastructure.Persistence;
using Trazo.Domain.Identity;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

[DbContext(typeof(TrazoDbContext))]
public sealed class TrazoDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.0");

        modelBuilder.Entity("Trazo.Domain.Identity.TrazoUser", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Email").IsRequired().HasMaxLength(320).HasColumnType("character varying(320)");
            b.Property<string>("NormalizedEmail").IsRequired().HasMaxLength(320).HasColumnType("character varying(320)");
            b.Property<string>("DisplayName").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<DateTimeOffset?>("EmailVerifiedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("PasswordHash").HasMaxLength(512).HasColumnType("character varying(512)");
            b.Property<string>("GoogleSubject").HasMaxLength(255).HasColumnType("character varying(255)");
            b.Property<string>("Role").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<bool>("TwoFactorEnabled").HasColumnType("boolean");
            b.Property<int>("SessionVersion").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(0);
            b.Property<string>("ProtectedAuthenticatorKey").HasMaxLength(1024).HasColumnType("character varying(1024)");
            b.Property<long?>("LastTotpStep").HasColumnType("bigint");
            b.Property<int>("FailedLoginAttempts").HasColumnType("integer");
            b.Property<DateTimeOffset?>("LockoutEnd").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("LastLoginAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("DisabledAt").HasColumnType("timestamp with time zone");
            b.Property<string>("TimeZoneId").HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<string>("Language").HasMaxLength(5).HasColumnType("character varying(5)");
            b.Property<bool>("ResearchConsent").ValueGeneratedOnAdd().HasColumnType("boolean").HasDefaultValue(false);
            b.Property<DateTimeOffset?>("HealthConsentAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("HealthConsentWithdrawnAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("NormalizedEmail").IsUnique();
            b.HasIndex("GoogleSubject").IsUnique();
            b.HasIndex("Role");
            b.ToTable("users", t => t.HasCheckConstraint("CK_users_role", "\"Role\" IN ('user', 'admin', 'accountant', 'commercial', 'superadmin')"));
        });

        modelBuilder.Entity("Trazo.Domain.Identity.EmailActionToken", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("TokenHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<string>("Purpose").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("ConsumedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("TokenHash").IsUnique();
            b.HasIndex("UserId", "Purpose", "ExpiresAt");
            b.ToTable("email_action_tokens");
        });

        modelBuilder.Entity("Trazo.Domain.Push.DeviceToken", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("Token").IsRequired().HasMaxLength(1024).HasColumnType("character varying(1024)");
            b.Property<string>("Platform").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("LastSeenAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Token").IsUnique();
            b.HasIndex("UserId");
            b.ToTable("device_tokens");
        });
        modelBuilder.Entity("Trazo.Domain.Push.DeviceToken", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Waitlist.WaitlistEntry", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Email").IsRequired().HasMaxLength(254).HasColumnType("character varying(254)");
            b.Property<string>("Language").IsRequired().HasMaxLength(2).HasColumnType("character varying(2)");
            b.Property<DateTimeOffset>("ConsentAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("ConfirmedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("ConfirmTokenHash").HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset?>("ConfirmTokenExpiresAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("InvitedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Email").IsUnique();
            b.HasIndex("CreatedAt");
            b.HasIndex("ConfirmTokenHash");
            b.ToTable("waitlist_entries");
        });

        modelBuilder.Entity("Trazo.Domain.Analytics.PaywallView", b =>
        {
            b.Property<DateOnly>("Day").HasColumnType("date");
            b.Property<string>("Source").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            b.Property<int>("Views").HasColumnType("integer");
            b.HasKey("Day", "Source");
            b.ToTable("paywall_views");
        });

        modelBuilder.Entity("Trazo.Domain.Support.ErrorTicket", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Fingerprint").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<string>("Source").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            b.Property<string>("AppVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("ErrorType").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("StackTrace").IsRequired().HasMaxLength(16000).HasColumnType("character varying(16000)");
            b.Property<string>("OriginalStackTrace").HasMaxLength(16000).HasColumnType("character varying(16000)");
            b.Property<int>("Occurrences").HasColumnType("integer");
            b.Property<DateTimeOffset>("FirstSeenAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("LastSeenAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Status").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            b.HasKey("Id");
            b.HasIndex("Fingerprint").IsUnique();
            b.HasIndex("LastSeenAt");
            b.ToTable("error_tickets");
        });

        modelBuilder.Entity("Trazo.Domain.Planning.EngineResearchObservation", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid?>("SampleGroupId").HasColumnType("uuid");
            b.Property<int>("Period").HasColumnType("integer");
            b.Property<int>("MesocycleSequence").HasColumnType("integer");
            b.Property<bool>("IsDeload").HasColumnType("boolean");
            b.Property<string>("Muscle").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Quality").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<string>("Reason").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<decimal>("PrescribedSets").HasColumnType("numeric(6,1)");
            b.Property<decimal>("PerformedSets").HasColumnType("numeric(6,1)");
            b.Property<int>("SessionsPlanned").HasColumnType("integer");
            b.Property<int>("SessionsDone").HasColumnType("integer");
            b.Property<int>("Exposures").HasColumnType("integer");
            b.Property<int>("CompletedSets").HasColumnType("integer");
            b.Property<int>("BelowRangeSets").HasColumnType("integer");
            b.Property<decimal?>("PerformanceChangePercent").HasColumnType("numeric(8,2)");
            b.Property<int>("PerformanceSamples").HasColumnType("integer");
            b.Property<int>("FatigueSignals").HasColumnType("integer");
            b.Property<int>("FeedbackAnswers").HasColumnType("integer");
            b.Property<int>("LowStimulusAnswers").HasColumnType("integer");
            b.Property<int>("DiscomfortAnswers").HasColumnType("integer");
            b.Property<int>("PainSessions").HasColumnType("integer");
            b.Property<bool>("ReturnFromAbsence").HasColumnType("boolean");
            b.Property<string>("PlanGoal").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("PlanExperience").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("PlanSplit").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("PlanReadiness").HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("PlanEngineVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<int>("PlanSessionsPerPeriod").HasColumnType("integer");
            b.Property<int>("PlanTotalPeriodsBand").HasColumnType("integer");
            b.HasKey("Id");
            b.HasIndex("SampleGroupId");
            b.ToTable("engine_research_observations");
        });

        modelBuilder.Entity("Trazo.Domain.Planning.EngineResearchDecision", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid?>("SampleGroupId").HasColumnType("uuid");
            b.Property<int>("MesocycleSequence").HasColumnType("integer");
            b.Property<string>("Muscle").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Action").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<decimal>("BaselineSets").HasColumnType("numeric(5,1)");
            b.Property<decimal>("PreviousSets").HasColumnType("numeric(5,1)");
            b.Property<decimal>("ProposedSets").HasColumnType("numeric(5,1)");
            b.Property<int>("AnalyzedFromPeriod").HasColumnType("integer");
            b.Property<int>("AnalyzedToPeriod").HasColumnType("integer");
            b.Property<string>("PolicyVersion").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("PlanGoal").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("PlanExperience").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("PlanSplit").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("PlanReadiness").HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("PlanEngineVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<int>("PlanSessionsPerPeriod").HasColumnType("integer");
            b.Property<int>("PlanTotalPeriodsBand").HasColumnType("integer");
            b.HasKey("Id");
            b.HasIndex("SampleGroupId");
            b.ToTable("engine_research_decisions");
        });

        modelBuilder.Entity("Trazo.Domain.Support.ErrorReportOutboxItem", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Source").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            b.Property<string>("AppVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("StackTrace").IsRequired().HasMaxLength(40000).HasColumnType("character varying(40000)");
            b.Property<string>("TraceId").HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("ReportedAt").HasColumnType("timestamp with time zone");
            b.Property<int>("Attempts").HasColumnType("integer");
            b.Property<DateTimeOffset>("NextAttemptAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("NextAttemptAt");
            b.ToTable("error_report_outbox");
        });

        modelBuilder.Entity("Trazo.Domain.Energy.BodyProfile", b =>
        {
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<decimal>("WeightKg").HasPrecision(5, 1).HasColumnType("numeric(5,1)");
            b.Property<int?>("HeightCm").HasColumnType("integer");
            b.Property<string>("Sex").HasMaxLength(6).HasColumnType("character varying(6)");
            b.Property<int?>("BirthYear").HasColumnType("integer");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("UserId");
            b.ToTable("body_profiles");
        });

        modelBuilder.Entity("Trazo.Domain.Energy.CardioActivity", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<DateOnly>("Date").HasColumnType("date");
            b.Property<string>("Kind").IsRequired().HasMaxLength(8).HasColumnType("character varying(8)");
            b.Property<int>("Minutes").HasColumnType("integer");
            b.Property<int?>("DistanceMeters").HasColumnType("integer");
            b.Property<int?>("AverageWatts").HasColumnType("integer");
            b.Property<string>("BikeType").HasMaxLength(16).HasColumnType("character varying(16)");
            b.Property<string>("Stroke").HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<bool>("Hard").HasColumnType("boolean");
            b.Property<Guid>("ClientRequestId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("UserId", "ClientRequestId").IsUnique();
            b.HasIndex("UserId", "Date");
            b.ToTable("cardio_activities");
        });

        modelBuilder.Entity("Trazo.Domain.Planning.ExerciseNote", b =>
        {
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("ExerciseId").HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<string>("Text").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("UserId", "ExerciseId");
            b.ToTable("exercise_notes");
        });

        modelBuilder.Entity("Trazo.Domain.Planning.ImportedWorkout", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("Source").IsRequired().HasMaxLength(8).HasColumnType("character varying(8)");
            b.Property<string>("Key").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<string>("Title").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            b.Property<DateTimeOffset>("PerformedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("ImportedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("UserId", "Key").IsUnique();
            b.ToTable("imported_workouts");
        });

        modelBuilder.Entity("Trazo.Domain.Planning.ImportedSet", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("ImportedWorkoutId").HasColumnType("uuid");
            b.Property<string>("ExerciseId").HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<string>("ExerciseName").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            b.Property<int>("Position").HasColumnType("integer");
            b.Property<int>("SetNumber").HasColumnType("integer");
            b.Property<decimal?>("WeightKg").HasPrecision(7, 2).HasColumnType("numeric(7,2)");
            b.Property<int>("Repetitions").HasColumnType("integer");
            b.Property<decimal?>("Rir").HasPrecision(3, 1).HasColumnType("numeric(3,1)");
            b.HasKey("Id");
            b.HasIndex("ImportedWorkoutId");
            b.ToTable("imported_sets");
            b.HasOne("Trazo.Domain.Planning.ImportedWorkout", null).WithMany("Sets").HasForeignKey("ImportedWorkoutId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.PainHold", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("ExerciseId").HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<DateTimeOffset>("OpenedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid?>("SourceWorkoutLogId").HasColumnType("uuid");
            b.Property<DateTimeOffset?>("ResolvedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("UserId", "ResolvedAt");
            b.ToTable("pain_holds");
        });

        modelBuilder.Entity("Trazo.Domain.Support.FeedbackEntry", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Category").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<string>("Message").IsRequired().HasMaxLength(2000).HasColumnType("character varying(2000)");
            b.Property<string>("Screen").HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<string>("AppVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("Device").HasMaxLength(120).HasColumnType("character varying(120)");
            b.Property<string>("Language").HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<string>("Status").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<Guid>("ClientRequestId").HasColumnType("uuid");
            b.HasKey("Id");
            b.HasIndex("UserId", "ClientRequestId").IsUnique();
            b.HasIndex("Status", "CreatedAt");
            b.ToTable("feedback_entries");
        });

        modelBuilder.Entity("Trazo.Domain.Engine.EngineContributionSet", b =>
        {
            b.Property<int>("Version").HasColumnType("integer");
            b.Property<string>("ContentJson").IsRequired().HasColumnType("text");
            b.Property<string>("ContentHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<int?>("ParentVersion").HasColumnType("integer");
            b.Property<string>("Basis").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<DateTimeOffset>("PublishedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Note").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            b.Property<string>("ProvenanceJson").HasColumnType("text");
            b.HasKey("Version");
            b.ToTable("engine_contribution_sets");
        });

        modelBuilder.Entity("Trazo.Domain.Engine.EnginePriorityModel", b =>
        {
            b.Property<int>("Version").HasColumnType("integer");
            b.Property<string>("ContentJson").IsRequired().HasColumnType("text");
            b.Property<string>("ContentHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<int?>("ParentVersion").HasColumnType("integer");
            b.Property<string>("Basis").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<DateTimeOffset>("PublishedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Note").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            b.Property<string>("ProvenanceJson").HasColumnType("text");
            b.HasKey("Version");
            b.ToTable("engine_priority_models");
        });

        modelBuilder.Entity("Trazo.Domain.Engine.EngineSelectionRule", b =>
        {
            b.Property<int>("Version").HasColumnType("integer");
            b.Property<string>("ContentJson").IsRequired().HasColumnType("text");
            b.Property<string>("ContentHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("PublishedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Note").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            b.HasKey("Version");
            b.ToTable("engine_selection_rules");
        });

        modelBuilder.Entity("Trazo.Domain.Engine.EngineConfigRow", b =>
        {
            b.Property<int>("ConfigId").HasColumnType("integer");
            b.Property<int>("SchemaVersion").HasColumnType("integer");
            b.Property<int>("ContributionSet").HasColumnType("integer");
            b.Property<int>("PriorityModel").HasColumnType("integer");
            b.Property<int>("SelectionRule").HasColumnType("integer");
            b.Property<string>("EngineMin").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<int?>("ParentConfigId").HasColumnType("integer");
            b.Property<string>("ChangeKind").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("ConfigHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("AuthorRole").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Note").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            b.HasKey("ConfigId");
            b.ToTable("engine_configs");
        });

        modelBuilder.Entity("Trazo.Domain.Engine.EngineActivation", b =>
        {
            b.Property<long>("Id").ValueGeneratedOnAdd().HasColumnType("bigint")
                .HasAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);
            b.Property<string>("ActivationId").IsRequired().HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<int>("ConfigId").HasColumnType("integer");
            b.Property<string>("Scope").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<DateTimeOffset>("ActivatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("ActorRole").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Reason").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            b.Property<bool>("Shadow").HasColumnType("boolean");
            b.HasKey("Id");
            b.HasIndex("ActivationId").IsUnique();
            b.HasIndex("Scope", "ActivatedAt");
            b.ToTable("engine_activations");
        });

        modelBuilder.Entity("Trazo.Domain.Engine.EngineAuditEvent", b =>
        {
            b.Property<long>("Id").ValueGeneratedOnAdd().HasColumnType("bigint")
                .HasAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);
            b.Property<string>("EventId").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<DateTimeOffset>("OccurredAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Operation").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("Component").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<Guid?>("ActorUserId").HasColumnType("uuid");
            b.Property<string>("AuditActorId").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("ActorRole").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("ProofKind").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<int?>("ConfigId").HasColumnType("integer");
            b.Property<int?>("PreviousConfigId").HasColumnType("integer");
            b.Property<string>("HashesJson").IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            b.Property<string>("Outcome").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("RejectionReason").IsRequired().HasMaxLength(300).HasColumnType("character varying(300)");
            b.Property<string>("Reference").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            b.Property<string>("CorrelationId").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.HasKey("Id");
            b.HasIndex("EventId").IsUnique();
            b.HasIndex("OccurredAt");
            b.HasIndex("ActorUserId", "OccurredAt");
            b.HasIndex("AuditActorId", "OccurredAt");
            b.HasIndex("ConfigId", "OccurredAt");
            b.HasIndex("Operation", "OccurredAt");
            b.ToTable("engine_audit_events");
        });

        modelBuilder.Entity("Trazo.Domain.Engine.EngineAuditActor", b =>
        {
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("AuditActorId").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("UserId");
            b.HasIndex("AuditActorId").IsUnique();
            b.ToTable("engine_audit_actors");
        });

        modelBuilder.Entity("Trazo.Domain.Settings.AppSetting", b =>
        {
            b.Property<string>("Key").HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<string>("Value").IsRequired().HasMaxLength(16000).HasColumnType("character varying(16000)");
            b.Property<bool>("IsSecret").HasColumnType("boolean");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Key");
            b.ToTable("app_settings");
        });

        modelBuilder.Entity("Trazo.Domain.Identity.RefreshToken", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("TokenHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("RevokedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("ReplacedByTokenHash").HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<string>("DeviceName").HasMaxLength(120).HasColumnType("character varying(120)");
            b.HasKey("Id");
            b.HasIndex("TokenHash").IsUnique();
            b.HasIndex("UserId", "ExpiresAt");
            b.ToTable("refresh_tokens");
        });

        modelBuilder.Entity("Trazo.Domain.Identity.AuthChallenge", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("TokenHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone");
            b.Property<int>("FailedAttempts").HasColumnType("integer");
            b.Property<DateTimeOffset?>("ConsumedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("TokenHash").IsUnique();
            b.HasIndex("ExpiresAt");
            b.HasIndex("UserId");
            b.ToTable("auth_challenges");
        });

        modelBuilder.Entity("Trazo.Domain.Identity.AuthRecoveryCode", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("CodeHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("UsedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("UserId", "CodeHash").IsUnique();
            b.ToTable("auth_recovery_codes");
        });

        modelBuilder.Entity("Trazo.Domain.Identity.EmailActionToken", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Engine.EngineAuditActor", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Identity.RefreshToken", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Identity.AuthChallenge", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Identity.AuthRecoveryCode", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Billing.Subscription", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("Source").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("ProductId").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("PurchaseTokenHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<string>("ProtectedPurchaseToken").IsRequired().HasMaxLength(4000).HasColumnType("character varying(4000)");
            b.Property<string>("Status").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("StoreState").HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<string>("LatestOrderId").HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<DateTimeOffset>("StartedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone");
            b.Property<bool>("AutoRenewing").HasColumnType("boolean");
            b.Property<DateTimeOffset?>("AcknowledgedAt").HasColumnType("timestamp with time zone");
            b.Property<bool>("IsTestPurchase").HasColumnType("boolean");
            b.Property<DateTimeOffset?>("PaidAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("PurchaseTokenHash").IsUnique();
            b.HasIndex("Status", "ExpiresAt");
            b.HasIndex("UserId");
            b.ToTable("subscriptions");
        });
        modelBuilder.Entity("Trazo.Domain.Billing.Subscription", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.PlanReviewRequest", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<string>("Status").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<Guid?>("AssignedToUserId").HasColumnType("uuid");
            b.Property<DateTimeOffset?>("AssignedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("ReviewedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("UserLastReadAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Status", "UpdatedAt");
            b.HasIndex("UserId", "CreatedAt");
            b.HasIndex("AssignedToUserId");
            b.HasIndex("PlanId").IsUnique().HasFilter("\"Status\" <> 'Reviewed'");
            b.ToTable("plan_review_requests");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.PlanReviewRequest", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("AssignedToUserId").OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity("Trazo.Domain.Planning.PlanReviewMessage", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("RequestId").HasColumnType("uuid");
            b.Property<string>("Author").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<Guid?>("AuthorUserId").HasColumnType("uuid");
            b.Property<string>("Body").IsRequired().HasMaxLength(2000).HasColumnType("character varying(2000)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid?>("ClientRequestId").HasColumnType("uuid");
            b.HasKey("Id");
            b.HasIndex("RequestId", "CreatedAt");
            b.HasIndex("RequestId", "ClientRequestId").IsUnique().HasFilter("\"ClientRequestId\" IS NOT NULL");
            b.HasIndex("AuthorUserId");
            b.ToTable("plan_review_messages");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.PlanReviewMessage", b =>
        {
            b.HasOne("Trazo.Domain.Planning.PlanReviewRequest", null)
                .WithMany().HasForeignKey("RequestId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("AuthorUserId").OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity("Trazo.Domain.Planning.TrainingPlan", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("Status").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("ArchiveReason").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Origin").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("Goal").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("Experience").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("ObjectiveDeclaration").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("Split").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<DateOnly>("StartDate").HasColumnType("date");
            b.Property<int>("TotalWeeks").HasColumnType("integer");
            b.Property<string>("SchedulingMode").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<int>("SessionsPerPeriod").HasColumnType("integer");
            b.Property<int>("ScheduleShiftDays").HasColumnType("integer");
            b.Property<string>("Readiness").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<int>("PreparationWeeks").HasColumnType("integer");
            b.Property<bool>("LongBreak").HasColumnType("boolean");
            b.Property<string[]>("TrainingDays").IsRequired().HasColumnType("text");
            b.Property<int>("MaxSessionMinutes").HasColumnType("integer");
            b.Property<string[]>("AvailableEquipment").IsRequired().HasColumnType("text");
            b.Property<string[]>("ExcludedExerciseIds").IsRequired().HasColumnType("text");
            b.Property<string[]>("Limitations").IsRequired().HasColumnType("text");
            b.Property<string[]>("MusclePriorities").IsRequired().HasColumnType("text");
            b.Property<string[]>("PriorityLifts").IsRequired().HasColumnType("text");
            b.Property<bool>("IncludeDeloadPhases").HasColumnType("boolean");
            b.Property<int>("DeloadEveryTrainingWeeks").HasColumnType("integer");
            b.Property<int>("Seed").HasColumnType("integer");
            b.Property<string>("GenerationStrategyJson").HasColumnType("text");
            b.Property<string>("EngineVersion").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("MacrocycleName").IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            b.Property<string>("MacrocycleNotes").IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("UserId").IsUnique().HasFilter("\"Status\" = 'Active'").HasDatabaseName("ux_training_plans_one_active_per_user");
            b.ToTable("training_plans");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.TrainingPlan", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.TrainingPlanPhase", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<int>("SequenceNumber").HasColumnType("integer");
            b.Property<string>("Name").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            b.Property<string>("PhaseType").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<int>("StartPeriod").HasColumnType("integer");
            b.Property<int>("EndPeriod").HasColumnType("integer");
            b.Property<DateOnly?>("StartDate").HasColumnType("date");
            b.Property<DateOnly?>("EndDate").HasColumnType("date");
            b.Property<string>("Objective").IsRequired().HasMaxLength(400).HasColumnType("character varying(400)");
            b.HasKey("Id");
            b.HasIndex("PlanId", "SequenceNumber").IsUnique();
            b.ToTable("training_plan_phases");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.TrainingPlanPhase", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.TrainingMesocycle", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<int>("Sequence").HasColumnType("integer");
            b.Property<int>("PhaseSequenceNumber").HasColumnType("integer");
            b.Property<string>("PhaseType").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<bool>("IsDeload").HasColumnType("boolean");
            b.Property<int>("StartWeek").HasColumnType("integer");
            b.Property<int>("Weeks").HasColumnType("integer");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("GenerationSnapshotJson").HasColumnType("text");
            b.Property<int?>("SnapshotSchemaVersion").HasColumnType("integer");
            b.Property<string>("EngineVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("CatalogFingerprint").HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset?>("GeneratedAt").HasColumnType("timestamp with time zone");
            b.Property<int?>("EngineConfigId").HasColumnType("integer");
            b.Property<string>("RegenerationsJson").HasColumnType("text");
            b.HasKey("Id");
            b.HasIndex("PlanId", "Sequence").IsUnique();
            b.ToTable("training_mesocycles", t => t.HasCheckConstraint("CK_training_mesocycles_trace_complete",
                "(\"GenerationSnapshotJson\" IS NULL AND \"SnapshotSchemaVersion\" IS NULL AND \"EngineVersion\" IS NULL AND \"CatalogFingerprint\" IS NULL AND \"GeneratedAt\" IS NULL)"
                + " OR (\"GenerationSnapshotJson\" IS NOT NULL AND \"SnapshotSchemaVersion\" IS NOT NULL AND \"EngineVersion\" IS NOT NULL AND \"CatalogFingerprint\" IS NOT NULL AND \"GeneratedAt\" IS NOT NULL)"));
        });
        modelBuilder.Entity("Trazo.Domain.Planning.TrainingMesocycle", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.PlannedSession", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<Guid>("MesocycleId").HasColumnType("uuid");
            b.Property<int>("WeekNumber").HasColumnType("integer");
            b.Property<DateOnly?>("Date").HasColumnType("date");
            b.Property<int>("SequenceIndex").HasColumnType("integer");
            b.Property<string>("Title").IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            b.Property<int>("EstimatedDurationMinutes").HasColumnType("integer");
            b.Property<string>("PrescriptionJson").IsRequired().HasColumnType("text");
            b.Property<string>("OriginalPrescriptionJson").HasColumnType("text");
            b.Property<int?>("OriginalPrescriptionSchemaVersion").HasColumnType("integer");
            b.Property<string>("PrescriptionSource").HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<string>("Status").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.Property<int>("Version").IsConcurrencyToken().HasColumnType("integer");
            b.HasKey("Id");
            b.HasIndex("PlanId", "Date");
            b.HasIndex("PlanId", "SequenceIndex").IsUnique();
            b.HasIndex("MesocycleId");
            b.ToTable("planned_sessions", t => t.HasCheckConstraint("CK_planned_sessions_original_complete",
                "(\"OriginalPrescriptionJson\" IS NULL AND \"OriginalPrescriptionSchemaVersion\" IS NULL)"
                + " OR (\"OriginalPrescriptionJson\" IS NOT NULL AND \"OriginalPrescriptionSchemaVersion\" IS NOT NULL AND \"PrescriptionSource\" = 'engine')"));
        });
        modelBuilder.Entity("Trazo.Domain.Planning.PlannedSession", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingMesocycle", null)
                .WithMany().HasForeignKey("MesocycleId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.WorkoutLog", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<Guid>("PlannedSessionId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("LoggedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("PerformedAt").HasColumnType("timestamp with time zone");
            b.Property<DateOnly>("PerformedOn").HasColumnType("date");
            b.Property<string>("TimeZoneId").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<Guid?>("ClientRequestId").HasColumnType("uuid");
            b.Property<string>("Outcome").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("NonCompletionReason").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("Recovery").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<decimal?>("SessionRpe").HasPrecision(3, 1).HasColumnType("numeric(3,1)");
            b.Property<bool>("PainReported").HasColumnType("boolean");
            b.Property<string>("Notes").HasMaxLength(1000).HasColumnType("character varying(1000)");
            b.Property<string>("ExerciseFeedbackJson").HasMaxLength(4000).HasColumnType("character varying(4000)");
            b.Property<string>("LoadAnswersJson").HasColumnType("text");
            b.Property<int>("RepetitionConvention").IsRequired().ValueGeneratedOnAdd().HasDefaultValue(0).HasColumnType("integer");
            b.Property<string>("MuscleFeedbackJson").HasMaxLength(2000).HasColumnType("character varying(2000)");
            b.HasKey("Id");
            b.HasIndex("PlannedSessionId").IsUnique();
            b.HasIndex("PlanId", "LoggedAt");
            b.HasIndex("PlanId", "PerformedAt");
            b.HasIndex("UserId", "ClientRequestId").IsUnique().HasFilter("\"ClientRequestId\" IS NOT NULL");
            b.ToTable("workout_logs");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.WorkoutLog", b =>
        {
            b.HasOne("Trazo.Domain.Planning.PlannedSession", null)
                .WithMany().HasForeignKey("PlannedSessionId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.WorkoutSetLog", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("WorkoutLogId").HasColumnType("uuid");
            b.Property<string>("ExerciseId").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<int>("SetNumber").HasColumnType("integer");
            b.Property<decimal?>("WeightKg").HasPrecision(7, 2).HasColumnType("numeric(7,2)");
            b.Property<int?>("Repetitions").HasColumnType("integer");
            b.Property<decimal?>("Rir").HasPrecision(3, 1).HasColumnType("numeric(3,1)");
            b.Property<bool>("Completed").HasColumnType("boolean");
            b.Property<string>("SkippedReason").HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<bool>("PainReported").HasColumnType("boolean");
            b.Property<int>("SegmentIndex").HasColumnType("integer");
            b.HasKey("Id");
            b.HasIndex("WorkoutLogId", "ExerciseId", "SetNumber", "SegmentIndex").IsUnique().HasDatabaseName("ux_workout_set_logs_set_segment");
            b.HasIndex("ExerciseId");
            b.ToTable("workout_set_logs");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.WorkoutSetLog", b =>
        {
            b.HasOne("Trazo.Domain.Planning.WorkoutLog", null)
                .WithMany().HasForeignKey("WorkoutLogId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.PlanAdaptation", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<Guid?>("WorkoutLogId").HasColumnType("uuid");
            b.Property<string>("Kind").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string[]>("ExerciseIds").IsRequired().HasColumnType("text");
            b.Property<int>("SessionsChanged").HasColumnType("integer");
            b.Property<string>("Explanation").IsRequired().HasMaxLength(600).HasColumnType("character varying(600)");
            b.Property<DateTimeOffset>("AppliedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("EvidenceAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Source").HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<string>("EngineVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<int?>("SchemaVersion").HasColumnType("integer");
            b.Property<string>("ChangesJson").HasColumnType("text");
            b.HasKey("Id");
            b.HasIndex("PlanId", "AppliedAt");
            b.HasIndex("PlanId", "EvidenceAt").IsUnique().HasFilter("\"Kind\" = 'reentry'");
            b.ToTable("plan_adaptations", t => t.HasCheckConstraint("CK_plan_adaptations_changes_versioned",
                "(\"ChangesJson\" IS NULL) = (\"SchemaVersion\" IS NULL)"));
        });
        modelBuilder.Entity("Trazo.Domain.Planning.PlanAdaptation", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.PlanEngineFact", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<Guid>("SessionId").HasColumnType("uuid");
            b.Property<string>("ExerciseId").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<Guid>("GenerationId").HasColumnType("uuid");
            b.Property<string>("Origin").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<Guid?>("AdaptationId").HasColumnType("uuid");
            b.Property<string>("EngineVersion").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<int>("SchemaVersion").HasColumnType("integer");
            b.Property<bool>("Truncated").HasColumnType("boolean");
            b.Property<string>("FactsJson").IsRequired().HasColumnType("text");
            b.Property<DateTimeOffset>("RecordedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("SessionId", "ExerciseId").IsUnique();
            b.HasIndex("PlanId");
            b.HasIndex("AdaptationId");
            b.ToTable("plan_engine_facts");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.PlanEngineFact", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Planning.PlannedSession", null)
                .WithMany().HasForeignKey("SessionId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Planning.PlanAdaptation", null)
                .WithMany().HasForeignKey("AdaptationId").OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity("Trazo.Domain.Planning.PlanSessionAdjustment", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<string>("SessionTitle").IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            b.Property<string>("AdjustmentJson").IsRequired().HasColumnType("text");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("PlanId", "SessionTitle").IsUnique();
            b.ToTable("plan_session_adjustments");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.PlanSessionAdjustment", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.MuscleWeekObservation", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<int>("Period").HasColumnType("integer");
            b.Property<int>("MesocycleSequence").HasColumnType("integer");
            b.Property<bool>("IsDeload").HasColumnType("boolean");
            b.Property<string>("Muscle").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Quality").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<string>("Reason").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<decimal>("PrescribedSets").HasPrecision(6, 1).HasColumnType("numeric(6,1)");
            b.Property<decimal>("PerformedSets").HasPrecision(6, 1).HasColumnType("numeric(6,1)");
            b.Property<int>("SessionsPlanned").HasColumnType("integer");
            b.Property<int>("SessionsDone").HasColumnType("integer");
            b.Property<int>("Exposures").HasColumnType("integer");
            b.Property<int>("CompletedSets").HasColumnType("integer");
            b.Property<int>("BelowRangeSets").HasColumnType("integer");
            b.Property<decimal?>("PerformanceChangePercent").HasPrecision(8, 2).HasColumnType("numeric(8,2)");
            b.Property<int>("PerformanceSamples").HasColumnType("integer");
            b.Property<int>("FatigueSignals").HasColumnType("integer");
            b.Property<int>("FeedbackAnswers").HasColumnType("integer");
            b.Property<int>("LowStimulusAnswers").HasColumnType("integer");
            b.Property<int>("DiscomfortAnswers").HasColumnType("integer");
            b.Property<int>("PainSessions").HasColumnType("integer");
            b.Property<bool>("ReturnFromAbsence").HasColumnType("boolean");
            b.Property<DateTimeOffset>("ProcessedThrough").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("UserId", "PlanId", "Period", "Muscle").IsUnique();
            b.HasIndex("PlanId", "MesocycleSequence");
            b.ToTable("muscle_week_observations");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.MuscleWeekObservation", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.LongitudinalDecision", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<int>("MesocycleSequence").HasColumnType("integer");
            b.Property<string>("Muscle").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Action").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<decimal>("BaselineSets").HasPrecision(5, 1).HasColumnType("numeric(5,1)");
            b.Property<decimal>("PreviousSets").HasPrecision(5, 1).HasColumnType("numeric(5,1)");
            b.Property<decimal>("ProposedSets").HasPrecision(5, 1).HasColumnType("numeric(5,1)");
            b.Property<int>("AnalyzedFromPeriod").HasColumnType("integer");
            b.Property<int>("AnalyzedToPeriod").HasColumnType("integer");
            b.Property<string>("SignalsJson").IsRequired().HasMaxLength(2000).HasColumnType("character varying(2000)");
            b.Property<string>("Reason").IsRequired().HasMaxLength(600).HasColumnType("character varying(600)");
            b.Property<string>("PolicyVersion").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("PlanId", "MesocycleSequence", "Muscle").IsUnique();
            b.HasIndex("UserId", "CreatedAt");
            b.ToTable("longitudinal_decisions");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.LongitudinalDecision", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Planning.FrequencyProposal", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<Guid>("PlanId").HasColumnType("uuid");
            b.Property<string>("Kind").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<string>("Status").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<string>("FromDays").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<string>("ToDays").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<string>("FromSplit").HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("ToSplit").HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<int?>("FromMaxSessionMinutes").HasColumnType("integer");
            b.Property<int?>("ToMaxSessionMinutes").HasColumnType("integer");
            b.Property<int>("WeeksAnalysed").HasColumnType("integer");
            b.Property<int>("LowWeeks").HasColumnType("integer");
            b.Property<string>("Reason").IsRequired().HasColumnType("text");
            b.Property<string>("PreviewJson").IsRequired().HasColumnType("text");
            b.Property<string>("PolicyVersion").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("DecidedAt").HasColumnType("timestamp with time zone");
            b.Property<int?>("AppliedFromSequence").HasColumnType("integer");
            b.HasKey("Id");
            b.HasIndex("PlanId").IsUnique().HasFilter("\"Status\" = 'pending'");
            b.HasIndex("PlanId", "CreatedAt");
            b.HasIndex("UserId", "CreatedAt");
            b.ToTable("frequency_proposals");
        });
        modelBuilder.Entity("Trazo.Domain.Planning.FrequencyProposal", b =>
        {
            b.HasOne("Trazo.Domain.Planning.TrainingPlan", null)
                .WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Training.ExerciseCatalogItem", b =>
        {
            b.Property<string>("Id").HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("exercise_id");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("DescriptionEs").IsRequired().HasColumnType("text");
            b.Property<string>("Difficulty").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<string>("Equipment").HasMaxLength(120).HasColumnType("character varying(120)");
            b.Property<string>("ForceType").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<string>("BodyPart").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<string>("Mechanic").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<double>("Met").HasColumnType("double precision");
            b.Property<string>("MinimumExperience").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("MovementPattern").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<int?>("DumbbellCount").HasColumnType("integer");
            b.Property<string>("LoadMode").IsRequired().ValueGeneratedOnAdd().HasMaxLength(24).HasDefaultValue("External").HasColumnType("character varying(24)");
            b.Property<string>("LiftSpecificity").IsRequired().ValueGeneratedOnAdd().HasMaxLength(16).HasDefaultValue("").HasColumnType("character varying(16)");
            b.Property<string>("NameEn").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("NameEs").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string[]>("InstructionsEs").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("TipsEs").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("PrimaryMuscles").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("SecondaryMuscles").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("SuitableGoals").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("RequiredEquipment").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("EffectiveSecondaryMuscles").IsRequired().HasColumnType("text[]");
            b.Property<string>("MuscleContributions").IsRequired().HasColumnType("jsonb");
            b.Property<string>("MuscleFunctions").IsRequired().HasColumnType("jsonb");
            b.Property<int?>("PreferredMinRepetitions");
            b.Property<int?>("PreferredMaxRepetitions");
            b.Property<int?>("AllowedMinRepetitions");
            b.Property<int?>("AllowedMaxRepetitions");
            b.Property<string[]>("Emphasis").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("LimitationAreas").IsRequired().HasColumnType("text[]");
            b.Property<string[]>("AllowedTechniques").IsRequired().HasColumnType("text[]");
            b.Property<bool>("MetadataReviewed").HasColumnType("boolean");
            b.Property<int>("SeedVersion").HasColumnType("integer");
            b.Property<int>("SelectionPriority").HasColumnType("integer");
            b.Property<string>("Source").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<bool>("IsActive").HasColumnType("boolean");
            b.Property<bool>("IsBodyweight").HasColumnType("boolean");
            b.Property<bool>("IsUnilateral").HasColumnType("boolean");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("MovementPattern");
            b.HasIndex("Source");
            b.ToTable("exercise_catalog");
        });

        modelBuilder.Entity("Trazo.Domain.Training.ExerciseCatalogTranslation", b =>
        {
            b.Property<string>("ExerciseId").HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("exercise_id");
            b.Property<string>("LanguageCode").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<string>("Name").HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("Description").HasColumnType("text");
            b.Property<string[]>("Instructions").HasColumnType("text[]");
            b.Property<string[]>("Tips").HasColumnType("text[]");
            b.Property<string>("Status").IsRequired().ValueGeneratedOnAdd().HasMaxLength(16).HasDefaultValue("draft").HasColumnType("character varying(16)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("ExerciseId", "LanguageCode");
            b.HasIndex("LanguageCode", "Status");
            b.ToTable("exercise_catalog_translations", t =>
            {
                t.HasCheckConstraint("CK_exercise_catalog_translations_language", "\"LanguageCode\" ~ '^[a-z]{2,3}(-[A-Z]{2})?$'");
                t.HasCheckConstraint("CK_exercise_catalog_translations_status", "\"Status\" IN ('draft', 'review', 'published')");
            });
        });

        modelBuilder.Entity("Trazo.Domain.Training.ExerciseCatalogTranslation", b =>
        {
            b.HasOne("Trazo.Domain.Training.ExerciseCatalogItem", null)
                .WithMany().HasForeignKey("ExerciseId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Growth.PremiumGrant", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("Kind").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("SourceKey").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<int>("Days").HasColumnType("integer");
            b.Property<bool>("IsPermanent").ValueGeneratedOnAdd().HasColumnType("boolean").HasDefaultValue(false);
            b.Property<string>("GrantReason").HasMaxLength(300).HasColumnType("character varying(300)");
            b.Property<string>("GrantedBy").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("Status").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            b.Property<DateTimeOffset>("GrantedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("StartsAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("EndsAt").HasColumnType("timestamp with time zone");
            b.Property<Guid?>("OriginUserId").HasColumnType("uuid");
            b.Property<Guid?>("OriginSubscriptionId").HasColumnType("uuid");
            b.Property<Guid?>("DeferredSubscriptionId").HasColumnType("uuid");
            b.Property<DateTimeOffset?>("GoogleExpiryBefore").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("GoogleExpiryAfter").HasColumnType("timestamp with time zone");
            b.Property<string>("GoogleOrderBefore").HasMaxLength(100).HasColumnType("character varying(100)");
            b.Property<DateTimeOffset?>("AppliedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("VoidedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("VoidReason").HasMaxLength(300).HasColumnType("character varying(300)");
            b.Property<string>("VoidedBy").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<int>("DeferAttempts").HasColumnType("integer");
            b.Property<string>("LastDeferError").HasMaxLength(300).HasColumnType("character varying(300)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Kind", "SourceKey").IsUnique();
            b.HasIndex("Status");
            b.HasIndex("UserId", "Status");
            b.ToTable("premium_grants");
        });
        modelBuilder.Entity("Trazo.Domain.Growth.PremiumGrant", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Growth.ReferralCode", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<string>("Code").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Code").IsUnique();
            b.HasIndex("UserId").IsUnique();
            b.ToTable("referral_codes");
        });
        modelBuilder.Entity("Trazo.Domain.Growth.ReferralCode", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Growth.ReferralRelationship", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("ReferrerUserId").HasColumnType("uuid");
            b.Property<Guid>("ReferredUserId").HasColumnType("uuid");
            b.Property<string>("Code").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<string>("Source").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("Status").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            b.Property<DateTimeOffset>("AttributedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("AppVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<Guid?>("ConversionSubscriptionId").HasColumnType("uuid");
            b.Property<string>("ConversionPlan").HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<DateTimeOffset?>("ConvertedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid?>("RewardGrantId").HasColumnType("uuid");
            b.Property<int?>("RewardDays").HasColumnType("integer");
            b.Property<string>("Incident").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Code");
            b.HasIndex("ReferredUserId").IsUnique();
            b.HasIndex("Status");
            b.HasIndex("ReferrerUserId", "Status");
            b.ToTable("referral_relationships");
        });
        modelBuilder.Entity("Trazo.Domain.Growth.ReferralRelationship", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("ReferrerUserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("ReferredUserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Growth.GrowthEvent", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Name").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<DateTimeOffset>("OccurredAt").HasColumnType("timestamp with time zone");
            b.Property<Guid?>("UserId").HasColumnType("uuid");
            b.Property<string>("Channel").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Reference").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("Plan").HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("AppVersion").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("Variant").HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("DedupeKey").HasMaxLength(120).HasColumnType("character varying(120)");
            b.HasKey("Id");
            b.HasIndex("DedupeKey").IsUnique().HasFilter("\"DedupeKey\" IS NOT NULL");
            b.HasIndex("Name", "OccurredAt");
            b.HasIndex("Reference", "Name");
            b.HasIndex("UserId");
            b.ToTable("growth_events");
        });
        modelBuilder.Entity("Trazo.Domain.Growth.GrowthEvent", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity("Trazo.Domain.Fiscal.FiscalEntry", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Kind").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<DateOnly>("Date").HasColumnType("date");
            b.Property<string>("Period").IsRequired().HasMaxLength(7).HasColumnType("character varying(7)");
            b.Property<string>("Concept").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("Counterparty").HasMaxLength(150).HasColumnType("character varying(150)");
            b.Property<string>("CounterpartyTaxId").HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("CounterpartyCountry").HasMaxLength(2).HasColumnType("character varying(2)");
            b.Property<string>("InvoiceNumber").HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<string>("Category").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<decimal>("Base").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            b.Property<string>("VatTreatment").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<decimal>("VatRatePct").HasPrecision(5, 2).HasColumnType("numeric(5,2)");
            b.Property<decimal>("VatAmount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            b.Property<decimal>("WithholdingPct").HasPrecision(5, 2).HasColumnType("numeric(5,2)");
            b.Property<decimal>("WithholdingAmount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            b.Property<decimal>("DeductiblePct").HasPrecision(5, 2).HasColumnType("numeric(5,2)");
            b.Property<decimal>("Total").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            b.Property<string>("Source").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("Notes").HasMaxLength(500).HasColumnType("character varying(500)");
            b.Property<string>("CreatedBy").HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Period", "Kind", "Date");
            b.ToTable("fiscal_entries");
        });

        modelBuilder.Entity("Trazo.Domain.Fiscal.FiscalClosure", b =>
        {
            b.Property<string>("Period").HasMaxLength(7).HasColumnType("character varying(7)");
            b.Property<DateTimeOffset>("ClosedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("ClosedBy").IsRequired().HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<int>("EntryCount").HasColumnType("integer");
            b.Property<string>("SnapshotJson").IsRequired().HasMaxLength(4000).HasColumnType("character varying(4000)");
            b.HasKey("Period");
            b.ToTable("fiscal_closures");
        });

        modelBuilder.Entity("Trazo.Domain.Fiscal.FiscalAuditEntry", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Period").IsRequired().HasMaxLength(7).HasColumnType("character varying(7)");
            b.Property<string>("Action").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<string>("Actor").IsRequired().HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<string>("Reason").HasMaxLength(300).HasColumnType("character varying(300)");
            b.Property<DateTimeOffset>("At").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("At");
            b.ToTable("fiscal_audit");
        });

        modelBuilder.Entity("Trazo.Domain.Marketing.MarketingCampaign", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Slug").IsRequired().HasMaxLength(32).HasColumnType("character varying(32)");
            b.Property<string>("Name").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            b.Property<string>("Channel").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("Status").IsRequired().HasMaxLength(12).HasColumnType("character varying(12)");
            b.Property<DateOnly?>("StartsOn").HasColumnType("date");
            b.Property<DateOnly?>("EndsOn").HasColumnType("date");
            b.Property<string>("Notes").HasMaxLength(500).HasColumnType("character varying(500)");
            b.Property<string>("CreatedBy").HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("Slug").IsUnique();
            b.ToTable("marketing_campaigns");
        });

        modelBuilder.Entity("Trazo.Domain.Marketing.CampaignAttribution", b =>
        {
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<Guid>("CampaignId").HasColumnType("uuid");
            b.Property<string>("Source").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<DateTimeOffset>("AttributedAt").HasColumnType("timestamp with time zone");
            b.HasKey("UserId");
            b.HasIndex("CampaignId");
            b.ToTable("campaign_attributions");
        });
        modelBuilder.Entity("Trazo.Domain.Marketing.CampaignAttribution", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Marketing.MarketingCampaign", null)
                .WithMany().HasForeignKey("CampaignId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Marketing.CampaignDailyStat", b =>
        {
            b.Property<Guid>("CampaignId").HasColumnType("uuid");
            b.Property<DateOnly>("Day").HasColumnType("date");
            b.Property<int>("Clicks").HasColumnType("integer");
            b.Property<int>("Installs").HasColumnType("integer");
            b.HasKey("CampaignId", "Day");
            b.ToTable("campaign_daily_stats");
        });
        modelBuilder.Entity("Trazo.Domain.Marketing.CampaignDailyStat", b =>
        {
            b.HasOne("Trazo.Domain.Marketing.MarketingCampaign", null)
                .WithMany().HasForeignKey("CampaignId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Marketing.CampaignSpend", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("CampaignId").HasColumnType("uuid");
            b.Property<DateOnly>("Day").HasColumnType("date");
            b.Property<decimal>("Amount").HasPrecision(12, 2).HasColumnType("numeric(12,2)");
            b.Property<string>("Note").HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("CreatedBy").HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("CampaignId", "Day");
            b.ToTable("campaign_spend");
        });
        modelBuilder.Entity("Trazo.Domain.Marketing.CampaignSpend", b =>
        {
            b.HasOne("Trazo.Domain.Marketing.MarketingCampaign", null)
                .WithMany().HasForeignKey("CampaignId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Trazo.Domain.Marketing.StoreDownloads", b =>
        {
            b.Property<DateOnly>("Week").HasColumnType("date");
            b.Property<int>("Downloads").HasColumnType("integer");
            b.Property<string>("Note").HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("UpdatedBy").HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Week");
            b.ToTable("store_downloads");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityBan", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid>("GroupId").HasColumnType("uuid");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.HasKey("Id");
            b.HasIndex("UserId");
            b.HasIndex("GroupId", "UserId").IsUnique();
            b.ToTable("community_bans");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityBlock", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<Guid>("BlockedUserId").HasColumnType("uuid");
            b.Property<Guid>("BlockerUserId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Label").IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            b.HasKey("Id");
            b.HasIndex("BlockedUserId");
            b.HasIndex("BlockerUserId", "BlockedUserId").IsUnique();
            b.ToTable("community_blocks");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityChallenge", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<DateTimeOffset?>("AchievedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("ClosedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<int?>("FinalGoal").HasColumnType("integer");
            b.Property<int?>("FinalValue").HasColumnType("integer");
            b.Property<Guid>("GroupId").HasColumnType("uuid");
            b.Property<string>("Kind").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<DateOnly>("Month").HasColumnType("date");
            b.Property<DateTimeOffset?>("NotifiedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("ReminderSentAt").HasColumnType("timestamp with time zone");
            b.Property<int>("Target").HasColumnType("integer");
            b.HasKey("Id");
            b.HasIndex("GroupId", "Month", "Kind").IsUnique();
            b.ToTable("community_challenges");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityGlobalChallenge", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Color").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateOnly>("EndsOn").HasColumnType("date");
            b.Property<string>("Icon").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<string>("Metric").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<int>("MinPerWeek").HasColumnType("integer");
            b.Property<DateOnly>("StartsOn").HasColumnType("date");
            b.Property<int>("Target1").HasColumnType("integer");
            b.Property<int?>("Target2").HasColumnType("integer");
            b.Property<int?>("Target3").HasColumnType("integer");
            b.Property<string>("TextEn").IsRequired().HasMaxLength(300).HasColumnType("character varying(300)");
            b.Property<string>("TextEs").IsRequired().HasMaxLength(300).HasColumnType("character varying(300)");
            b.Property<string>("TitleEn").IsRequired().HasMaxLength(60).HasColumnType("character varying(60)");
            b.Property<string>("TitleEs").IsRequired().HasMaxLength(60).HasColumnType("character varying(60)");
            b.HasKey("Id");
            b.HasIndex("EndsOn");
            b.ToTable("community_global_challenges");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityGlobalEntry", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<DateTimeOffset?>("AchievedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid>("ChallengeId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("JoinedAt").HasColumnType("timestamp with time zone");
            b.Property<int>("Level").HasColumnType("integer");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.HasKey("Id");
            b.HasIndex("ChallengeId");
            b.HasIndex("UserId", "ChallengeId").IsUnique();
            b.ToTable("community_global_entries");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityGroup", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Description").HasMaxLength(140).HasColumnType("character varying(140)");
            b.Property<string>("Name").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.ToTable("community_groups");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityInvite", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("CodeHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid?>("CreatedByUserId").HasColumnType("uuid");
            b.Property<DateTimeOffset?>("DeclinedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone");
            b.Property<Guid>("GroupId").HasColumnType("uuid");
            b.Property<DateTimeOffset?>("RevokedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("UsedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid?>("UsedByUserId").HasColumnType("uuid");
            b.HasKey("Id");
            b.HasIndex("CodeHash").IsUnique();
            b.HasIndex("CreatedByUserId");
            b.HasIndex("UsedByUserId");
            b.HasIndex("GroupId", "CreatedAt");
            b.ToTable("community_invites");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityKudos", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("ActivityKey").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid>("FromMembershipId").HasColumnType("uuid");
            b.Property<Guid>("GroupId").HasColumnType("uuid");
            b.Property<Guid>("TargetMembershipId").HasColumnType("uuid");
            b.HasKey("Id");
            b.HasIndex("TargetMembershipId");
            b.HasIndex("FromMembershipId", "ActivityKey").IsUnique();
            b.HasIndex("GroupId", "ActivityKey");
            b.ToTable("community_kudos");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityMembership", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Alias").IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            b.Property<Guid>("GroupId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("JoinedAt").HasColumnType("timestamp with time zone");
            b.Property<bool>("Muted").HasColumnType("boolean");
            b.Property<string>("Role").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            b.Property<DateTimeOffset?>("SharingDetailSince").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("SharingSince").HasColumnType("timestamp with time zone");
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.HasKey("Id");
            b.HasIndex("UserId");
            b.HasIndex("GroupId", "UserId").IsUnique();
            b.ToTable("community_memberships");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityProfile", b =>
        {
            b.Property<Guid>("UserId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("AcceptedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset?>("LastKudosPushAt").HasColumnType("timestamp with time zone");
            b.Property<bool>("NotifyChallenges").HasColumnType("boolean");
            b.Property<bool>("NotifyKudos").HasColumnType("boolean");
            b.Property<bool>("NotifyMembers").HasColumnType("boolean");
            b.Property<int>("RulesVersion").HasColumnType("integer");
            b.Property<DateTimeOffset?>("SuspendedAt").HasColumnType("timestamp with time zone");
            b.HasKey("UserId");
            b.ToTable("community_profiles");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityReport", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<string>("Alias").HasMaxLength(24).HasColumnType("character varying(24)");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid>("GroupId").HasColumnType("uuid");
            b.Property<string>("GroupName").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("Reason").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<Guid?>("ReportedUserId").HasColumnType("uuid");
            b.Property<Guid?>("ReporterUserId").HasColumnType("uuid");
            b.Property<string>("Resolution").HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<DateTimeOffset?>("ResolvedAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("CreatedAt");
            b.HasIndex("ReportedUserId");
            b.HasIndex("ReporterUserId");
            b.ToTable("community_reports");
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityBan", b =>
        {
            b.HasOne("Trazo.Domain.Community.CommunityGroup", null)
                .WithMany().HasForeignKey("GroupId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityBlock", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("BlockedUserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("BlockerUserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityChallenge", b =>
        {
            b.HasOne("Trazo.Domain.Community.CommunityGroup", null)
                .WithMany().HasForeignKey("GroupId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityGlobalEntry", b =>
        {
            b.HasOne("Trazo.Domain.Community.CommunityGlobalChallenge", null)
                .WithMany().HasForeignKey("ChallengeId").OnDelete(DeleteBehavior.Cascade).IsRequired().HasConstraintName("FK_community_global_entries_challenge");
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityInvite", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("CreatedByUserId").OnDelete(DeleteBehavior.SetNull);
            b.HasOne("Trazo.Domain.Community.CommunityGroup", null)
                .WithMany().HasForeignKey("GroupId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UsedByUserId").OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityKudos", b =>
        {
            b.HasOne("Trazo.Domain.Community.CommunityMembership", null)
                .WithMany().HasForeignKey("FromMembershipId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Community.CommunityGroup", null)
                .WithMany().HasForeignKey("GroupId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Community.CommunityMembership", null)
                .WithMany().HasForeignKey("TargetMembershipId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityMembership", b =>
        {
            b.HasOne("Trazo.Domain.Community.CommunityGroup", null)
                .WithMany().HasForeignKey("GroupId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityProfile", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
        modelBuilder.Entity("Trazo.Domain.Community.CommunityReport", b =>
        {
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("ReportedUserId").OnDelete(DeleteBehavior.SetNull);
            b.HasOne("Trazo.Domain.Identity.TrazoUser", null)
                .WithMany().HasForeignKey("ReporterUserId").OnDelete(DeleteBehavior.SetNull);
        });
    }
}

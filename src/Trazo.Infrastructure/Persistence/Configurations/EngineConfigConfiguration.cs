using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trazo.Domain.Engine;

namespace Trazo.Infrastructure.Persistence.Configurations;

public sealed class EngineContributionSetConfiguration : IEntityTypeConfiguration<EngineContributionSet>
{
    public void Configure(EntityTypeBuilder<EngineContributionSet> b)
    {
        b.ToTable("engine_contribution_sets");
        b.HasKey(x => x.Version);
        b.Property(x => x.Version).ValueGeneratedNever();
        b.Property(x => x.ContentJson).IsRequired().HasColumnType("text");
        b.Property(x => x.ContentHash).IsRequired().HasMaxLength(64);
        b.Property(x => x.Basis).IsRequired().HasMaxLength(30);
        b.Property(x => x.Note).IsRequired().HasMaxLength(500);
        b.Property(x => x.ProvenanceJson).HasColumnType("text");
    }
}

public sealed class EnginePriorityModelConfiguration : IEntityTypeConfiguration<EnginePriorityModel>
{
    public void Configure(EntityTypeBuilder<EnginePriorityModel> b)
    {
        b.ToTable("engine_priority_models");
        b.HasKey(x => x.Version);
        b.Property(x => x.Version).ValueGeneratedNever();
        b.Property(x => x.ContentJson).IsRequired().HasColumnType("text");
        b.Property(x => x.ContentHash).IsRequired().HasMaxLength(64);
        b.Property(x => x.Basis).IsRequired().HasMaxLength(30);
        b.Property(x => x.Note).IsRequired().HasMaxLength(500);
        b.Property(x => x.ProvenanceJson).HasColumnType("text");
    }
}

public sealed class EngineSelectionRuleConfiguration : IEntityTypeConfiguration<EngineSelectionRule>
{
    public void Configure(EntityTypeBuilder<EngineSelectionRule> b)
    {
        b.ToTable("engine_selection_rules");
        b.HasKey(x => x.Version);
        b.Property(x => x.Version).ValueGeneratedNever();
        b.Property(x => x.ContentJson).IsRequired().HasColumnType("text");
        b.Property(x => x.ContentHash).IsRequired().HasMaxLength(64);
        b.Property(x => x.Note).IsRequired().HasMaxLength(500);
    }
}

public sealed class EngineConfigConfiguration : IEntityTypeConfiguration<EngineConfigRow>
{
    public void Configure(EntityTypeBuilder<EngineConfigRow> b)
    {
        b.ToTable("engine_configs");
        b.HasKey(x => x.ConfigId);
        b.Property(x => x.ConfigId).ValueGeneratedNever();
        b.Property(x => x.EngineMin).IsRequired().HasMaxLength(40);
        b.Property(x => x.ChangeKind).IsRequired().HasMaxLength(20);
        b.Property(x => x.ConfigHash).IsRequired().HasMaxLength(64);
        b.Property(x => x.AuthorRole).IsRequired().HasMaxLength(30);
        b.Property(x => x.Note).IsRequired().HasMaxLength(500);
    }
}

public sealed class EngineActivationConfiguration : IEntityTypeConfiguration<EngineActivation>
{
    public void Configure(EntityTypeBuilder<EngineActivation> b)
    {
        b.ToTable("engine_activations");
        b.HasKey(x => x.Id);
        b.Property(x => x.ActivationId).IsRequired().HasMaxLength(60);
        b.Property(x => x.Scope).IsRequired().HasMaxLength(20);
        b.Property(x => x.ActorRole).IsRequired().HasMaxLength(30);
        b.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        b.HasIndex(x => x.ActivationId).IsUnique();
        b.HasIndex(x => new { x.Scope, x.ActivatedAt });
    }
}

public sealed class EngineAuditEventConfiguration : IEntityTypeConfiguration<EngineAuditEvent>
{
    public void Configure(EntityTypeBuilder<EngineAuditEvent> b)
    {
        b.ToTable("engine_audit_events");
        b.HasKey(x => x.Id);
        b.Property(x => x.EventId).IsRequired().HasMaxLength(40);
        b.Property(x => x.Operation).IsRequired().HasMaxLength(40);
        b.Property(x => x.Component).IsRequired().HasMaxLength(30);
        b.Property(x => x.ActorRole).IsRequired().HasMaxLength(30);
        b.Property(x => x.ProofKind).IsRequired().HasMaxLength(30);
        b.Property(x => x.HashesJson).IsRequired().HasMaxLength(1000);
        b.Property(x => x.Outcome).IsRequired().HasMaxLength(20);
        b.Property(x => x.RejectionReason).IsRequired().HasMaxLength(300);
        b.Property(x => x.Reference).IsRequired().HasMaxLength(500);
        b.Property(x => x.CorrelationId).IsRequired().HasMaxLength(64);
        b.HasIndex(x => x.EventId).IsUnique();
        b.HasIndex(x => x.OccurredAt);
        b.Property(x => x.AuditActorId).HasMaxLength(40);
        b.HasIndex(x => new { x.ActorUserId, x.OccurredAt });
        b.HasIndex(x => new { x.AuditActorId, x.OccurredAt });
        b.HasIndex(x => new { x.ConfigId, x.OccurredAt });
        b.HasIndex(x => new { x.Operation, x.OccurredAt });
    }
}

public sealed class EngineAuditActorConfiguration : IEntityTypeConfiguration<EngineAuditActor>
{
    public void Configure(EntityTypeBuilder<EngineAuditActor> b)
    {
        b.ToTable("engine_audit_actors");
        b.HasKey(x => x.UserId);
        b.Property(x => x.AuditActorId).IsRequired().HasMaxLength(40);
        b.HasIndex(x => x.AuditActorId).IsUnique();
        b.HasOne<Trazo.Domain.Identity.TrazoUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

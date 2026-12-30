using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trazo.Domain.Community;
using Trazo.Domain.Identity;

namespace Trazo.Infrastructure.Persistence.Configurations;

public sealed class CommunityProfileConfiguration : IEntityTypeConfiguration<CommunityProfile>
{
    public void Configure(EntityTypeBuilder<CommunityProfile> b)
    {
        b.ToTable("community_profiles");
        b.HasKey(x => x.UserId);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CommunityGroupConfiguration : IEntityTypeConfiguration<CommunityGroup>
{
    public void Configure(EntityTypeBuilder<CommunityGroup> b)
    {
        b.ToTable("community_groups");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(30).IsRequired();
        b.Property(x => x.Description).HasMaxLength(140);
    }
}

public sealed class CommunityMembershipConfiguration : IEntityTypeConfiguration<CommunityMembership>
{
    public void Configure(EntityTypeBuilder<CommunityMembership> b)
    {
        b.ToTable("community_memberships");
        b.HasKey(x => x.Id);
        b.Property(x => x.Alias).HasMaxLength(24).IsRequired();
        b.Property(x => x.Role).HasMaxLength(10).IsRequired();
        b.HasIndex(x => new { x.GroupId, x.UserId }).IsUnique();
        b.HasIndex(x => x.UserId);
        b.HasOne<CommunityGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CommunityInviteConfiguration : IEntityTypeConfiguration<CommunityInvite>
{
    public void Configure(EntityTypeBuilder<CommunityInvite> b)
    {
        b.ToTable("community_invites");
        b.HasKey(x => x.Id);
        b.Property(x => x.CodeHash).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.CodeHash).IsUnique();
        b.HasIndex(x => new { x.GroupId, x.CreatedAt });
        b.HasOne<CommunityGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.UsedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class CommunityBanConfiguration : IEntityTypeConfiguration<CommunityBan>
{
    public void Configure(EntityTypeBuilder<CommunityBan> b)
    {
        b.ToTable("community_bans");
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.GroupId, x.UserId }).IsUnique();
        b.HasOne<CommunityGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CommunityKudosConfiguration : IEntityTypeConfiguration<CommunityKudos>
{
    public void Configure(EntityTypeBuilder<CommunityKudos> b)
    {
        b.ToTable("community_kudos");
        b.HasKey(x => x.Id);
        b.Property(x => x.ActivityKey).HasMaxLength(64).IsRequired();
        b.HasIndex(x => new { x.FromMembershipId, x.ActivityKey }).IsUnique();
        b.HasIndex(x => new { x.GroupId, x.ActivityKey });
        b.HasOne<CommunityGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CommunityMembership>().WithMany().HasForeignKey(x => x.TargetMembershipId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CommunityMembership>().WithMany().HasForeignKey(x => x.FromMembershipId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CommunityBlockConfiguration : IEntityTypeConfiguration<CommunityBlock>
{
    public void Configure(EntityTypeBuilder<CommunityBlock> b)
    {
        b.ToTable("community_blocks");
        b.HasKey(x => x.Id);
        b.Property(x => x.Label).HasMaxLength(24).IsRequired();
        b.HasIndex(x => new { x.BlockerUserId, x.BlockedUserId }).IsUnique();
        b.HasIndex(x => x.BlockedUserId);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.BlockerUserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.BlockedUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CommunityReportConfiguration : IEntityTypeConfiguration<CommunityReport>
{
    public void Configure(EntityTypeBuilder<CommunityReport> b)
    {
        b.ToTable("community_reports");
        b.HasKey(x => x.Id);
        b.Property(x => x.GroupName).HasMaxLength(30).IsRequired();
        b.Property(x => x.Alias).HasMaxLength(24);
        b.Property(x => x.Reason).HasMaxLength(20).IsRequired();
        b.Property(x => x.Resolution).HasMaxLength(20);
        b.HasIndex(x => x.CreatedAt);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.ReporterUserId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.ReportedUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class CommunityChallengeConfiguration : IEntityTypeConfiguration<CommunityChallenge>
{
    public void Configure(EntityTypeBuilder<CommunityChallenge> b)
    {
        b.ToTable("community_challenges");
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasMaxLength(20).IsRequired();
        b.HasIndex(x => new { x.GroupId, x.Month, x.Kind }).IsUnique();
        b.HasOne<CommunityGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CommunityGlobalChallengeConfiguration : IEntityTypeConfiguration<CommunityGlobalChallenge>
{
    public void Configure(EntityTypeBuilder<CommunityGlobalChallenge> b)
    {
        b.ToTable("community_global_challenges");
        b.HasKey(x => x.Id);
        b.Property(x => x.TitleEs).HasMaxLength(60).IsRequired();
        b.Property(x => x.TitleEn).HasMaxLength(60).IsRequired();
        b.Property(x => x.TextEs).HasMaxLength(300).IsRequired();
        b.Property(x => x.TextEn).HasMaxLength(300).IsRequired();
        b.Property(x => x.Icon).HasMaxLength(20).IsRequired();
        b.Property(x => x.Color).HasMaxLength(10).IsRequired();
        b.Property(x => x.Metric).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.EndsOn);
    }
}

public sealed class CommunityGlobalEntryConfiguration : IEntityTypeConfiguration<CommunityGlobalEntry>
{
    public void Configure(EntityTypeBuilder<CommunityGlobalEntry> b)
    {
        b.ToTable("community_global_entries");
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.UserId, x.ChallengeId }).IsUnique();
        b.HasIndex(x => x.ChallengeId);
        b.HasOne<CommunityGlobalChallenge>().WithMany().HasForeignKey(x => x.ChallengeId).OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_community_global_entries_challenge");
        b.HasOne<TrazoUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

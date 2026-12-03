using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trazo.Domain.Energy;

namespace Trazo.Infrastructure.Persistence.Configurations;

public sealed class BodyProfileConfiguration : IEntityTypeConfiguration<BodyProfile>
{
    public void Configure(EntityTypeBuilder<BodyProfile> b)
    {
        b.ToTable("body_profiles");
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();
        b.Property(x => x.WeightKg).HasPrecision(5, 1);
        b.Property(x => x.Sex).HasMaxLength(6);
    }
}

public sealed class CardioActivityConfiguration : IEntityTypeConfiguration<CardioActivity>
{
    public void Configure(EntityTypeBuilder<CardioActivity> b)
    {
        b.ToTable("cardio_activities");
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasMaxLength(8).IsRequired();
        b.Property(x => x.Stroke).HasMaxLength(12);
        b.Property(x => x.BikeType).HasMaxLength(16);
        b.HasIndex(x => new { x.UserId, x.ClientRequestId }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.Date });
    }
}

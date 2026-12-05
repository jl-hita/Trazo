using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trazo.Domain.Planning;

namespace Trazo.Infrastructure.Persistence.Configurations;

public sealed class PainHoldConfiguration : IEntityTypeConfiguration<PainHold>
{
    public void Configure(EntityTypeBuilder<PainHold> b)
    {
        b.ToTable("pain_holds");
        b.HasKey(x => x.Id);
        b.Property(x => x.ExerciseId).HasMaxLength(100);
        b.HasIndex(x => new { x.UserId, x.ResolvedAt });
    }
}

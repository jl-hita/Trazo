using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trazo.Domain.Planning;

namespace Trazo.Infrastructure.Persistence.Configurations;

public sealed class ExerciseNoteConfiguration : IEntityTypeConfiguration<ExerciseNote>
{
    public void Configure(EntityTypeBuilder<ExerciseNote> b)
    {
        b.ToTable("exercise_notes");
        b.HasKey(x => new { x.UserId, x.ExerciseId });
        b.Property(x => x.ExerciseId).HasMaxLength(100);
        b.Property(x => x.Text).HasMaxLength(ExerciseNote.MaxLength).IsRequired();
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trazo.Domain.Planning;

namespace Trazo.Infrastructure.Persistence.Configurations;

public sealed class ImportedWorkoutConfiguration : IEntityTypeConfiguration<ImportedWorkout>
{
    public void Configure(EntityTypeBuilder<ImportedWorkout> b)
    {
        b.ToTable("imported_workouts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Source).HasMaxLength(8).IsRequired();
        b.Property(x => x.Key).HasMaxLength(64).IsRequired();
        b.Property(x => x.Title).HasMaxLength(120).IsRequired();
        b.HasMany(x => x.Sets).WithOne().HasForeignKey(x => x.ImportedWorkoutId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.UserId, x.Key }).IsUnique();
    }
}

public sealed class ImportedSetConfiguration : IEntityTypeConfiguration<ImportedSet>
{
    public void Configure(EntityTypeBuilder<ImportedSet> b)
    {
        b.ToTable("imported_sets");
        b.HasKey(x => x.Id);
        b.Property(x => x.ExerciseId).HasMaxLength(100);
        b.Property(x => x.ExerciseName).HasMaxLength(120).IsRequired();
        b.Property(x => x.WeightKg).HasPrecision(7, 2);
        b.Property(x => x.Rir).HasPrecision(3, 1);
        b.HasIndex(x => x.ImportedWorkoutId);
    }
}

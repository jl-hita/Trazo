using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// How much a set of each exercise counts for each muscle, and its hypertrophy repetition ranges. Purely additive: existing rows start
/// empty, the exercise seed applied right after the migrations fills its exercises, and an exercise outside the seed keeps working with
/// the engine's defaults. A previous version still running during a rolling deploy ignores the new columns, and its inserts get the
/// column default.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261213100000_ExerciseStimulusAndRepRanges")]
public sealed class ExerciseStimulusAndRepRanges : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE exercise_catalog
            ADD COLUMN IF NOT EXISTS "MuscleContributions" jsonb NOT NULL DEFAULT '{}',
            ADD COLUMN IF NOT EXISTS "PreferredMinRepetitions" integer NULL,
            ADD COLUMN IF NOT EXISTS "PreferredMaxRepetitions" integer NULL,
            ADD COLUMN IF NOT EXISTS "AllowedMinRepetitions" integer NULL,
            ADD COLUMN IF NOT EXISTS "AllowedMaxRepetitions" integer NULL;
    """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE exercise_catalog
            DROP COLUMN IF EXISTS "MuscleContributions",
            DROP COLUMN IF EXISTS "PreferredMinRepetitions", DROP COLUMN IF EXISTS "PreferredMaxRepetitions",
            DROP COLUMN IF EXISTS "AllowedMinRepetitions", DROP COLUMN IF EXISTS "AllowedMaxRepetitions";
    """);
}

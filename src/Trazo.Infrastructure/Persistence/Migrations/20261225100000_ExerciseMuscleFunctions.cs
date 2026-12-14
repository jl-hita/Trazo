using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// The catalog states which functions of its muscles an exercise serves. Every row starts with none; the seed fills them on startup.
/// Nothing stored about plans or workouts changes, and reverting only drops this column.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261225100000_ExerciseMuscleFunctions")]
public sealed class ExerciseMuscleFunctions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""ALTER TABLE exercise_catalog ADD COLUMN "MuscleFunctions" jsonb NOT NULL DEFAULT '{}'::jsonb;""");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""ALTER TABLE exercise_catalog DROP COLUMN IF EXISTS "MuscleFunctions";""");
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// A workout log can keep what its owner answered about the next weight they have. Every existing log keeps none: nothing is read
/// from what was lifted, and no row changes. Reverting drops only those answers, and the application then asks again.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261224100000_WorkoutLoadAnswers")]
public sealed class WorkoutLoadAnswers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""ALTER TABLE workout_logs ADD COLUMN "LoadAnswersJson" text NULL;""");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""ALTER TABLE workout_logs DROP COLUMN IF EXISTS "LoadAnswersJson";""");
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// The generation rules of the prebuilt program a plan was started from. Existing rows stay empty and generate as before, with
/// one exception: a plan of the 25-minute express program, the only recipe with a rule of its own until now, could not generate
/// its next block without it. Those plans are recognised by the name the program gave them. A previous version still running
/// during a rolling deploy ignores the column.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261214100000_PlanGenerationStrategy")]
public sealed class PlanGenerationStrategy : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE training_plans ADD COLUMN IF NOT EXISTS "GenerationStrategyJson" text NULL;

        UPDATE training_plans
        SET "GenerationStrategyJson" = '{"programId":"express-hypertrophy-3","version":1,"minimumSessionMinutes":25}'
        WHERE "GenerationStrategyJson" IS NULL AND "Origin" = 'Generated' AND "MacrocycleName" = 'Hipertrofia exprés · 3 días';
    """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE training_plans DROP COLUMN IF EXISTS "GenerationStrategyJson";
    """);
}

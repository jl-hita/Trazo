using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// A generated plan remembers the families of lift its owner wants to get stronger at (JSON text, "[]" when none). Every existing plan
/// gets "[]", which is what it has always been: no row is reinterpreted and no block already generated changes.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261223100000_PlanPriorityLifts")]
public sealed class PlanPriorityLifts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE training_plans ADD COLUMN "PriorityLifts" text NOT NULL DEFAULT '[]';
            ALTER TABLE training_plans ALTER COLUMN "PriorityLifts" DROP DEFAULT;
        """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""ALTER TABLE training_plans DROP COLUMN IF EXISTS "PriorityLifts";""");
    }
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// A plan the user wrote may say nothing about its goal or level. Existing rows keep their values and are marked as unverified: no
/// data is rewritten. The default of the new column covers a previous version still inserting during a rolling deploy.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261222100000_ManualPlanObjective")]
public sealed class ManualPlanObjective : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE training_plans ALTER COLUMN "Goal" DROP NOT NULL;
            ALTER TABLE training_plans ALTER COLUMN "Experience" DROP NOT NULL;
            ALTER TABLE training_plans ADD COLUMN "ObjectiveDeclaration" character varying(20) NOT NULL DEFAULT 'LegacyUnverified';
        """);

    // Going back needs a value in every row; the previous version only knew these two defaults.
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            UPDATE training_plans SET "Goal" = 'GeneralFitness' WHERE "Goal" IS NULL;
            UPDATE training_plans SET "Experience" = 'Intermediate' WHERE "Experience" IS NULL;
            ALTER TABLE training_plans ALTER COLUMN "Goal" SET NOT NULL;
            ALTER TABLE training_plans ALTER COLUMN "Experience" SET NOT NULL;
            ALTER TABLE training_plans DROP COLUMN "ObjectiveDeclaration";
        """);
}

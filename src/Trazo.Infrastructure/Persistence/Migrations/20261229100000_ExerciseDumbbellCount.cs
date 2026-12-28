using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// How many dumbbells carry one set of an exercise (1 or 2; null when it is not a dumbbell exercise or has not been classified): one nullable column, no default, no rewrite of
/// any row. A previous version of the code that is still running ignores it. The seeder fills it from the reviewed classification of the seed. Reverting drops the column.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261229100000_ExerciseDumbbellCount")]
public sealed class ExerciseDumbbellCount : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE exercise_catalog ADD COLUMN IF NOT EXISTS \"DumbbellCount\" integer NULL;");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE exercise_catalog DROP COLUMN IF EXISTS \"DumbbellCount\";");
}

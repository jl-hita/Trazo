using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// What the weight of a set means for each exercise (External, Bodyweight, BodyweightLoadable, Assisted). A new column with a default: no
/// row is rewritten and a previous version still running during a rolling deploy ignores it. The catalog seed states the mode of
/// every exercise on the next start; until then the bodyweight ones are marked Bodyweight.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261217100000_ExerciseLoadMode")]
public sealed class ExerciseLoadMode : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE exercise_catalog ADD COLUMN IF NOT EXISTS "LoadMode" character varying(24) NOT NULL DEFAULT 'External';
        UPDATE exercise_catalog SET "LoadMode" = 'Bodyweight' WHERE "IsBodyweight" AND "LoadMode" = 'External';
    """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE exercise_catalog DROP COLUMN IF EXISTS "LoadMode";
    """);
}

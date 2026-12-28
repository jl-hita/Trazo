using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// What the repetitions of a one-sided exercise mean in a log: 0 = not stated (every log that exists, never reinterpreted), 1 = per side. One column with a default, no rewrite of
/// any row; a previous version of the code ignores it. Reverting drops it (and loses only the marker).
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261229140000_WorkoutRepetitionConvention")]
public sealed class WorkoutRepetitionConvention : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE workout_logs ADD COLUMN IF NOT EXISTS \"RepetitionConvention\" integer NOT NULL DEFAULT 0;");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE workout_logs DROP COLUMN IF EXISTS \"RepetitionConvention\";");
}

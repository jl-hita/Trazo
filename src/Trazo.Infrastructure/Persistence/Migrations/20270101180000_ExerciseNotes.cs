using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>The person's notes about exercises. One new table, which a previous version of the code ignores.</summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20270101180000_ExerciseNotes")]
public sealed class ExerciseNotes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE IF NOT EXISTS exercise_notes (
            "UserId" uuid NOT NULL, "ExerciseId" character varying(100) NOT NULL, "Text" character varying(200) NOT NULL,
            "UpdatedAt" timestamp with time zone NOT NULL, CONSTRAINT "PK_exercise_notes" PRIMARY KEY ("UserId", "ExerciseId"));
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("DROP TABLE IF EXISTS exercise_notes;");
}

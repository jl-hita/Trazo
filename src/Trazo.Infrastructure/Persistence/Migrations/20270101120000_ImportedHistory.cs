using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>History brought from another app. Two new tables, which a previous version of the code ignores.</summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20270101120000_ImportedHistory")]
public sealed class ImportedHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE IF NOT EXISTS imported_workouts (
            "Id" uuid NOT NULL CONSTRAINT "PK_imported_workouts" PRIMARY KEY,
            "UserId" uuid NOT NULL, "Source" character varying(8) NOT NULL, "Key" character varying(64) NOT NULL,
            "Title" character varying(120) NOT NULL, "PerformedAt" timestamp with time zone NOT NULL, "ImportedAt" timestamp with time zone NOT NULL);
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_imported_workouts_UserId_Key" ON imported_workouts ("UserId", "Key");
        CREATE TABLE IF NOT EXISTS imported_sets (
            "Id" uuid NOT NULL CONSTRAINT "PK_imported_sets" PRIMARY KEY,
            "ImportedWorkoutId" uuid NOT NULL, "ExerciseId" character varying(100) NULL, "ExerciseName" character varying(120) NOT NULL,
            "Position" integer NOT NULL, "SetNumber" integer NOT NULL, "WeightKg" numeric(7,2) NULL, "Repetitions" integer NOT NULL, "Rir" numeric(3,1) NULL,
            CONSTRAINT "FK_imported_sets_imported_workouts_ImportedWorkoutId" FOREIGN KEY ("ImportedWorkoutId")
                REFERENCES imported_workouts ("Id") ON DELETE CASCADE);
        CREATE INDEX IF NOT EXISTS "IX_imported_sets_ImportedWorkoutId" ON imported_sets ("ImportedWorkoutId");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
        "DROP TABLE IF EXISTS imported_sets; DROP TABLE IF EXISTS imported_workouts;");
}

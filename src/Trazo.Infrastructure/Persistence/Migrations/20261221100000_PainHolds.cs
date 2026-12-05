using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// Pain holds, closed only by the person. Purely additive (one new table), so a previous version still running during a rolling
/// deploy is not affected.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261221100000_PainHolds")]
public sealed class PainHolds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            CREATE TABLE pain_holds (
                "Id" uuid PRIMARY KEY,
                "UserId" uuid NOT NULL,
                "ExerciseId" character varying(100) NULL,
                "OpenedAt" timestamp with time zone NOT NULL,
                "SourceWorkoutLogId" uuid NULL,
                "ResolvedAt" timestamp with time zone NULL
            );
            CREATE INDEX "IX_pain_holds_UserId_ResolvedAt" ON pain_holds ("UserId", "ResolvedAt");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("DROP TABLE IF EXISTS pain_holds;");
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// Optional body data and endurance activities, for the estimate of energy expenditure (docs/energy-estimate.md). Purely additive
/// (two new tables), so a previous version that is still running during a rolling deploy is not affected.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261219100000_EnergyEstimate")]
public sealed class EnergyEstimate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE body_profiles (
                "UserId" uuid PRIMARY KEY,
                "WeightKg" numeric(5,1) NOT NULL,
                "HeightCm" integer NULL,
                "Sex" character varying(6) NULL,
                "BirthYear" integer NULL,
                "UpdatedAt" timestamp with time zone NOT NULL
            );
            CREATE TABLE cardio_activities (
                "Id" uuid PRIMARY KEY,
                "UserId" uuid NOT NULL,
                "Date" date NOT NULL,
                "Kind" character varying(8) NOT NULL,
                "Minutes" integer NOT NULL,
                "DistanceMeters" integer NULL,
                "AverageWatts" integer NULL,
                "Stroke" character varying(12) NULL,
                "Hard" boolean NOT NULL,
                "ClientRequestId" uuid NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL
            );
            CREATE UNIQUE INDEX "IX_cardio_activities_UserId_ClientRequestId" ON cardio_activities ("UserId", "ClientRequestId");
            CREATE INDEX "IX_cardio_activities_UserId_Date" ON cardio_activities ("UserId", "Date");
        """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE IF EXISTS body_profiles; DROP TABLE IF EXISTS cardio_activities;");
    }
}

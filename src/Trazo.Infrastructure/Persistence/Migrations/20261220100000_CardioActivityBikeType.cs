using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>Adds optional bicycle modality metadata without changing existing activity records.</summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261220100000_CardioActivityBikeType")]
public sealed class CardioActivityBikeType : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>(
            name: "BikeType",
            table: "cardio_activities",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "BikeType", table: "cardio_activities");
}

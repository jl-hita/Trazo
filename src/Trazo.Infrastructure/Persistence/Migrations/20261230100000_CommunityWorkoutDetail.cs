using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// The separate permission to show which muscles and exercises were trained in a Community group. One nullable column, so nobody has it on; a
/// previous version of the code ignores it. Reverting drops it (and turns the detail off for everyone).
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261230100000_CommunityWorkoutDetail")]
public sealed class CommunityWorkoutDetail : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE community_memberships ADD COLUMN IF NOT EXISTS \"SharingDetailSince\" timestamp with time zone NULL;");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE community_memberships DROP COLUMN IF EXISTS \"SharingDetailSince\";");
}

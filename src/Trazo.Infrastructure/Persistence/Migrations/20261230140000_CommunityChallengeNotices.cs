using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// When a challenge's two notices went out: reached and ending soon. Two nullable columns a previous version of the code ignores. Challenges
/// already reached count as told, so nobody gets an old notice.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261230140000_CommunityChallengeNotices")]
public sealed class CommunityChallengeNotices : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
        "ALTER TABLE community_challenges ADD COLUMN IF NOT EXISTS \"NotifiedAt\" timestamp with time zone NULL;" +
        "ALTER TABLE community_challenges ADD COLUMN IF NOT EXISTS \"ReminderSentAt\" timestamp with time zone NULL;" +
        "UPDATE community_challenges SET \"NotifiedAt\" = \"AchievedAt\" WHERE \"AchievedAt\" IS NOT NULL AND \"NotifiedAt\" IS NULL;");

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
        "ALTER TABLE community_challenges DROP COLUMN IF EXISTS \"NotifiedAt\";" +
        "ALTER TABLE community_challenges DROP COLUMN IF EXISTS \"ReminderSentAt\";");
}

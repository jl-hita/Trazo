using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>The challenges for everyone and who joined them. Two new tables a previous version of the code ignores.</summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261230200000_CommunityGlobalChallenges")]
public sealed class CommunityGlobalChallenges : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE IF NOT EXISTS community_global_challenges (
            "Id" uuid NOT NULL CONSTRAINT "PK_community_global_challenges" PRIMARY KEY,
            "TitleEs" character varying(60) NOT NULL, "TitleEn" character varying(60) NOT NULL,
            "TextEs" character varying(300) NOT NULL, "TextEn" character varying(300) NOT NULL,
            "Icon" character varying(20) NOT NULL, "Color" character varying(10) NOT NULL, "Metric" character varying(20) NOT NULL,
            "MinPerWeek" integer NOT NULL, "StartsOn" date NOT NULL, "EndsOn" date NOT NULL,
            "Target1" integer NOT NULL, "Target2" integer NULL, "Target3" integer NULL, "CreatedAt" timestamp with time zone NOT NULL);
        CREATE INDEX IF NOT EXISTS "IX_community_global_challenges_EndsOn" ON community_global_challenges ("EndsOn");
        CREATE TABLE IF NOT EXISTS community_global_entries (
            "Id" uuid NOT NULL CONSTRAINT "PK_community_global_entries" PRIMARY KEY,
            "ChallengeId" uuid NOT NULL, "UserId" uuid NOT NULL, "JoinedAt" timestamp with time zone NOT NULL,
            "Level" integer NOT NULL, "AchievedAt" timestamp with time zone NULL,
            CONSTRAINT "FK_community_global_entries_challenge" FOREIGN KEY ("ChallengeId")
                REFERENCES community_global_challenges ("Id") ON DELETE CASCADE,
            CONSTRAINT "FK_community_global_entries_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE);
        CREATE INDEX IF NOT EXISTS "IX_community_global_entries_ChallengeId" ON community_global_entries ("ChallengeId");
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_community_global_entries_UserId_ChallengeId" ON community_global_entries ("UserId", "ChallengeId");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
        "DROP TABLE IF EXISTS community_global_entries; DROP TABLE IF EXISTS community_global_challenges;");
}

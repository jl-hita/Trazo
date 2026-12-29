using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// TRAZO Community (docs/community.md). Additive: nine new tables, no existing table or row is touched, so a previous version of the API
/// ignores them. Reverting drops them with everything written in Community; no training data is involved.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261229180000_CommunityV1")]
public sealed class CommunityV1 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            CREATE TABLE community_groups (
                "Id" uuid NOT NULL,
                "Name" character varying(30) NOT NULL,
                "Description" character varying(140),
                "CreatedAt" timestamp with time zone NOT NULL,
                "UpdatedAt" timestamp with time zone NOT NULL,
                CONSTRAINT "PK_community_groups" PRIMARY KEY ("Id")
            );
            CREATE TABLE community_challenges (
                "Id" uuid NOT NULL,
                "GroupId" uuid NOT NULL,
                "Kind" character varying(20) NOT NULL,
                "Target" integer NOT NULL,
                "Month" date NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                "AchievedAt" timestamp with time zone,
                "ClosedAt" timestamp with time zone,
                "FinalValue" integer,
                "FinalGoal" integer,
                CONSTRAINT "PK_community_challenges" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_community_challenges_community_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES community_groups ("Id") ON DELETE CASCADE
            );
            CREATE TABLE community_bans (
                "Id" uuid NOT NULL,
                "GroupId" uuid NOT NULL,
                "UserId" uuid NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                CONSTRAINT "PK_community_bans" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_community_bans_community_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES community_groups ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_community_bans_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
            );
            CREATE TABLE community_blocks (
                "Id" uuid NOT NULL,
                "BlockerUserId" uuid NOT NULL,
                "BlockedUserId" uuid NOT NULL,
                "Label" character varying(24) NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                CONSTRAINT "PK_community_blocks" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_community_blocks_users_BlockedUserId" FOREIGN KEY ("BlockedUserId") REFERENCES users ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_community_blocks_users_BlockerUserId" FOREIGN KEY ("BlockerUserId") REFERENCES users ("Id") ON DELETE CASCADE
            );
            CREATE TABLE community_invites (
                "Id" uuid NOT NULL,
                "GroupId" uuid NOT NULL,
                "CodeHash" character varying(64) NOT NULL,
                "CreatedByUserId" uuid,
                "CreatedAt" timestamp with time zone NOT NULL,
                "ExpiresAt" timestamp with time zone NOT NULL,
                "RevokedAt" timestamp with time zone,
                "UsedAt" timestamp with time zone,
                "UsedByUserId" uuid,
                "DeclinedAt" timestamp with time zone,
                CONSTRAINT "PK_community_invites" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_community_invites_community_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES community_groups ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_community_invites_users_CreatedByUserId" FOREIGN KEY ("CreatedByUserId") REFERENCES users ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_community_invites_users_UsedByUserId" FOREIGN KEY ("UsedByUserId") REFERENCES users ("Id") ON DELETE SET NULL
            );
            CREATE TABLE community_memberships (
                "Id" uuid NOT NULL,
                "GroupId" uuid NOT NULL,
                "UserId" uuid NOT NULL,
                "Alias" character varying(24) NOT NULL,
                "Role" character varying(10) NOT NULL,
                "JoinedAt" timestamp with time zone NOT NULL,
                "SharingSince" timestamp with time zone,
                "Muted" boolean NOT NULL,
                CONSTRAINT "PK_community_memberships" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_community_memberships_community_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES community_groups ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_community_memberships_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
            );
            CREATE TABLE community_profiles (
                "UserId" uuid NOT NULL,
                "AcceptedAt" timestamp with time zone NOT NULL,
                "RulesVersion" integer NOT NULL,
                "NotifyKudos" boolean NOT NULL,
                "NotifyMembers" boolean NOT NULL,
                "NotifyChallenges" boolean NOT NULL,
                "LastKudosPushAt" timestamp with time zone,
                "SuspendedAt" timestamp with time zone,
                CONSTRAINT "PK_community_profiles" PRIMARY KEY ("UserId"),
                CONSTRAINT "FK_community_profiles_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
            );
            CREATE TABLE community_reports (
                "Id" uuid NOT NULL,
                "ReporterUserId" uuid,
                "GroupId" uuid NOT NULL,
                "ReportedUserId" uuid,
                "GroupName" character varying(30) NOT NULL,
                "Alias" character varying(24),
                "Reason" character varying(20) NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                "ResolvedAt" timestamp with time zone,
                "Resolution" character varying(20),
                CONSTRAINT "PK_community_reports" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_community_reports_users_ReportedUserId" FOREIGN KEY ("ReportedUserId") REFERENCES users ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_community_reports_users_ReporterUserId" FOREIGN KEY ("ReporterUserId") REFERENCES users ("Id") ON DELETE SET NULL
            );
            CREATE TABLE community_kudos (
                "Id" uuid NOT NULL,
                "GroupId" uuid NOT NULL,
                "ActivityKey" character varying(64) NOT NULL,
                "TargetMembershipId" uuid NOT NULL,
                "FromMembershipId" uuid NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                CONSTRAINT "PK_community_kudos" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_community_kudos_community_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES community_groups ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_community_kudos_community_memberships_FromMembershipId" FOREIGN KEY ("FromMembershipId") REFERENCES community_memberships ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_community_kudos_community_memberships_TargetMembershipId" FOREIGN KEY ("TargetMembershipId") REFERENCES community_memberships ("Id") ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX "IX_community_bans_GroupId_UserId" ON community_bans ("GroupId", "UserId");
            CREATE INDEX "IX_community_bans_UserId" ON community_bans ("UserId");
            CREATE INDEX "IX_community_blocks_BlockedUserId" ON community_blocks ("BlockedUserId");
            CREATE UNIQUE INDEX "IX_community_blocks_BlockerUserId_BlockedUserId" ON community_blocks ("BlockerUserId", "BlockedUserId");
            CREATE UNIQUE INDEX "IX_community_challenges_GroupId_Month_Kind" ON community_challenges ("GroupId", "Month", "Kind");
            CREATE UNIQUE INDEX "IX_community_invites_CodeHash" ON community_invites ("CodeHash");
            CREATE INDEX "IX_community_invites_CreatedByUserId" ON community_invites ("CreatedByUserId");
            CREATE INDEX "IX_community_invites_GroupId_CreatedAt" ON community_invites ("GroupId", "CreatedAt");
            CREATE INDEX "IX_community_invites_UsedByUserId" ON community_invites ("UsedByUserId");
            CREATE UNIQUE INDEX "IX_community_kudos_FromMembershipId_ActivityKey" ON community_kudos ("FromMembershipId", "ActivityKey");
            CREATE INDEX "IX_community_kudos_GroupId_ActivityKey" ON community_kudos ("GroupId", "ActivityKey");
            CREATE INDEX "IX_community_kudos_TargetMembershipId" ON community_kudos ("TargetMembershipId");
            CREATE UNIQUE INDEX "IX_community_memberships_GroupId_UserId" ON community_memberships ("GroupId", "UserId");
            CREATE INDEX "IX_community_memberships_UserId" ON community_memberships ("UserId");
            CREATE INDEX "IX_community_reports_CreatedAt" ON community_reports ("CreatedAt");
            CREATE INDEX "IX_community_reports_ReportedUserId" ON community_reports ("ReportedUserId");
            CREATE INDEX "IX_community_reports_ReporterUserId" ON community_reports ("ReporterUserId");
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS community_kudos;
            DROP TABLE IF EXISTS community_challenges;
            DROP TABLE IF EXISTS community_bans;
            DROP TABLE IF EXISTS community_blocks;
            DROP TABLE IF EXISTS community_invites;
            DROP TABLE IF EXISTS community_memberships;
            DROP TABLE IF EXISTS community_profiles;
            DROP TABLE IF EXISTS community_reports;
            DROP TABLE IF EXISTS community_groups;
            """);
}

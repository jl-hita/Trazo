using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// The audit pseudonym. Additive: a table that ties an account to a random audit identifier (deleted with the account, by foreign key cascade) and a nullable column
/// on the events that holds that identifier instead of the account id. Installations that already hold events written with the account id are converted in the
/// same transaction (<see cref="EngineAuditActorBackfill"/>); where there are none, as in production, that statement changes nothing. The append-only triggers are
/// not altered. Reverting drops the table and the column; events written after this migration lose their actor identifier, never gain an account id.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261228140000_EngineAuditActors")]
public sealed class EngineAuditActors : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE engine_audit_actors (
                "UserId" uuid NOT NULL PRIMARY KEY REFERENCES users ("Id") ON DELETE CASCADE,
                "AuditActorId" character varying(40) NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL
            );
            CREATE UNIQUE INDEX "IX_engine_audit_actors_AuditActorId" ON engine_audit_actors ("AuditActorId");
            ALTER TABLE engine_audit_events ADD COLUMN "AuditActorId" character varying(40) NULL;
            CREATE INDEX "IX_engine_audit_events_AuditActorId_OccurredAt" ON engine_audit_events ("AuditActorId", "OccurredAt");
            """);
        migrationBuilder.Sql(EngineAuditActorBackfill.Sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_engine_audit_events_AuditActorId_OccurredAt";
            ALTER TABLE engine_audit_events DROP COLUMN IF EXISTS "AuditActorId";
            DROP TABLE IF EXISTS engine_audit_actors;
            """);
}

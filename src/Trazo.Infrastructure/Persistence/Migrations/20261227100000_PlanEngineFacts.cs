using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// What the selection engine itself recorded when it placed each exercise (F13.5): one new table, no change to an existing one, so a previous version of the code that is still running during
/// a rolling deploy is unaffected (it neither reads nor writes it). Rows are never updated: a trigger refuses UPDATE (and TRUNCATE). They are deleted only with their session or plan through the
/// foreign keys, which is what removing a user's data needs. Reverting drops the table, which loses only explanations, never a plan.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261227100000_PlanEngineFacts")]
public sealed class PlanEngineFacts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            CREATE TABLE plan_engine_facts (
                "Id" uuid PRIMARY KEY,
                "PlanId" uuid NOT NULL REFERENCES training_plans ("Id") ON DELETE CASCADE,
                "SessionId" uuid NOT NULL REFERENCES planned_sessions ("Id") ON DELETE CASCADE,
                "ExerciseId" character varying(100) NOT NULL,
                "GenerationId" uuid NOT NULL,
                "Origin" character varying(20) NOT NULL,
                "AdaptationId" uuid NULL REFERENCES plan_adaptations ("Id") ON DELETE CASCADE,
                "EngineVersion" character varying(40) NOT NULL,
                "SchemaVersion" integer NOT NULL,
                "Truncated" boolean NOT NULL,
                "FactsJson" text NOT NULL,
                "RecordedAt" timestamp with time zone NOT NULL
            );
            CREATE UNIQUE INDEX "IX_plan_engine_facts_SessionId_ExerciseId" ON plan_engine_facts ("SessionId", "ExerciseId");
            CREATE INDEX "IX_plan_engine_facts_PlanId" ON plan_engine_facts ("PlanId");
            CREATE INDEX "IX_plan_engine_facts_AdaptationId" ON plan_engine_facts ("AdaptationId");

            CREATE FUNCTION plan_engine_facts_immutable() RETURNS trigger AS $$
            BEGIN
                RAISE EXCEPTION 'plan_engine_facts is append-only: % is not allowed.', TG_OP;
            END;
            $$ LANGUAGE plpgsql;
            CREATE TRIGGER plan_engine_facts_no_update BEFORE UPDATE ON plan_engine_facts
                FOR EACH ROW EXECUTE FUNCTION plan_engine_facts_immutable();
            CREATE TRIGGER plan_engine_facts_no_truncate BEFORE TRUNCATE ON plan_engine_facts
                FOR EACH STATEMENT EXECUTE FUNCTION plan_engine_facts_immutable();
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS plan_engine_facts;
            DROP FUNCTION IF EXISTS plan_engine_facts_immutable();
            """);
}

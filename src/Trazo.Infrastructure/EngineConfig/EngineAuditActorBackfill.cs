namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// One-time conversion, run by the migration that introduces the audit pseudonym (and by a test that builds the legacy state first), for installations that
/// already hold events written with the account id. It gives every account id found a pseudonym (the existing one if the account has it, else a new random one),
/// then rewrites the three places that carried the id: the events (ActorUserId becomes null and AuditActorId is set), the configuration notes
/// ("Author &lt;id&gt;") and the activation lines ("actor &lt;id&gt;"). The tables are append-only, so their triggers are disabled for the length of this
/// statement, inside the migration's transaction, and enabled again; nothing else is touched.
///
/// Limits, stated and tested: only an id written in the canonical lower-case text form is found in the notes, and the pseudonym of an account that was already
/// deleted is new (the link is already unrecoverable, which is the point). Production has no such rows: the governance operations were never switched on there.
/// </summary>
public static class EngineAuditActorBackfill
{
    public const string Sql = """
        DO $backfill$
        DECLARE
            legacy record;
        BEGIN
            CREATE TEMPORARY TABLE engine_actor_backfill ("UserId" uuid PRIMARY KEY, "AuditActorId" varchar(40) NOT NULL) ON COMMIT DROP;
            INSERT INTO engine_actor_backfill ("UserId", "AuditActorId")
                SELECT ids."UserId", COALESCE(a."AuditActorId", 'aa-' || substr(replace(gen_random_uuid()::text, '-', ''), 1, 24))
                FROM (SELECT DISTINCT "ActorUserId" AS "UserId" FROM engine_audit_events WHERE "ActorUserId" IS NOT NULL) ids
                LEFT JOIN engine_audit_actors a ON a."UserId" = ids."UserId";
            -- Accounts that still exist keep one stable pseudonym from now on; accounts already deleted get none (nothing to tie it to).
            INSERT INTO engine_audit_actors ("UserId", "AuditActorId", "CreatedAt")
                SELECT b."UserId", b."AuditActorId", now() FROM engine_actor_backfill b
                WHERE EXISTS (SELECT 1 FROM users u WHERE u."Id" = b."UserId")
                  AND NOT EXISTS (SELECT 1 FROM engine_audit_actors a WHERE a."UserId" = b."UserId");

            ALTER TABLE engine_audit_events DISABLE TRIGGER USER;
            ALTER TABLE engine_configs DISABLE TRIGGER USER;
            ALTER TABLE engine_activations DISABLE TRIGGER USER;

            UPDATE engine_audit_events e SET "AuditActorId" = b."AuditActorId", "ActorUserId" = NULL
                FROM engine_actor_backfill b WHERE e."ActorUserId" = b."UserId";
            FOR legacy IN SELECT "UserId", "AuditActorId" FROM engine_actor_backfill LOOP
                UPDATE engine_configs SET "Note" = replace("Note", legacy."UserId"::text, legacy."AuditActorId") WHERE position(legacy."UserId"::text in "Note") > 0;
                UPDATE engine_activations SET "Reason" = replace("Reason", legacy."UserId"::text, legacy."AuditActorId") WHERE position(legacy."UserId"::text in "Reason") > 0;
            END LOOP;

            ALTER TABLE engine_audit_events ENABLE TRIGGER USER;
            ALTER TABLE engine_configs ENABLE TRIGGER USER;
            ALTER TABLE engine_activations ENABLE TRIGGER USER;
        END
        $backfill$;
        """;
}

# What can be known about the live exercise catalog at a point in time

Status: analysis of 28 December 2026 (code at `d71d0f8` plus the additive fingerprint of this change). It describes what exists; it does not propose per-configuration catalog snapshots, and the architecture is unchanged: engine components are numbered independently, a configuration picks one version of each, the exercise catalog is a live, non-versioned table, sealing and publishing is one act, and the activation log is what separates *published* from *in force*.

## Question: can we know which catalog was used or available when a historical configuration was published?

| Thing to know | Provable | Inferable | Not reconstructable |
|---|---|---|---|
| Which exercises the configuration **knows** (and with which contributions, priorities, lift specificity) | **Yes, exactly.** The sealed contribution set and priority model list every exercise id; their hashes are recomputed by the panel on every read | | |
| That the configuration was published/activated, by which role and actor id, with which reviewed hashes | **Yes.** `engine_audit_events` (from `20261228100000_EngineAuditEvents`), `engine_activations`, `engine_configs.Note` | | Events before that migration exist only as activation rows and notes |
| When an exercise was **created** | Yes: `exercise_catalog.CreatedAt` (and `SeedVersion` for seeded ones, tied to the release that shipped the seed in git) | | |
| Whether an exercise **existed** when a configuration was published | | Yes, from `CreatedAt` < publication time (exercises are not deleted, only deactivated) | |
| Which exercises were **active** at publication | **For operations executed after this change:** the audit event carries `catalog:activeCount` and `catalog:activeIdsHash` (SHA-256 of the sorted active ids, one per line). Given a candidate list of ids, it proves whether that was the active set | Before this change: partly, from today's `IsActive` and `UpdatedAt` (only valid if the exercise was not touched afterwards) | The list itself is not stored; the history of activations/deactivations before this change is not reconstructable |
| Changes to an exercise's muscle contributions, functions, priority, equipment, characteristics after the fact | | | **Not reconstructable.** The row is overwritten in place; only `UpdatedAt` (the last change) survives. Admin edits write a log line (`Superadmin <id> <action> exercise <id>`), which is an application log, not a durable audit, and says nothing about the old values |
| What the catalog looked like at a past **deployment** | Partly: each `Deploy TRAZO` run uploads `exercise-catalog-<sha>.json` as an artifact (30 days) and force-pushes the same file to the `catalog-audit` branch (only the latest survives there) | The seeds in git at that commit say what the seeder would have written | Anything older than the retention of the artifact that was edited in the admin after seeding |

In one sentence: **the configuration proves what the engine knew; it does not prove what the catalog contained.** For any configuration published after this change the audit proves the identity of the active set at that moment; for earlier ones it can only be inferred.

## What the engine does with a catalog that moved on
A configuration never changes. An exercise added to the catalog later is unknown to it, and the deployment smoke refuses a catalog whose active exercises the configuration does not cover. That is why additions go through `catalog_addition` configurations (see [catalog-addition.md](catalog-addition.md)): the new configuration is published (sealed) with the new exercises and activated separately. The comparison between configurations (panel: *Comparar*) shows exactly which ids were added, and nothing else can change.

## Gaps, ranked, and what is proposed (none implemented without a decision)
1. **Edits to existing exercises leave no history** (old values are lost). Proposal: an append-only `exercise_catalog_changes` table (exercise id, actor id, time, changed fields with old and new values), written in the same transaction as each admin edit, with the same append-only triggers. It would answer "what did this exercise look like on date X" and could be linked to configuration ids by time. It touches the admin write endpoints and needs the retention decision of [account-deletion.md](account-deletion.md).
2. **The fingerprint stores a hash, not the list.** If the list itself is needed (not only its verification), store the sorted ids in the audit event. Cost: about 150 ids per executed operation, which is small; not done because the hash already answers the verification question.
3. **`catalog-audit` keeps one snapshot.** Keeping one file per deployment sha (tags or paths) would extend the 30-day artifact window; it only changes the workflow's publication step, which was deliberately not touched here.

Full per-configuration catalog versioning is a different architecture and is **not** proposed here.

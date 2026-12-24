# F9.7 — Integral rehearsal of activation and rollback

Status: **rehearsed on disposable databases only; production untouched; nothing published or activated anywhere real.** Condition 4 of decision D-28.

## What the rehearsal covers and where it lives

| Step | Test |
|---|---|
| Validation of the artifacts (hashes, catalog identity, compatibility) | `F9OperationsTests`, `F9CatalogIdentityTests` |
| Publication (idempotent, never touches the log) | `F9OperationsTests`, `F95AuthenticatedOperationsTests` |
| Integrity and compatibility checks before activating | `F9OperationsTests` (V-X11, V-X14), `EngineConfigStoreTests` |
| Activation through the **authenticated** route (superadmin, two-factor, fresh proof) | `F95AuthenticatedOperationsTests.TheWholeCycle…` |
| The generator uses the candidate rule only while it is in force | `TheWholeCycle…` (objective rule `f5.7-candidate-1`), `F9ConsumerTests`, `F9RehearsalTests` (plans byte for byte) |
| The muscle model (contribution set) is the same before, during and after | `TheWholeCycle…`, `F9IndependenceTests`, V-E12 |
| Rollback restores the previous configuration, appending a line | `TheWholeCycle…` (log: 3 lines, nothing edited), `F9RehearsalTests` |
| Negative cases: no role, wrong role, no second factor, wrong or reused proof, unknown body fields, wrong hash, stale expected-in-force, repeated activation id, disabled switch | `F95AuthenticatedOperationsTests`, `F9OperationsTests`, `F9SecurityTests` |
| Concurrency (two simultaneous activations: exactly one line) | `PostgresF9Tests` (PostgreSQL advisory lock; skipped locally, runs in CI) |
| Failure on the last write of a publish, an activation or a rollback leaves nothing partial and the configuration in force unchanged | `F95FailureSafetyTests` |
| Production cannot be reached by the command line | `F9SecurityTests`, `PostgresF9Tests` |

## Limits

The rehearsal runs on SQLite stand-ins locally and PostgreSQL in CI, never on the production database. A real activation still needs the other conditions of D-28: the owner's specific final authorization, a build with the authenticated route deployed and switched on, two-factor on the owner's account, and a verified backup.

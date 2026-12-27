# F9.5 — Request for authorization to activate the per-objective priorities (prepared, NOT executed)

This document is what a person needs to decide whether to authorize the activation of the objective-priority configuration in production. **It authorizes nothing and
nothing in it has been run against production.** The technical reference is [f9-implementation.md](f9-implementation.md); the rehearsal is
[f9-rehearsal-report.md](f9-rehearsal-report.md); the earlier analysis is [f9-activation-readiness.md](f9-activation-readiness.md).

## 0. Where things stand (2026-12-24)

| Question | Answer |
|---|---|
| Technical preparation | **Completed** (storage, consumer, operations, rehearsal, documentation) |
| Operations proven | **On disposable rehearsal databases only** (SQLite stand-ins in the unit suite; real PostgreSQL migrations and triggers in CI) |
| Real authorization available | **No.** The command line cannot authenticate anybody and none is simulated. Publish, activate and roll back are refused on any database that is not provably a disposable rehearsal one, production included (`f9-implementation.md` 4.1) |
| Activation in production | **Pending, and not possible with the tools of this delivery**: it needs an authenticated path (4.6) and the owner's decisions D-28 and D-39b |

Nothing in this document, in the rehearsal or in the tests has been run against production. Roles such as "operator" or "owner" are **not** permissions in this system: they
were removed from the code because a person could declare them.

## 1. What would change for users

When the configuration is in force, the generator is steered by the hierarchical rule `f5.7-candidate-1` at every hole it opens (hypertrophy by the tier of the exercise
for the muscle group; strength by its role for the lift). The exercises that appear in new blocks change (in the rehearsal, all 24 reference plans differ in some
exercise from the legacy ones). Plans already generated are not touched; each keeps the configuration it was generated with. Muscle volume, statistics and every
coefficient are unchanged (same contribution set). Engine version stays 0.42.0.

## 2. Criteria

| # | Criterion | State | Evidence |
|---|---|---|---|
| 1 | Complete persistent schema (identity, version, objective, tier, `NotEvaluated`, provenance, confidence, rationale, catalog compatibility, hash) | **Cumplido** | `ObjectivePriorities.cs`, `F9ContentTests` |
| 2 | Deterministic hash | **Cumplido** | `F9ContentTests`, pinned `e8861ce8…` |
| 3 | Compatibility with the catalog and the engine | **Cumplido** | V-O05, rule/engine version checks, `F9ConsumerTests` |
| 4 | Real consumer in production code | **Cumplido** | `ObjectiveSteering`, `TrainingPlanService.ObjectiveSteeringAsync` |
| 5 | Byte-for-byte parity with legacy while legacy is in force | **Cumplido** | `F9ConsumerTests` (24 scenarios), rehearsal steps 7 and 14, existing golden suites in CI |
| 6 | Explicit resolution of the candidate configuration | **Cumplido** | `VerifyConfigurationAsync`, no implicit fallback |
| 7 | Functional publish, activate and roll back in an isolated environment | **Cumplido** | rehearsal; `PostgresF9Tests` (CI) |
| 8 | Append-only log | **Cumplido** | triggers (CI), `ActivationLog` validator now called before every activation |
| 9 | Sealed sets cannot be modified | **Cumplido** | triggers (CI), context guard, rehearsal step 17 |
| 10 | Permissions that cannot be declared by the person who runs the command | **Cumplido (fail-closed); real authorization Pendiente** | the declared roles were removed; writes are refused unless the target is proven disposable (`F9SecurityTests`, `PostgresF9Tests`); see criterion 18 |
| 11 | Protection against concurrent activation | **Cumplido** | advisory lock + expected-active check; `PostgresF9Tests` (CI) |
| 12 | Independence from the muscle model | **Cumplido** | V-E05, V-E12, policy F9, V-O04, `F9IndependenceTests` |
| 13 | Historical references preserved | **Cumplido** | rehearsal step 15, stored ids in traces |
| 14 | Negative tests | **Cumplido** | rehearsal rejected-operations table, `F9OperationsTests` |
| 15 | Complete operational documentation | **Cumplido** | this document, `f9-implementation.md` |
| 16 | D-28: productive use of the rule authorized by the owner | **Pendiente (decisión del propietario)** | selection-model-spec D-28 |
| 17 | D-39b: strict hierarchy accepted as the product behaviour (renewal limits accepted: INC-132) | **Pendiente (decisión del propietario)** | selection-model-spec D-39 |
| 18 | Authenticated authorization of publish, activate and roll back on a real database | **Pendiente — Bloqueante para la activación en producción** | not available; `f9-implementation.md` 4.6 describes the smallest acceptable path |

Criterion 18 blocks activation on the engineering side: until an authenticated path exists the command line refuses the writes on any real database, and that is intended.
16 and 17 are the owner's. Also pending and not engineering: a trial on a real device after activation (as with
every engine change), and the native review of the exercise-name translations (unrelated to activation).

## 3. Accepted limitations (to be accepted with the authorization)

1. Catalog changes (ids, patterns, active flags, seed versions; never a timestamp) make the published configuration unresolvable until a new candidate is published; the order is *publish the new
   candidate, then change the catalog* (or roll back first).
2. Frequency previews are not steered; they never persist exercises.
3. Tolerance by date (D-32) is not part of this activation.
4. There is no authentication on the command line; writes to a real database are blocked until an authenticated path is built and reviewed.
5. Every cell is a proposal; none is professionally validated (D-24).

## 4. Procedure (NOT runnable today; to be used only once an authenticated path exists and the owner has authorized, naming the manifest hash)

With the tools of this delivery the steps that write are **refused** on the production database (`V-X06`), whatever options are given; the options `--role`, `--actor`,
`--authorization` and similar are refused by name. What follows is the sequence the authenticated path will have to cover, with the checks that already exist.

Preconditions: a verified backup of the database (the Drive backup job); the production build that contains F9 is deployed (a separate, explicitly authorized act);
`/health/ready` is green; the configuration in force is the legacy one; an authenticated operation to publish, activate and roll back exists (4.6).

1. Read-only (works today on any database):
   ```powershell
   dotnet Trazo.Api.dll --engine-config status
   dotnet Trazo.Api.dll --engine-config validate
   ```
   Check: configuration in force 1, no findings, candidate set hash `98e588ae6e09fdaf21efeeaea4cfe4d3085273a760d32681ac562332ecd40bca` (it will be another if the catalog or
   the cells changed since: the new hash is what the owner authorizes). `status` shows `writesAllowed: False` on a real database.
2. Publish (writes rows, changes nothing the engine does): `publish --expect-manifest-hash <hash from validate>` through the authenticated path.
3. Authorization. The owner writes down, outside the system, the configuration id and the manifest hash printed in step 2.
4. Dry run of the activation, then the activation, through the authenticated path, with `--config 2 --manifest-hash <hash> --expected-active 1 --activation-id <unique id>
   --reason "<reason>"`; the actor written to the log is the authenticated one.
5. Verify: `--engine-config status` (configuration in force 2, rule `f5.7-candidate-1`), `/health/ready`, `--engine-functional-smoke`, a plan generated by a test user, and the
   error log for `EngineConfigurationUnavailableException`.

### Rollback (configuration, no deploy)

`rollback --to-previous --manifest-hash <manifest hash of the configuration being returned to> --expected-active 2 --activation-id <unique id> --reason "<reason>"`, through the same
authenticated path. Then the same verification. Plans generated while the candidate was in force keep their configuration id; nothing is deleted. A rollback of the **code**
to a build that predates F9 must come after the configuration rollback: such a build refuses a configuration that names the candidate rule.

## 5. What this request does not include

Activation of coefficients (F12), tolerance by date (D-32), any change of engine version, any Android release, any DietoExpress port.

## Status of criterion 18 (28 December 2026)

The authenticated route of F9.5 (alternative A) exists in the code and is tested: superadmin, account enabled, two-factor on, a fresh proof consumed per request, the hash of what was reviewed, the configuration expected in force, and an activation id, all re-checked under the database lock; it is OFF by default (`EngineConfig:AuthenticatedOperations`) and has never been switched on in production. It now also carries the catalog addition (`catalog-addition/validate` and `catalog-addition/publish`). What is **not** done: an administration screen (the routes are used with HTTP calls), a dedicated audit table (the author, proof kind and hashes are in the sealed rows and in the activation reason, refused attempts only in the application log), and the decisions D-28 and D-39b. Do not read the "Pendiente" of criterion 18 above as "no route exists": the route exists and is switched off; see [catalog-addition.md](catalog-addition.md) section 5.

Update: the administration screen and the dedicated audit table that were missing at the end of the previous section were added later the same day; see [engine-governance.md](engine-governance.md). The switch is still off and nothing was activated.

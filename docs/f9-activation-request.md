# F9.5 — Request for authorization to activate the per-objective priorities (prepared, NOT executed)

This document is what a person needs to decide whether to authorize the activation of the objective-priority configuration in production. **It authorizes nothing and
nothing in it has been run against production.** The technical reference is [f9-implementation.md](f9-implementation.md); the rehearsal is
[f9-rehearsal-report.md](f9-rehearsal-report.md); the earlier analysis is [f9-activation-readiness.md](f9-activation-readiness.md).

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
| 10 | Separation of permissions | **Cumplido provisionalmente** | operator publishes, owner activates; roles are intent on a host-only command, not authentication |
| 11 | Protection against concurrent activation | **Cumplido** | advisory lock + expected-active check; `PostgresF9Tests` (CI) |
| 12 | Independence from the muscle model | **Cumplido** | V-E05, V-E12, policy F9, V-O04, `F9IndependenceTests` |
| 13 | Historical references preserved | **Cumplido** | rehearsal step 15, stored ids in traces |
| 14 | Negative tests | **Cumplido** | rehearsal rejected-operations table, `F9OperationsTests` |
| 15 | Complete operational documentation | **Cumplido** | this document, `f9-implementation.md` |
| 16 | D-28: productive use of the rule authorized by the owner | **Pendiente (decisión del propietario)** | selection-model-spec D-28 |
| 17 | D-39b: strict hierarchy accepted as the product behaviour (renewal limits accepted: INC-132) | **Pendiente (decisión del propietario)** | selection-model-spec D-39 |

No criterion is marked blocking on the engineering side. 16 and 17 are the owner's. Also pending and not engineering: a trial on a real device after activation (as with
every engine change), and the native review of the exercise-name translations (unrelated to activation).

## 3. Accepted limitations (to be accepted with the authorization)

1. Catalog changes (ids, patterns, active flags) make the published configuration unresolvable until a new candidate is published; the order is *publish the new
   candidate, then change the catalog* (or roll back first).
2. Frequency previews are not steered; they never persist exercises.
3. Tolerance by date (D-32) is not part of this activation.
4. Operator/owner roles are a statement on a command only the host can run.
5. Every cell is a proposal; none is professionally validated (D-24).

## 4. Procedure (to be run only after an explicit authorization naming the manifest hash)

Preconditions: a verified backup of the database (the Drive backup job); the production build that contains F9 is deployed (a separate, explicitly authorized act);
`/health/ready` is green; the configuration in force is the legacy one.

1. Read-only:
   ```powershell
   dotnet Trazo.Api.dll --engine-config status
   dotnet Trazo.Api.dll --engine-config validate
   ```
   Check: configuration in force 1, no findings, candidate set hash `e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b` (it will be another if the catalog or
   the cells changed since: the new hash is what the owner authorizes).
2. Publish (writes rows, changes nothing the engine does):
   ```powershell
   dotnet Trazo.Api.dll --engine-config publish --role operator --expect-manifest-hash <hash from validate> --execute
   ```
3. Authorization. The owner writes down, outside the system, the configuration id and the manifest hash printed in step 2, and a reference of their own authorization.
4. Dry run of the activation (default), then the activation:
   ```powershell
   dotnet Trazo.Api.dll --engine-config activate --role owner --config 2 --manifest-hash <hash> --expected-active 1 --authorization <reference> --activation-id <unique id> --reason "<reason>"
   dotnet Trazo.Api.dll --engine-config activate --role owner --config 2 --manifest-hash <hash> --expected-active 1 --authorization <reference> --activation-id <unique id> --reason "<reason>" --execute
   ```
5. Verify: `--engine-config status` (configuration in force 2, rule `f5.7-candidate-1`), `/health/ready`, `--engine-functional-smoke`, a plan generated by a test user, and the
   error log for `EngineConfigurationUnavailableException`.

### Rollback (configuration, no deploy)

```powershell
dotnet Trazo.Api.dll --engine-config rollback --role owner --to-previous --manifest-hash <manifest hash of the configuration being returned to> --expected-active 2 --authorization <reference> --activation-id <unique id> --reason "<reason>" --execute
```

Then the same verification. Plans generated while the candidate was in force keep their configuration id; nothing is deleted. A rollback of the **code** to a build that
predates F9 must come after the configuration rollback: such a build refuses a configuration that names the candidate rule.

## 5. What this request does not include

Activation of coefficients (F12), tolerance by date (D-32), any change of engine version, any Android release, any DietoExpress port.

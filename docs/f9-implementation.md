# F9.1–F9.4 — Support for per-objective priorities, and the route to activate them

Status: implemented, tested, **not activated**. Nothing in this delivery changes what the engine does in production: the configuration in force
is still the legacy one (configuration 1: contribution set 1, priority model 0, selection rule 0, engine 0.42.0), and no configuration that names
the candidate has been published anywhere but in disposable test databases.

This document is the technical reference of what was built. The readiness analysis that led to it is [f9-activation-readiness.md](f9-activation-readiness.md);
the request for authorization that a person can act on is [f9-activation-request.md](f9-activation-request.md); the rehearsal it was proven by is
[f9-rehearsal-report.md](f9-rehearsal-report.md).

## 1. What is added, in one paragraph

A priority model may now carry an *objective-priority section* (the candidate F5.7 cells, as canonical text, with the hashes that tie it to the contribution
set and the catalog it was classified against). A selection rule may now be named `f5.7-candidate-1` instead of `legacy`. A configuration that points at such a
pair resolves, per request, into an `ObjectiveSelection` that the plan service turns into a steering observer for the generator (the neutral seam of F5.9).
`EngineConfigOperations` validates, publishes, activates and rolls back such configurations, and the API assembly exposes it as the console command
`--engine-config`. No table, column, trigger or migration is added.

## 2. F9.1 — Schema and representation

### 2.1 Why no migration

The five tables of the configuration already are immutable, versioned and hashed, and PostgreSQL triggers refuse `UPDATE`, `DELETE` and `TRUNCATE` on them
(see [engine-configuration.md](engine-configuration.md)). The candidate needs no new column: its identity is a priority-model version, a selection-rule version and a
configuration id; its content is the content of those rows. Adding a table would have duplicated the guarantees the existing ones already give and added a
migration to production for no gain. `PostgresF9Tests` (CI, real migrations) proves the triggers also refuse to change the rows that hold the candidate.

### 2.2 Stored form

`engine_priority_models.ContentJson` (canonical JSON, keys in ordinal order) gains an optional key:

```
"objectivePriorities": {
  "catalogHash":         sha-256 of the catalog identity (below)
  "cells":               the canonical text of the candidate set (below)
  "contributionSetHash": hash of the contribution set the cells were classified against
  "ruleVersion":         "f5.7-candidate-1"
  "setHash":             sha-256 of "cells"
  "setId":               "priority-candidate-f5.7-1"
}
```

The key is **absent** from every model published before F9, so their canonical form and their hash are exactly what they were (`F9ContentTests` pins this).

`cells` is `PriorityCandidateSet.ToCanonicalText()`:

```
set=priority-candidate-f5.7-1
rule=f5.7-candidate-1
h|<exercise>|<group>|<tier>|<basis>|<confidence>|<rationale key>                       hypertrophy cell
l|<exercise>|<lift>|<specificity>|<transfer flags>|<basis>|<confidence>|<rationale key>  lift cell
```

* `tier` ∈ High, Medium, Low, **NotEvaluated**; `specificity` ∈ Competition, High, Medium, Low, None, **NotEvaluated**; `basis` ∈ DirectEvidence, IndirectEvidence,
  ReasonableInference, ProgrammingHeuristic, ProductDecision, PatternDefault; `confidence` ∈ Low, Moderate (never "High": nothing is validated by a professional).
* There is no number except the transfer flags (0–15). *Unknown is `NotEvaluated`, written as a line; it is never an absent line and never a zero.*
* Provenance and evidence are the `basis` and the rationale key; the text of each rationale lives in `PriorityCandidateData.Rationales` and is validated
  (`DirectEvidence` needs a cited key).
* The reader (`PriorityCandidateText.Parse`) accepts only what the writer writes: any other line, enum value or field count is a `FormatException`.

`engine_selection_rules.ContentJson` for the candidate rule: `{"engineVersion":"0.42.0","parameters":{"hierarchy":"strict","setHash":…,"setId":…,"tieBreak":"seed-hash-then-id"},"rule":"f5.7-candidate-1"}`.

### 2.3 Identities and integrity

| Hash | Of | Checked when |
|---|---|---|
| `setHash` | the cells text | publish, every resolution (V-O03) |
| `contributionSetHash` | the contribution set of the configuration | publish, every resolution (V-O04) |
| `catalogHash` | `id\|pattern\|active` of every catalog row, ordinal order | publish, every resolution (V-O05) |
| model hash / rule hash / manifest hash | stored content | by the store the first time it is read, and by the manifest check |

`catalogHash` covers the pattern and the active flag, not the primary groups: those come from the contribution set, whose own hash is stored beside it, so the two
identities do not overlap. An exercise that becomes active, or changes pattern, after publication is a different catalog: it has no cell, and the configuration is
**refused** (never guessed, never completed with a default). The next candidate must be published for the new catalog.

Only *active* exercises are classified (the cells of the evaluations were always for the selectable catalog): 205 hypertrophy cells and 612 lift cells for the 153
active exercises of the seed; set hash `e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b`.

### 2.4 Validators (pure, `EngineConfigValidator`)

| Code | Rule |
|---|---|
| V-O01 | the rule and the section agree; the rule version and the set id are known to this engine; a non-legacy rule needs the section |
| V-O02 | the cells can be read |
| V-O03 | the cells match their hash |
| V-O04 | classified against this contribution set |
| V-O05 | classified against this catalog |
| V-O06 | the cells match the primary pairs of the active exercises (none missing, none extra), lifts have exactly one competition exercise, every rationale exists, direct evidence is cited |
| V-O07 | the rule names the hash of the set it applies |
| V-O08 | the legacy priorities and specificities of the parent are carried unchanged |
| V-E12 | an activation never changes the contribution set unless it is a `coefficients` change (added in F9 preparation) |

## 3. F9.2 — The production consumer

```
ActivationLog ─▶ EngineConfigService.SnapshotAsync ─▶ EngineSnapshot { Context { …, Objective } , Stamp }
                                                              │ (once per operation)
TrainingPlanService.ObjectiveSteeringAsync ◀──────────────────┘
        │  objective is null (legacy rule)  ─▶ no observer, MesocycleGenerator called exactly as before
        └─ otherwise a fresh ObjectiveSteering per generator call ─▶ observer: (ISelectionObserver + ISelectionSteering)
```

* **Resolution.** `ResolveObjectiveAsync` runs in the same code that resolves the configuration in force and a shadow candidate. Rule 0 reads nothing and returns
  null (a legacy configuration resolves exactly as it did; a legacy rule with an objective section is refused). Any other rule must exist, hash correctly, be known to
  this engine and not newer than it, and its model must satisfy V-O01…V-O07 against the contribution set and the catalog **as they are now**. Failure is an
  `EngineConfigurationUnavailableException` (Missing / Corrupt / Incompatible); there is never a fallback to the legacy rule.
* **Layering.** `ObjectiveSteering` and `ObjectiveSelection` live in `Trazo.Application/EngineConfig` and know nothing of the database. The generator project
  (`Trazo.Training`) knows only the neutral `ISelectionSteering` seam, not the rule. The plan service knows only `ObjectiveSelection` (guard tests pin both).
* **One consistent context per operation.** The snapshot is resolved once per plan operation (`CurrentEngineSnapshotAsync`); the steering is built from that
  snapshot, so the providers, the stamp saved in the trace and the rule come from the same manifest. A request already running keeps its snapshot when an
  activation happens.
* **What the rule does** (unchanged from F5.7; see [selection-model-spec.md](selection-model-spec.md)): for each hole the generator opens it offers the exercises
  that survived every hard filter; the rule ranks them by hierarchy (hole → intrinsic tier or lift role → tolerance, continuity, variety preferences → seeded
  deterministic tie-break → id); hypertrophy ranks by the tier of the exercise for a muscle group, strength by its role for a lift; nothing is added up across
  objectives; the answer is taken only if it is one of the exercises offered. A hole the rule cannot rank (no cells for its axis) is left to the generator and
  recorded as such (`ObjectiveSteering.Outcomes`).
* **Call sites.** Every `MesocycleGenerator.Generate` call of `TrainingPlanService*` (plan creation, block generation, program sheet, session-minutes and
  training-days checks and previews) goes through `ObjectiveSteeringAsync`; a guard test counts them. The two frequency-reorganizer previews
  (`FrequencyReorganizer.Propose/Preview`) are not steered: they compare *frequencies* and never persist exercises (see limitations).
* **The F5.9 evaluation harness** now calls the same `AxisOf`/`Decide` as production (`SeqRule` delegates), so the evaluated rule and the consumed rule cannot drift.

### 3.1 Parity with the legacy behaviour

With the legacy configuration in force `Objective` is null, `ObjectiveSteeringAsync` returns a factory that yields no observer, and `MesocycleGenerator.Generate`
receives the same arguments it received before F9 (`observer` defaults to null). Evidence:

* `F9ConsumerTests.WithTheLegacyConfigurationTheGeneratorIsCalledWithNoSteeringAndTheSerializedPlanIsIdentical`: 24 scenarios of the F5.9 battery, the serialized
  generation through the F9 path is byte-for-byte the one without any observer.
* `APublishedButInactiveCandidateChangesNoPlan`: publishing the candidate does not change a single plan.
* Rehearsal steps 7 and 14: plans before publication, after publication, and after activate + rollback have the same digest.
* The existing golden and trace suites run unchanged in CI (any difference would fail them).

## 4. F9.3 — Publish, activate, roll back

Everything is in `EngineConfigOperations` (Infrastructure) and reachable only from the console (`Program.cs`). No HTTP endpoint writes the log; a guard test pins the
three files that mention the class and the two that append to the log.

### 4.1 Commands

```
dotnet Trazo.Api.dll --engine-config status
dotnet Trazo.Api.dll --engine-config validate
dotnet Trazo.Api.dll --engine-config publish  --role operator [--expect-manifest-hash H] [--execute]
dotnet Trazo.Api.dll --engine-config activate --role owner --config N --manifest-hash H --expected-active M \
                                              --authorization REF --activation-id ID --reason TEXT [--execute]
dotnet Trazo.Api.dll --engine-config rollback --role owner (--config N | --to-previous) --manifest-hash H --expected-active M \
                                              --authorization REF --activation-id ID --reason TEXT [--execute]
```

Output is JSON: operation, accepted, executed, findings, the manifest and its hash, details. **Without `--execute`, publish, activate and rollback run every check
and write nothing (dry run is the default).** Exit code 0 accepted, 1 refused (the findings say why), 2 could not run. The command applies no migration and
starts no server. It talks to whatever database the environment points at: running it against production is an owner decision (section 7), not something a test or
a deploy does.

### 4.2 Publish

Builds the model and rule from the configuration in force (its contribution set and its legacy priorities are carried unchanged), validates (V-O\*, V-E\*, policy),
and — only with `--execute` and the operator or owner role — inserts the model, the rule and the manifest in one transaction under the advisory lock the legacy capture
uses. It never touches the activation log. It is idempotent: identical content is found by hash and reported as already published. A partially valid candidate is
refused whole. After the commit it reads the configuration back through the code that resolves a configuration in force.

### 4.3 Activate and roll back

An activation appends exactly one line; a rollback is an activation of an earlier configuration (a new line; no line is edited or removed). Checks, in one
transaction under the advisory lock, against the log as it is at that moment:

1. role **owner**; manifest hash, authorization reference, activation id and reason all present;
2. the activation id was not used before (a repeated request is recognised and refused, a reused id for another configuration is refused);
3. the target is published; **the manifest hash the owner reviewed equals the stored manifest hash** (authorization is bound to the manifest, not to an environment
   variable or a general role);
4. **the configuration in force is the one the operator saw** (`--expected-active`): a stale or concurrent request fails here;
5. the stage policy (`EngineConfigPolicy.F9`: scope global; change kinds legacy and priorities; **never coefficients**);
6. a rollback target was in force before (or is the legacy one);
7. integrity right now: the target is resolved by `VerifyConfigurationAsync` (manifest, schema, engine compatibility, every hash, both sealed sets, the rule, and the
   catalog identity against the live catalog);
8. the log as it would be passes `ActivationLog` (order, policy, V-E12 independence of the muscle model).

The line records the owner's reference, the manifest hash and the configuration it replaced in its reason. In-flight requests keep the snapshot they resolved; the
next request resolves the new line. Plans, mesocycles and traces keep the configuration id they were stamped with, so history always resolves to its own
configuration (rehearsal step 15). Returning to the legacy configuration needs no code deploy: the rollback is a log line. Rolling back **code** (a different
build) is a separate act; a build that predates F9 cannot read a configuration that names the candidate rule and refuses it (`Incompatible`) rather than ignoring it,
so a code rollback is only safe after a configuration rollback.

### 4.4 Permissions per operation

| Operation | Role | Writes |
|---|---|---|
| status, validate | none needed (read only) | nothing |
| publish | operator or owner | model, rule, manifest (never the log) |
| activate, roll back | **owner**, with the manifest hash and an authorization reference | one log line |

The role is an argument of a command that only someone with shell access to the host (and its database credentials) can run; it is a statement of intent that is
recorded, not an authentication. The real control is that nothing is exposed over HTTP, that the owner's reference is bound to the exact manifest hash, and that
every operation defaults to a dry run. The system administrators of the web console (admin, superadmin, accountant, commercial) have no route to these operations.

## 5. Independence from the muscle model (F12 stays separate)

* The F9 manifest is built from the configuration in force, so `ContributionSet` is the parent's by construction; `ChangeKind` is `priorities`.
* V-E05 (one kind of change per manifest) and **V-E12** (an activation moves the contribution set only if it is a `coefficients` change) are enforced by the
  validator that `EngineConfigOperations` runs on the prospective log before every activation; `EngineConfigPolicy.F9` refuses `coefficients` and `selection` kinds.
* The candidate section stores `contributionSetHash`; a later coefficient change publishes a new set with another hash, and any candidate classified against the
  old one fails V-O04 at resolution: it must be re-validated and re-published.
* Statistics keep resolving each record's own muscle version (they never read the priority model).
* A rollback keeps the target's set (V-E12 on the new line). There is no operation that updates the set, the model and the rule together.
* Tests: `F9IndependenceTests`, `F9OperationsTests.ActivatingAndRollingBack…`, `…AConfigurationThatAlsoChangesTheContributionSet…`, `…ACoefficientsConfiguration…`.

## 6. F9.4 — The rehearsal

`F9RehearsalTests` runs the whole route on a disposable database it creates and discards (SQLite stand-ins of the five tables filled from the production seed;
never a shared database, never production credentials): create, apply schema, load legacy, manifest, legacy plans and their digest, publish, check the active
configuration did not move, validate, activate, plans with the candidate (repeat run identical), muscle set identical, traceability, rollback, parity after
rollback, earlier plans keep their configuration, append-only log, the rejected operations and the sealed-set modification. The report
([f9-rehearsal-report.md](f9-rehearsal-report.md)) is deterministic: the test runs it twice on two databases and compares both with the committed copy; regenerate it with
`TRAZO_F9_WRITE_REPORT=1 dotnet test --filter F9RehearsalTests` and review the diff.

On real PostgreSQL (CI, `PostgresF9Tests`): the same route against the real migrations, the triggers refusing to change the candidate rows, and four concurrent
activations of which exactly one succeeds.

## 7. Limitations and what is deliberately not done

* **Not activated, not published in production.** The route exists; using it on production needs the owner's authorization (see the request document).
* **Catalog changes invalidate the candidate.** Any change of the catalog table's ids, patterns or active flags makes the published configuration unresolvable
  (a failure that reaches the error handler, with the legacy configuration still one rollback away). That is deliberate; it also means a catalog change after activation
  needs a new publication *before* the catalog change is applied. Admin catalog edits are not blocked by F9 (they were already guarded for the three engine columns).
* **Frequency previews are not steered** (section 3).
* **Tolerance by date (D-32)** is still open: the steering uses the same "poorly tolerated" set the generator already uses.
* The `ObjectiveSelection` is re-validated and re-parsed on every resolution of a candidate configuration (a few milliseconds); legacy resolution is untouched. Cache it
  if the candidate ever goes into production at scale.
* The roles of the command are not authentication (section 4.4).
* PostgreSQL behaviour (triggers, advisory lock) is proven in CI, not locally.
* D-28 (productive use of the rule) and D-39b (accept the strict hierarchy as the product behaviour) remain owner decisions.

# Engine configuration

The engine reads three things that can change on their own: how much each exercise counts toward each muscle (the **contribution set**), how
exercises are ranked (the **priority model**) and the **selection rule**. A **manifest** (`configId`) names exactly one of each, and an
**activation log** says which manifest is in force. This page describes what exists, what is guaranteed and what is not done yet.

Stage of this document: the infrastructure with **exact parity** with engine 0.42.0. Only the legacy configuration exists and only it can
be activated. Nothing here changes what the engine generates, how statistics are computed or what the apps show.

## What is stored

| Table | Content | Immutable |
|---|---|---|
| `engine_contribution_sets` | Per exercise, the value (0.0 to 1.0 in steps of 0.1; the sealed set 1 only uses 0, 0.5 and 1, see [muscle-contribution-scale.md](muscle-contribution-scale.md)) of each muscle group, as canonical JSON, with its SHA-256 | Yes |
| `engine_priority_models` | The legacy `selectionPriority` of each exercise and its lift specificity, with its SHA-256 | Yes |
| `engine_selection_rules` | The parameters of the selection rule, with its SHA-256. Rule `0` describes the code of the engine | Yes |
| `engine_configs` | The manifest: set, model, rule, minimum engine version, parent, change kind, hash | Yes |
| `engine_activations` | The activation log: which manifest, from when, for which scope, who and why. A line with `Shadow` never takes effect | Yes (append-only) |

The legacy configuration is `configId 1` = set `1`, model `0`, rule `0`, written from the exercise seed as it was when the versioning began.

### Immutability

Rows are written once. The application refuses any change or deletion (`TrazoDbContext`), and on PostgreSQL triggers refuse `UPDATE`, `DELETE` and
`TRUNCATE` too, so a statement outside the application cannot rewrite what was published either. A correction is a new version; a reversal is a new
activation line pointing at an earlier manifest. There is no end date to edit: a line lasts until the next line of the same scope.

### One change at a time

A manifest changes exactly one of: coefficients (`contributionSet`), priorities (`priorityModel`) or selection (`selectionRule`). `changeKind` says which
(`legacy`, `selection`, `priorities`, `coefficients`, and since 28 December 2026 `catalog_addition`) and the validator checks it against the parent (`V-E05`). The single exception is a catalog addition, see [catalog-addition.md](catalog-addition.md). Priorities and coefficients are never
activated in the same step.

## Publishing is not activating

*Publishing* writes immutable rows; it changes no behaviour. *Activating* adds a line to the log. In this stage the only line that exists is the one the
publisher writes when the log is empty (`legacy-1-initial`, actor `system`), and the policy of this stage (`EngineConfigPolicy.F3`) refuses any other
configuration or scope (`V-E11`).

## The legacy configuration is captured, not typed

Configuration 1 is what the engine **was consuming** the first time this version started, not what a file says it should have consumed.

* **Source.** `EngineConfigPublisher` reads the effective `exercise_catalog` table (every row, the three columns the engine reads: `MuscleContributions`,
  `SelectionPriority`, `LiftSpecificity`) right after the migrations and **before** the seeder, so exercises the seed does not have (made in the
  administration panel, imported) and values the seed no longer says are part of it. On a new installation the catalog is empty: the publication is
  *deferred* and repeated once the seeder has written the catalog.
* **Values are raw.** The engine's normalisation (priority clamped to 0–100, lift specificity parsed, stimulus parsing) stays where it was, in the
  mapper, so the same input gives the same output. What the engine would normalise is recorded as a *finding* in the provenance, not corrected.
* **Rejected, not repaired.** An empty catalog, a repeated or empty id, a negative or missing coefficient, or a coefficient that the canonical form
  (4 decimals) cannot represent exactly rejects the capture: nothing is published and an error is logged. Until it is resolved, operations that need the configuration fail (`Missing`, see "One snapshot, and no silent fallback"): the engine does not go on with the live columns.
* **Canonical and hashed.** Set and model are written in the canonical form of `EngineCanonical` and hashed with SHA-256; the same values give the same
  hash whatever the order or the spelling of the numbers.
* **Provenance** (`ProvenanceJson`, outside the hash): source `catalog-table`, capture time, engine version, rows, hashes, SHA-256 of the seed file,
  how many rows differ from the seed (with a sample and a digest) and the findings.
* **Controlled import.** `EngineConfig:ExpectedLegacySetHash` and `EngineConfig:ExpectedLegacyModelHash`, when set, must equal the captured hashes or the
  capture is refused. `dotnet Trazo.Api.dll --engine-capture-dry-run` prints what would be sealed (hashes, provenance, rejections) and writes nothing.
  See `engine-legacy-capture-procedure.md`.

## Sealed content is what the engine reads

* For configuration 1, as for any other, the engine reads **only** the sealed content: coefficients, priorities and lift specificity (including the
  delivery of priority lifts). The catalog columns are a cache the API and the panel show; they are not read for an exercise the configuration knows.
* An exercise the configuration does not contain is *unknown*, not zero: it is not a candidate (the mapper skips it with the reason) and it is left out of the
  statistics and the rolling load. It becomes a candidate with a **new** configuration that contains it.
* The publisher never updates a row: it inserts if absent, verifies the hash if present and logs drift. Rows of the legacy configuration and its
  activation are written only when absent, under an advisory lock, so two instances starting together, restarts and redeploys change nothing.

## What may and may not change the live columns

`IEngineFieldGuard` (`EngineConfigService.ProtectedExerciseIdsAsync`) tells the writers which exercises are sealed; `null` (it cannot be known) means every
existing row. For a sealed exercise:

* `ExerciseCatalogSeeder` does not rewrite the three columns (it still writes everything else) and logs how many seed rows differ.
* The administration panel answers `409` when an edit changes any of them (other metadata edits go through; seed-owned exercises were already read-only).
* The library import (`ExerciseLibraryImportService`) keeps the stored values for them in its upsert.

New rows (not in the configuration) are written as before. A test pins the three writers and that each asks the guard.

## Which configuration applies

`EngineConfigResolver` (pure) and `EngineConfigService`:

* **For a generation now:** the non-shadow line in force for the scope (a scope without a line uses `global`). A line takes effect at its own instant,
  inclusive. With an empty or unusable log: the legacy configuration, flagged `LegacyFallback`, with a warning.
* **For a stored record (history):** its own `configId` if it has one (exact); else the log at the date of the record (`ResolvedByDate`, approximate);
  a date before the first line gives the legacy configuration flagged `BeforeFirstActivation`; an id that does not exist, or a record with neither id
  nor date, is `NotReconstructible`. Nothing is ever substituted for what cannot be found.

## What is not reconstructible

Before the log existed the catalog changed without an identifier (the seed was edited several times). Records from then are resolved by date to the
legacy configuration and reported as approximate; no earlier catalog is rebuilt and no value is filled in.

## Validators

`EngineConfigValidator` ports the rules `V-C01..C04, C13, C16, C17` (contribution sets), `V-P01, P03, P11, P20, P21` (priority models) and
`V-E01..E11` (manifest and log). Evidence and review fields are not stored in this stage, so their rules have no counterpart yet.

## Not done in this stage

No new configuration can be activated; the selection and the coefficients are exactly those of engine 0.42.0; administration of configurations has no
panel; historical statistics are not yet resolved per period.

## Providers

Every calculation that used to read the coefficients or the priority from a catalog row now asks a provider
(`IMuscleContributionProvider`, `IExercisePriorityProvider`, together an `EngineContext`):

* the candidate mapper (`ExerciseCandidateMapper.Map`, which feeds the generator, the substitutions and every adjustment of a plan),
* the statistics of progress and of the active plan, and the rolling load.

Every configuration, the legacy one included, is read from its sealed content: restarting the API, which rewrites catalog columns from the seed,
cannot change it. An exercise that sealed content does not contain is *unknown*, never zero (`UnknownExerciseInConfigurationException`, or skipped by the mapper).
A test compares the candidates and a grid of generated plans (goal × experience × split × equipment × seed) between the live columns and the sealed legacy
content: they are identical.

## One snapshot, and no silent fallback

`EngineConfigService.SnapshotAsync` resolves the configuration **once** and returns an `EngineSnapshot`: the context (sealed providers) the calculation
applies and the stamp (`engineConfig` of the trace, `EngineConfigId` of the block) are built from the same manifest and the same stored content, so they
cannot name different configurations. `TrainingPlanService` keeps one snapshot per request (it is scoped), which is the unit of an operation: generating a
block, reading statistics or the rolling load. An activation that happens while a request runs affects the next request.

A shadow comparison asks for two snapshots at once (`ShadowSnapshotsAsync`, F5.3; see `engine-shadow-comparison.md`): the one in force and a published candidate named by id, built by the same code.

What it answers, and what it never answers:

| Situation | Result |
|---|---|
| Sealed configuration in force (activation log) | snapshot, source `Activation` |
| Empty log, legacy content sealed | snapshot of the legacy configuration, source `LegacyFallback` (the documented policy for a log without lines; logged as a warning) |
| Log in force points at a configuration that does not exist, no manifest, sealed content not published | `EngineConfigurationUnavailableException` (`Missing`) |
| Stored content or manifest that does not match its hash | `Corrupt` |
| Schema version or minimum engine version this build does not support | `Incompatible` (checked before the hash: another schema cannot be hashed with these rules) |
| Database or deserialization failure | `Technical` |

Every failure is logged at error level with its kind and then thrown. It is not an "expected" condition: it reaches the error handler (a ticket and a 500
with a trace id), so it is diagnosed. Nothing is substituted: not the catalog columns, not the legacy configuration, not an older line of the log. A
block is never written with a trace that hides the failure. Sealed content, once verified, is cached by the process (it is immutable and the tables are
append-only); the log and the manifest are read at every request.

History is unchanged: `ForRecordAsync` still resolves a record by its stored id, else by its date, else not at all (`NotReconstructible`), and never
substitutes another configuration.

### Consumers without an explicit configuration

`ExerciseCandidateMapper.Map` requires a context; there is no default. Two named modes exist for consumers with no snapshot of their own:

* **The snapshot in force**, for everything that describes what the engine does: plans, statistics, rolling load, priority-lift delivery, the
  administration plan preview and the catalog readiness (they fail like a plan would if the configuration cannot be applied).
* **`EngineContext.CatalogFacts`** (`ExerciseCandidateMapper.MapCatalogFacts`), the catalog rows as they are, only for consumers that read *facts about an
  exercise* and never a coefficient, a priority or a specificity. Allowed: `ShoulderPressRepair` (demanding and one-sided lifts for closing stored sessions,
  independent of the configuration; a test shows the facts do not change when priorities, coefficients and specificities do) and the administration
  overview **only while the configuration cannot be applied** (the page still renders, the counts then describe metadata, and a critical alert
  `engine-configuration` says what failed). A test pins this list.

Tests pin who may read `MuscleContributions` and `SelectionPriority` in `src`; each list can only shrink, so a new reader has to use the provider.
`selectionPriority` stays what the API, the administration panel and Android know: a cache with the legacy meaning and values.

## Trace and shadow comparison

* The generation trace is layout **6**: it adds `engineConfig` (`configId`, `contributionSet`, `priorityModel`, `selectionRule`, `manifestHash`,
  `source` — how the configuration was found). Blocks of layout 5 stay readable and are never rewritten; nothing is invented for them. When the
  configuration cannot be resolved the field is `null` (a missing configuration never stops a plan from being generated).
* `training_mesocycles.EngineConfigId` (nullable, additive migration `MesocycleEngineConfigId`) holds the same identifier for new blocks. Existing
  rows stay null; their configuration is found by date through the resolver and is reported as approximate.
* `EngineShadow.Compare` generates the same cases under two candidate sets and reports, per position of the plan (week, session, place), whether the
  exercise is the same. It is a pure function with no database, clock or state, so it cannot alter a real plan, and the report holds identifiers
  only. Comparing the legacy configuration with itself must give **zero** differences (tested over the whole catalog and a grid of 36 cases).
  A failed generation is reported as *not evaluable*, never as unchanged. The finer classification of a difference needs the selection rule to
  expose its candidate lists and arrives with that rule, not here.

## Preparation of the first non-legacy activation (F9)

**F9.1–F9.4 (2026-12-23)** closed the three technical blockers listed below: the priority model can carry the objective-priority section (no migration), `ObjectiveSteering` is the production consumer, and `EngineConfigOperations` with the console command `--engine-config` validates, publishes, activates and rolls back, the writes only on a database proven to be a disposable rehearsal one (the command line cannot authenticate anybody, so real operations are blocked until an authenticated path exists). Nothing is activated. See `f9-implementation.md` (reference), `f9-activation-request.md` (what the owner would authorize) and `f9-rehearsal-report.md` (the rehearsal).

`f9-activation-readiness.md` records what existed and what was missing to activate and what is missing to activate a priority model and a selection rule: the sealed priority model cannot yet store the candidate, no production code applies the rule and no command publishes or activates a non-legacy configuration. The activation log validator also refuses (V-E12) a step that moves the contribution set unless the configuration is a `coefficients` change.

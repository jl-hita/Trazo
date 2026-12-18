# Engine configuration

The engine reads three things that can change on their own: how much each exercise counts toward each muscle (the **contribution set**), how
exercises are ranked (the **priority model**) and the **selection rule**. A **manifest** (`configId`) names exactly one of each, and an
**activation log** says which manifest is in force. This page describes what exists, what is guaranteed and what is not done yet.

Stage of this document: the infrastructure with **exact parity** with engine 0.42.0. Only the legacy configuration exists and only it can
be activated. Nothing here changes what the engine generates, how statistics are computed or what the apps show.

## What is stored

| Table | Content | Immutable |
|---|---|---|
| `engine_contribution_sets` | Per exercise, the value (0, 0.5 or 1) of each muscle group, as canonical JSON, with its SHA-256 | Yes |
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
(`legacy`, `selection`, `priorities`, `coefficients`) and the validator checks it against the parent (`V-E05`). Priorities and coefficients are never
activated in the same step.

## Publishing is not activating

*Publishing* writes immutable rows; it changes no behaviour. *Activating* adds a line to the log. In this stage the only line that exists is the one the
publisher writes when the log is empty (`legacy-1-initial`, actor `system`), and the policy of this stage (`EngineConfigPolicy.F3`) refuses any other
configuration or scope (`V-E11`).

## The seeder cannot change it

* `EngineConfigPublisher` runs after the migrations and before the exercise seeder. For each row it inserts if absent, verifies the hash if present and
  **never updates**. A difference is logged as drift and the stored row stays.
* `ExerciseCatalogSeeder` does not reference these entities (a test reads its source) and only the publisher writes the log (a test scans the source).
* While the legacy configuration is the one in force, the engine still reads the catalog columns the seeder writes. The sealed content is the
  reference: after seeding, a startup check (`EngineLegacyParity`) compares the catalog with it and logs any difference, and a test fails the build
  if the seed's coefficients, priorities or lift specificity no longer give the sealed hashes. Changing any of them therefore needs a **new**
  configuration, not an edit of seed 1.
* From the first configuration other than the legacy one, the engine reads only sealed content, never the catalog columns, so restarting the API or
  deploying cannot overwrite what is active.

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

With the legacy configuration the providers return the catalog value itself, so every result is the same as before (a test compares the candidates
and a grid of generated plans with and without them, and with the sealed legacy content read as a configuration). A configuration other than the
legacy one is read only from its sealed content: restarting the API, which rewrites the catalog columns from the seed, cannot change it (tested with
a second activated set). An exercise that sealed content does not contain is *unknown*, never zero (`UnknownExerciseInConfigurationException`).

`EngineConfigService.CurrentContextAsync` resolves the configuration once per request. If the configuration cannot be read, the engine goes on with
the legacy one and the error is logged.

Two tests pin who may read `MuscleContributions` and `SelectionPriority` in `src`; each list can only shrink, so a new reader has to use the provider.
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

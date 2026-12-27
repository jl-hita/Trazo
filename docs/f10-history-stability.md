# F10 — Stable history: statistics read each record with the configuration it was made under

Status: **implemented in this change, not yet integrated** (pull request open, not merged). Production behaviour today is unchanged: while the only configuration that was ever
in force is configuration 1, every figure is identical to the one before (the tests below show it). Nothing here publishes, seals or activates a configuration.

## 1. The problem

Every training block stores the id of the engine configuration it was generated with (`TrainingMesocycle.EngineConfigId`), and the configurations, their five sealed tables and
the activation log are immutable and append-only. But the two statistics that add up muscle volume (the progress tab and the block summaries) asked for **the configuration in
force now** and applied its muscle contributions to **every** workout ever done. The day a configuration with other coefficients is activated (F12), every past week would have
been recalculated silently: history would change retroactively. That is the material gap F10 closes.

## 2. What was already in place, what was missing

| Piece | State |
|---|---|
| Immutable contribution sets, priority models, selection rules and manifests (database triggers refuse UPDATE and DELETE) | **A. Resolved** (R1–F9) |
| Append-only activation log, validators V-E06…V-E12, one contribution-set change per manifest | **A. Resolved** (F3, F9) |
| Id of the configuration stored with each generated block | **A. Resolved** (F4, G3) |
| Rule "its own id, else its date, else none, never another configuration" (`EngineConfigResolver.ForRecord`) | **A. Resolved** (F4), but **nobody read history with it** |
| Statistics read each workout with its own configuration | **C → done here** |
| A "recalculate with the current model" view (optional, labelled) | **C. Pending**, not needed until a second contribution set exists |
| Sealing every logged set with a configuration id | **D. Not necessary**: the block of the workout carries the stamp, and the workout belongs to one block |
| Dependence between the priority model and the contribution model | **D. None introduced** (the statistics read only the contribution set) |

## 3. The design

`EngineConfigService.ContributionsForRecordAsync(storedConfigId, recordDate)` answers the muscle contributions that applied to a record:

1. the configuration **stamped** on the record (the block of the workout, or the block being summarised);
2. with no stamp, the configuration the activation log had **in force at the record's date** (blocks and workouts from before the stamps existed fall here, and resolve to the
   legacy configuration, which is what was in force);
3. with neither, or with a stamp that names no configuration: **`null`** — "it cannot be known". The workout then counts for nothing in the muscle volumes (never zero as a
   value, never today's coefficients, never the catalog columns); sessions, sets and the exercise list are unaffected.

It reads only the manifest (checked: it exists, its schema is readable, the engine it needs is not newer, it matches its own hash) and its sealed contribution set. It does **not**
resolve the selection rule or compare the catalog, so a later change of the catalog or of the priorities cannot make an old statistic unreadable. A configuration that exists but
cannot be applied (set not sealed, incompatible, corrupt) is an `EngineConfigurationUnavailableException`, an explicit failure; it is never answered with another configuration.
`ReadManifestAsync` is now the one place that checks a manifest, shared by this and by the resolution of the configuration in force, so neither can accept what the other refuses.

`ProgressCalculator.Build` gets an optional `infoOfWorkout` function: the muscle volumes of each workout use the information (names, groups, contributions) of **its own**
configuration. The block summaries resolve one provider per block (its stamp, else the date it was generated). Workouts of the same configuration share one resolution.

## 4. Tests (`F10HistoryTests`, plus the existing statistics and engine-configuration suites)

* A record stamped with the legacy configuration keeps its coefficients when a later set 2 exists, whatever the date.
* A record without a stamp resolves by its date: before the activation it gets set 1, at the activation instant (inclusive) and after it set 2; today is never used.
* An unknown stamp, a missing date, a negative id: `null`, never another configuration.
* A configuration whose set was never sealed fails as `Missing`; one that needs a newer engine as `Incompatible`; a manifest that does not match its hash as `Corrupt`; the older
  configuration is untouched by the failure of the newer one.
* Resolving five times gives the same answer; it reads only (every table has the same number of rows and the log is identical afterwards).
* The calculator, with three workouts (legacy set, later set, unknown): legacy contributes 1×4, later 0.5×4, unknown 0; the same workouts give the same historical figures if a third
  set is in force today; sessions are still counted.

## 5. Limits that remain (deliberate or for later)

* The progress tab's **exercise list** shows what was done, with the catalog name. It depends on no muscle model: every performed exercise is listed whichever configuration is in force today (previously an exercise the configuration in force did not cover fell back to showing its id). Only the muscle volumes use a model, and they are resolved per workout. An exercise that a workout's configuration does not cover (for example one created after that set was sealed) is left out of that workout's volumes: unknown, never zero.
* Forward-looking advice (recovery advisor, next-session adjustments) keeps using the configuration in force: it is about the plan that is generated now, not about history.
* The optional "recalculate with the current model" view is not built.
* Android and the API contract do not change.
* Production state: the only configuration in force is configuration 1; this change moves no number.

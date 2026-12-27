# Delivery 3: the catalog column and the scale admit the tenths

Status (24-12-2026): **Implemented and tested; Evaluated in isolation; not Approved for activation; nothing published, sealed or activated.** Stacked on delivery 2 ([DELIVERY-2.md](DELIVERY-2.md), PR #431), on #430, #429 and #428.
No real coefficient changes: the seed still holds 0, 0.5 and 1.

## 1. Problem

The catalog column `exercise_catalog."MuscleContributions"` is the origin and seed of a contribution set (D-1) but its own admission layer was narrower than the engine's: a list of quarters `TrainingStimulus.Scale = {0, .25, .5, .75, 1}`,
"a primary muscle counts a whole set" and "a secondary counts less than a whole set". It admitted 0.25 and 0.75 (which a sealed set refuses, V-C04) and refused 0.1, 0.3, 0.4, 0.6, 0.7, 0.8 and 0.9 and every primary below 1.0 (which a set admits). Two layers disagreed, and the second rule tied role to size.

## 2. Change

* **One definition.** `ExerciseMetadataValidator` now asks `MuscleContribution.Refusal(value)` (the definition of #430, also used by V-C04 since delivery 2): the eleven tenths 0.0 to 1.0, `decimal`, nothing approximate. `TrainingStimulus.Scale` is removed (no other consumer).
  A stated 0.25 or 0.75 is refused with the same reason a set gives; they were never in set 1 or in the seed.
* **Role and size apart.** A primary muscle may count any tenth above zero (0.7, 0.8, 0.5...), a secondary any tenth up to 1.0; the role is the list, whatever the number. The catalog keeps the invariants that protect its integrity:
  a primary muscle takes part (zero only in cardio, as before), a coefficient names a muscle of the exercise, and the effective-secondary list equals the secondary muscles that count.
* **Editing without stating coefficients.** `AdminExercisesEndpoints.KeepGrading` forced primaries to 1; the logic moved to `ExerciseContributionKeeper.Keep` (testable): a primary keeps the tenth it counted, a counted secondary keeps its tenth,
  anything new gets the legacy default (1, 0.5, 0), and a stored value off the scale (an old quarter) falls back to the default instead of failing the edit.
* **No change** to roles, to the primary list, to the sealed sets, to the active configuration, or to the engine's reading (delivery 2 already makes the set the last word).

## 3. Source of truth (D-1 kept)

The column is read only when a set is built (the capture of set 1; a later delivery would build a candidate set from it) and by facts-only providers. The engine reads the sealed set; a later edit of the column cannot alter a sealed set (immutable, hashed), a block already planned
(its prescriptions copy their coefficients and its `EngineConfigId`) or a past statistic (F10). This delivery adds no read path that bypasses the configuration: `CatalogFactsProvider` is unchanged and the admission rules only decide what may be stored in the column.
A relation outside the exercise's lists cannot be written in the column (the catalog refuses it, 122 exercises in the hypothetical "Z" world); it can only be stated in a set (V-X).

## 4. Does it need a migration? No

* `exercise_catalog."MuscleContributions"` is `jsonb` and `engine_contribution_sets."ContentJson"` is text; neither has a CHECK on the values (the only CHECKs of the schema are on other tables: users, plans, translations, grants, referrals; verified by searching the configurations and migrations).
* JSON stores a decimal exactly (440 cases in #429: 0 mismatches), so 0.1 to 0.9 round-trip without conversion; the seed and the API already carry decimals.
* The admin panel and the API do not interpret the values beyond the validator (the only consumer of the column outside the backend is `Seeds/exercise-catalog.json`, which holds legacy values).
* No existing row is invalid under the new rule unless it holds 0.25 or 0.75, which no seed entry does. A database that held such a value (an admin edit) would be refused on its next edit and kept by `ExerciseContributionKeeper` as a default: it is read-only impact and was not observed.

## 5. Tests

* `Planning/CatalogDecimalContributionTests` (34): the eleven tenths as secondary and as primary (above zero), role intact for every combination (primary 0.7/0.8/0.5/0.1, secondary 0.7/0.9/1.0), a primary at zero refused except in cardio,
  the eight invalid values refused for both roles with the reason of the set validator, a coefficient outside the lists refused, the effective list following the coefficients, `ExerciseContributionKeeper`.
* Regression (EngineConfig, Planning, Training, Catalog, Admin, Exercise, Seed): 5210 tests, 5049 passed, 156 skipped, 5 failed (17 m 12 s). The failures were tests that pinned the old catalog rule or listed the readers of the column:
  two catalog cases (a primary at 0.5 and a secondary at 1 are valid now), the admin API test that stored 0.25 (now 0.3), the source scan and the reader allow-list (the moved `ExerciseContributionKeeper`). They were adapted and the four affected classes rerun: 86 of 86 passed; the whole regression was not rerun afterwards.
* Existing: `ExerciseMetadataValidatorTests` (seed entries still valid), the DecimalContributionStudy and its regenerated report, `Delivery3EvaluationTests` (2).

## 6. Evaluation D (`delivery-3/EVALUATION-DELIVERY-3.txt`)

The catalog worlds of the #429 study, admitted through the real catalog validator (153 exercises each), then read by the engine through a set built from the column (the same 134 scenarios).

| Measure | Result |
|---|---|
| Current catalog (0, 0.5, 1): admitted now / before | 153 / 153; plans differ from legacy: 0 |
| F12.3 proposal (seated calf raise, Calves 1.0 to 0.7, a primary below a whole set) | admitted now, refused before (152 -> 153); role stays primary |
| Secondaries at 0.1 to 0.9 (hypothetical) | 153 admitted now, 88 before |
| Principals at 0.9 (hypothetical) | 153 admitted now, 1 before |
| "Z" relations outside the lists | the catalog refuses 122 of 153 (list must equal what counts): they can only live in a set |
| Plans | those of delivery 2 for the same set; legacy worlds 0 of 134 differ |

Admitting a value is not approving it; the values are placeholders.

## 7. Limits

* No decimal value is approved and no candidate set exists: building one (by owner decision) from this column, validating it, sealing and activating it is outside this work.
* Admin screens, if any, that offer a fixed quarter list are not in this repository.
* Existing databases are not inspected here; the 0.25/0.75 note above is a reasoned bound, not a measurement.

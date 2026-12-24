# Delivery 1: explicit semantics and compatibility with the legacy behaviour

Status (24-12-2026): **Implemented and tested; Evaluated in isolation; not Approved for activation; nothing published, sealed or activated.** Builds on
[PROPOSAL.md](PROPOSAL.md) (PR #429) and the F12.6 role semantics (PR #428). The legacy values 0, 0.5 and 1 behave exactly as before; no coefficient, set, configuration or migration changes.

## 1. Decisions applied

**D-1. Origin of the coefficients.** The catalog column `exercise_catalog."MuscleContributions"` stays the *origin and seed* of the first decimal set and keeps its editing path and its guard
(`TrainingStimulus.Scale`, "a primary counts a whole set", `AdminExercisesEndpoints.KeepGrading`), none of which this delivery touches. The *sealed contribution set* is the engine's source of truth:
every counting consumer reads it through `IMuscleContributionProvider` (`SealedContributionProvider` ignores the catalog value); `CatalogFactsProvider` returns the column and exists only for facts
about an exercise. The information is copied from the column into a set when a set is built and sealed (set 1 was captured from the catalog by the legacy capture); after sealing it is immutable
(database triggers refuse UPDATE and DELETE) and hashed over its stored text, so a later edit of the column cannot alter a sealed or historical set, a block already planned (each prescription copies its
coefficients) or a past statistic (F10 reads each workout with its own configuration). The engine never combines the two sources, and no synchronisation is added.

**D-2. Strength selection (`TrainingExerciseSelection.Score`).** Evidence read: the code comment ("the one that trains more muscle groups is the better main lift (a deadlift before a Romanian deadlift)"),
the name of the sealed selection-rule-0 parameter that records it (`strengthBreadthBonusMax`, `EngineCanonical.cs`), and the fact that the count is `Contributions().Count`, whose entries are exactly the muscles with a
value above zero. It is a **breadth count: how many muscle groups take part**. Decision: every muscle with any contribution counts once, whatever its size, so it asks `MuscleContribution.HasAny`.
Rejected: counting only relevant contributions (>= 0.5). It would silently change the sealed rule 0 and the legacy ordering of lifts as soon as a 0.1-0.4 relation exists, and it answers a different question
(coverage that matters) than the one the code and the rule describe. The only consumer is `Score`; no other consumer shares the predicate by accident. Behaviour is identical for every real candidate (test
`TheBreadthBonusCountsAnyParticipationAndNotASize`).

**D-3. Bands.** Adopted as written:

| Contribution | Band | `HasAny` | `IsRelevant` | `IsPrincipal` |
|---|---|---|---|---|
| 0.0 | none | no | no | no |
| 0.1 to 0.4 | small | yes | no | no |
| 0.5 to 0.6 | relevant | yes | yes | no |
| 0.7 to 1.0 | principal | yes | yes | yes |

Thresholds: relevant from **0.5**, principal from **0.7**, each defined once in `Trazo.Training.MuscleContribution` (`RelevantMinimum`, `PrincipalMinimum`). `PrimaryMuscleRole.PrincipalMinimum` now aliases it
and `EngineConfigValidator.OnContributionScale` delegates to `MuscleContribution.OnScale`.

## 2. Contribution is not role

A **contribution** is the fraction of a hard set that counts for a muscle: a size, 0.0 to 1.0. The **primary role** is a functional classification of the exercise, read from the catalog's primary list
(`PrimaryMuscleRole`, F12.6). The **evidence class** (Principal, RelevantSynergist, Marginal...) belongs to the registry. A consumer's **weighting** is its own choice. `IsPrincipal` (a size >= 0.7) never
makes a muscle primary and a primary below 1.0 is never demoted; the consistency check V-O10 reports a mismatch and repairs nothing (tests `ASynergistAtPointSevenIsNotPromotedAndAPrimaryBelowOneIsNotDemoted`).

## 3. The predicates (`src/Trazo.Training/Engine/MuscleContribution.cs`)

| Name | Definition | Meaning | Used by |
|---|---|---|---|
| `OnScale(v)` | 0 <= v <= 1 and v is a multiple of 0.1 | may the value be stored in a set | `EngineConfigValidator.OnContributionScale` (V-C04) |
| `HasAny(v)` | v > 0 | the muscle takes part | `TrainingStimulus.Of`; strength breadth count (D-2); `TrainingExerciseAlternativeFinder` (work kept, comparison); `SessionTimeFit` (spare sets, hamstring protection); `TrainingMuscleFunctions.Fits`; generator (quadriceps present, glute-only hip extension); `PrimaryMuscleRole`; `ExerciseMetadataValidator` (counted secondaries) |
| `IsRelevant(v)` | v >= 0.5 | a contribution that matters: an indirect set counts | **glute filter** (`TrainingProgramGenerator.HingeTrainsHamstrings`, keeps a hinge that trains the hamstrings and drops the glute-only and upper-back variants); **superset overlap** (`TrainingSupersetPairing.Rank`: two exercises overlap when both are relevant for one muscle) |
| `IsPrincipal(v)` | v >= 0.7 | the muscle is mainly worked by the exercise | **hamstring floor** (`TrainingProgramGenerator.FullHamstringHinges`: the hinges whose set counts as direct hamstring work and may receive the week's missing set); `PrimaryMuscleRole.Consistency` (V-O10) |
| `BandOf(v)` | the band of the table above | | tests and reports |

The predicates are total: they never throw and answer for any decimal (above 1 is principal, below 0 is none); admission of a value is `OnScale`'s question.

### Why the three replaced comparisons use these predicates

* **Hamstring floor** (was `>= 1m`): its purpose is to add a set where it counts as direct hamstring work. That is a question about the size of the coefficient, and its strictness (only full hinges, 3 of the 6 that touch the hamstrings) is deliberate, so it takes the principal edge (0.7), not the relevant one.
* **Glute filter** (was `>= 0.5`): it asks whether the hinge "counts for" the hamstrings so that glute-only and upper-back variants are left out: a relevant contribution. A small (0.1-0.4) hamstring part does not make a hinge a hamstring hinge.
* **Superset overlap** (was both `>= 0.5`): the documented rule is "no muscle counts for half a set or more in both": relevant on both sides.
They do **not** share one threshold: two use 0.5, one uses 0.7, each for its own question.

## 4. Consumers that keep reading the coefficient directly (and why)

Volume, delivery, ceilings, balance, session dose, alternatives similarity (`min`/sum), time-fit spare, statistics (`ProgressCalculator`, `LoadMetrics`), recovery (`RecoveryAdvisor`), dose and the prescription copy
multiply or divide by the value: they are continuous in it and have no threshold to name. The catalog column's own guard (`ExerciseMetadataValidator` lines about "a primary counts a whole set" and "a secondary counts less
than a whole set", `KeepGrading`, `TrainingStimulus.Direct/Indirect` as defaults for a missing value) are D-1 territory and are left as they are. `TrainingStimulus.Scale` is **unchanged**: it is the
admission list of the column, no consumer of this delivery needs tenths in that layer, and a decimal set does not pass through it (see PROPOSAL.md section 1).
A test (`NoEngineOrApplicationCodeCompareAContributionWithABareThreshold`) scans `src` and fails if a contribution is compared with a bare threshold outside those files.

## 5. Compatibility

* Legacy values 0, 0.5, 1: every predicate equals the comparison it replaced; over the whole catalog the hamstring-hinge set, the glute filter and the overlap of **every** eligible pair equal the previous formulas (test `OverTheWholeCatalogTheThreeConsumersGiveTheirPreviousAnswerForTheLegacyValues`).
* The legacy contribution set keeps its hash (`1f18485ab8a3b807…`), and its canonical JSON round trip is unchanged; prescriptions stored before the coefficients still read with the defaults (1 and 0.5).
* The explicit primary list, F10 history, Android and the admin panel are untouched; no migration.

## 6. Evaluation (isolated, reproducible)

`delivery-1/EVALUATION-DELIVERY-1.txt` (test `Delivery1EvaluationTests`; regenerate with `TRAZO_DELIVERY1_WRITE=1`; two independent processes produced the same SHA-256 `dc1bf929806bc3c2b9dddd3a1e21ed9fe4522d965f888e29474c57e23cf32e4c`).
A is the **previous code**, represented by `delivery-1/previous-plan-hashes.txt`, a plan hash per world and scenario produced by running the #429 study at its commit `0bf321a` (file SHA-256 `1a9aec0c…`); B is this code on the legacy
coefficients; C is this code on hypothetical decimal coefficients (placeholders, not proposals). 134 scenarios, 15 worlds.

| Cause | Measured |
|---|---|
| Representation (B representation-only against A) | 0 of 134 plans differ |
| Thresholds (this code against the previous code, same world, 2010 world x scenario plans) | **0 plans differ**; the fingerprints of both are equal (`1a9aec0c…`) |
| Hinge classification (new principal edge vs previous `== 1`) | S0.7/S0.8/S0.9 secondaries: 6 hinges vs 3; P9 principals: 3 vs 0; unchanged elsewhere |
| Glute filter and superset overlap against the previous formulas | identical in every world (the edge stays at 0.5) |
| Values (hypothetical worlds against "A current", same code) | 110 to 132 of 134 plans differ; effective sets per week 97.26 to 110.29 (A: 105.52); muscles with work 10.22 to 13.86 (A: 10.52) |
| Unexplained cases | **0** |

Reading: the named predicates change no plan in the battery. The new principal edge changes the *classification* of hamstring hinges for values in [0.7, 1) but the hamstring floor (their only consumer) never acts
in these scenarios, so the effect shows in the hinge counts and in the unit tests rather than in a plan. All movement of plans comes from the hypothetical values.

## 7. Tests (`tests/Trazo.UnitTests`)

* `Training/MuscleContributionTests` (47 cases): the eleven values and their bands; the table of D-3; values that are not tenths (0.05, 0.15, 0.25, 0.33, 0.75, 1.1, -0.1, 0.30000000000000004) refused by `OnScale` and V-C04; written forms of one number; totality and monotonicity;
  legacy equivalence; the three consumers over the whole catalog and at the 0.4/0.5 and 0.6/0.7 edges (superset overlap, glute filter at 0.5, hamstring floor at 0.7); role not promoted or demoted; breadth bonus (D-2); legacy set hash and prescription defaults; the source scan.
* `EngineConfig/DecimalContributions/Delivery1EvaluationTests` (3): determinism and committed copy; legacy worlds identical to the previous code; integrity of the previous-hash file.
* Existing suites: `EngineConfig`, `Planning` and `Training` together: 4879 passed, 0 failed, 156 skipped (16 m 48 s).

## 8. Limits that remain

* No decimal coefficient exists or is approved; the evaluation values are hypothetical.
* The catalog column and `TrainingStimulus.Scale` still admit only 0.25 steps and a whole-set primary; if the owner later wants tenths in the column, that is a separate delivery (PROPOSAL.md D-1, option b).
* A set cannot add a relation the catalog lists do not count (rule V-X of the proposal is not built here); delivery 3.
* Rule 0 of the selection (`strengthBreadthBonusMax`) is documented, unchanged.
* The effect of the principal edge on a real plan has not been observed because the floor does not trigger in the 134 scenarios.

## 9. Addendum (delivery 2)

Delivery 2 ([DELIVERY-2.md](DELIVERY-2.md)) changed two things stated above: the world "Z set only" is no longer a legacy world (it states relations the catalog lists do not name, which the engine reads since V-X), and V-O10 no longer compares a coefficient with the principal minimum
(`PrimaryMuscleRole.Observations` carries those notes). `delivery-1/EVALUATION-DELIVERY-1.txt` was regenerated accordingly; the 0 plans that differ in the three legacy-coefficient worlds are unchanged. The earlier #429 report is kept as `EVALUATION-V1.before-delivery-2.txt`.

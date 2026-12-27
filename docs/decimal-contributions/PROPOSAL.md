# Decimal muscle contributions (0.0 to 1.0 in steps of 0.1): technical proposal

Status: **proposal, nothing implemented.** No product code, catalog row, sealed set, configuration, migration or workflow is changed by this document or by the study that comes with it
(`tests/Trazo.UnitTests/EngineConfig/DecimalContributions/`). Every figure below is reproduced by `EVALUATION-V1.txt` in this folder (see section 8) or by a named test.
Companion documents: [FUNCTIONAL.md](FUNCTIONAL.md) (plain language), [README.md](README.md) (index and state), [../muscle-contribution-scale.md](../muscle-contribution-scale.md) (F12.0/F12.1 contract),
[../primary-muscle-role.md](../primary-muscle-role.md) (F12.6 semantics), [../f10-history-stability.md](../f10-history-stability.md) (history).

Conventions: **Fact** = read in code or measured by the study. **Inference** = follows from facts but was not executed. **Hypothesis** = a value or behaviour assumed for a simulation.

## 1. Executive summary and recommendation

The question was whether `TrainingStimulus.Scale` (steps of 0.25) and the rule "a primary muscle counts a whole set" in `ExerciseMetadataValidator` must be changed to admit tenths.

**Finding 1 (fact): neither blocks decimal contributions where the engine actually reads them.** The engine counts with the values of a *sealed contribution set* read through `IMuscleContributionProvider`
(`SealedContributionProvider`, `EngineProviders.cs:48`), which ignores the catalog column. A set is checked by `EngineConfigValidator` rule V-C04 (`OnContributionScale`, `EngineConfigValidator.cs:37`), which
**already accepts the eleven tenths** and lives in the production project, not in a research tool. `TrainingStimulus.Scale` and the whole-set rule guard only the **catalog column**
`exercise_catalog."MuscleContributions"` (admin edits, seed, import). A decimal set reaches the engine without passing through them (test `ASealedDecimalSetGivesTheEngineItsOwnValuesWithoutPassingTheCatalogValidator`).
The statement in `primary-muscle-role.md` that these two rules "block decimal primaries in production" was too broad and is corrected there.

**Finding 2 (fact): the arithmetic and the storage are already decimal-safe; the dangerous parts are three comparisons and one hidden coupling.**
Volume, ceilings, balance, alternatives, time fit, statistics, recovery and dose multiply by the coefficient and are continuous in it. Persistence is text/jsonb without numeric constraints and the canonical form
(`EngineCanonical.Number`, `0.####`) represents every tenth exactly: **no migration, no change of hash of any existing set, no change of API or Android contract** (section 5 and 7).
What is *not* safe:

| # | Where | Today | What a tenth does (measured) |
|---|---|---|---|
| T1 | `TrainingProgramGenerator.cs:136` | a hinge "works the hamstrings fully" when the coefficient is `>= 1m` | principals at 0.9 make the set of such hinges go from 3 to **0** (world P9) |
| T2 | `TrainingProgramGenerator.cs:290` | glute-only filter keeps hinges with hamstrings `>= TrainingStimulus.Indirect` (0.5) | secondaries below 0.5 make it go from 6 to **3**; 1432 superset pairs become 1532 |
| T3 | `TrainingSupersetPairing.cs:49` | two exercises overlap when both counts are `>= 0.5` | same flip as T2 |
| H | `TrainingStimulus.Of` iterates the catalog lists, not the set | a relation takes part only if its muscle is primary or in `EffectiveSecondaryMuscles` | 187 relations written 0.1 in a set but absent from the list: the engine reads **0** of them, silently (world Z) |

**Recommendation: alternative B+ (section 8 of this document compares A, B and C).** Introduce a contribution value type separate from `TrainingStimulus.Scale`
(`MuscleContribution`: exact tenths, one validation, one canonical spelling), **keep `decimal` in memory and in the wire/storage formats**, and replace T1–T3 by three named predicates
whose definition equals the legacy comparison on {0, 0.5, 1} and equals the documented band edge on decimals. Leave the catalog column and `TrainingStimulus.Scale` as they are until the owner decides
whether the column keeps coefficients at all (section 13). Do not do a global replacement of 0.25 by 0.1, and do not reorganise the prescription format.

Measured basis (section 8): changing only the representation changes **0 of 134** generated blocks and **0** hashes; one documented F12.3 change changes 0; a uniform secondary value changes between 82 % and 93 % of the
plans, and the change comes from the coefficient, never from the representation.

## 2. Diagnosis of the current architecture

```
catalog row (exercise_catalog)            sealed set (engine_contribution_sets, text JSON, immutable)
  PrimaryMuscles[], SecondaryMuscles[],     exercise -> { group -> decimal }   canonical, hashed
  EffectiveSecondaryMuscles[],                       |
  MuscleContributions (jsonb)  <-- guarded by      | IMuscleContributionProvider (Sealed / CatalogFacts)
  ExerciseMetadataValidator                         v
          |  lists                        ExerciseCandidateMapper.Map(catalog, EngineContext)
          +------------------------------>  TrainingExerciseCandidate { PrimaryMuscleGroups, EffectiveSecondaryMuscleGroups, MuscleContributions }
                                                    |  TrainingStimulus.Of(primary list, effective list, stated values)
                                                    v
                            generator, allocator, balancer, alternatives, time fit  -->  prescription JSON (copies the coefficients)
                                                    |
                            statistics (ProgressCalculator), load (LoadMetrics), recovery (RecoveryAdvisor)
```

Facts:
* Counting never reads the catalog column: `SealedContributionProvider.Contributions` returns the set and throws `UnknownExerciseInConfigurationException` for an exercise it does not hold (unknown, never zero).
  `CatalogFactsProvider` returns the column and is documented as "not for selecting, ranking or counting".
* `TrainingStimulus.Of(primary, effectiveSecondary, stated)` is the single definition of effective volume (its own comment says so). The participation (which muscles count) comes from the two catalog lists;
  the value comes from `stated`, with defaults `Direct = 1` and `Indirect = 0.5` when a value is missing; a stated zero wins over a default; the result is clamped at 1.
* A generated prescription copies the coefficients it was planned with (`TrainingExercisePrescription.MuscleContributions`, JSON). Prescriptions stored before that carry none and fall back to the defaults.

## 3. Map of restrictions and consumers

### 3.1 Restrictions that admit only {0, 0.5, 1} or multiples of 0.25

| Restriction | File | Domain | Affects decimal sets? |
|---|---|---|---|
| `TrainingStimulus.Scale = [0, .25, .5, .75, 1]` | `TrainingPrescription.cs:231`; **only consumer** `ExerciseMetadataValidator.cs:200` | catalog column | No |
| "A primary muscle counts a whole set" (`value != Direct`, except cardio zero) | `ExerciseMetadataValidator.cs:210` | catalog column | No |
| "A secondary muscle counts less than a whole set" (`>= Direct`) | `ExerciseMetadataValidator.cs:217` | catalog column | No (and correct for any scale) |
| `KeepGrading`: primaries forced to `1m`, secondaries keep a value only in (0,1) | `AdminExercisesEndpoints.cs:320-325` | admin edit of the column | No |
| `Indirect = 0.5` as default for a missing value | `TrainingPrescription.cs:229` | fallback for prescriptions and rows without a stated value | Only for relations *absent* from a set (never for a stated value) |
| `>= 1m`, `>= Indirect` comparisons T1–T3 | see section 1 | engine selection | **Yes** |
| `EngineConfigValidator.OnContributionScale` (tenths) | `EngineConfigValidator.cs:37`, rule V-C04 | sealed sets | Already tenths |
| V-O09 / V-O10 (primary list present; principal ≥ 0.7, non-primary < 0.7) | `PrimaryMuscleRole.cs` | candidate sets (F12.6) | Already decimal-ready |
| Comment "(0, 0.5 or 1)" | `EngineConfigEntities.cs:7` | documentation | Wording only |

Not contribution restrictions (other domains, left alone): `SessionRecovery.InsufficientShare = 0.5`, `LoggedSets.SegmentsWeight = 0.5` (how a segmented logged set counts), repetition and RIR
steps of 0.5, `PreparationPhase` factors, `MinimumHamstringsPerQuadriceps = 0.5` (a ratio of volumes).

### 3.2 Consumers of the contribution value

| Consumer | Uses | Operation | Decimals as they are? | Different result with decimals? | History / compatibility |
|---|---|---|---|---|---|
| `TrainingStimulus.Volume`, `PriorityDelivery`, `VolumeDelivery`, `MuscleWeekObserver` | value | multiply by sets, sum | Yes | Yes, proportionally (that is the point) | prescriptions keep their own copy |
| `TrainingProgramVolumeAllocator` (ceilings, weights, `ExceedsSessionDose`) | value | multiply, divide by sum of values | Yes (guards against a zero sum exist) | Yes | none |
| `TrainingProgramBalancer`, `TechniquePlanner`, `SessionTimeFit.Spare` | value, key set | multiply; `> 0` | Yes | Yes | none |
| `TrainingExerciseAlternativeFinder` (`Kept`, `Compare`) | value | `min(a,b)/sum` | Yes | Yes (similarity labels) | none |
| `TrainingMuscleFunctions.Fits` | value `> 0` | participation test | Yes | Only through participation (H) | none |
| `TrainingExerciseSelection.cs:126` | **number of keys** | `+2 per extra muscle` (strength) | Yes, but counts any positive value | A 0.1 relation counts like a 0.9 one (world ZC: mean counted muscles 1.80 → 3.00) | none |
| **T1/T2/T3** | value vs constant | compare | **No** | Yes, discretely | none |
| `LoadMetrics`, `RecoveryAdvisor` (double) | value | multiply (`(double)contribution`) | Yes | Yes | forward-looking only |
| `LoadMetrics.Direct` | primary **list** | direct vs indirect split | Yes (already role-based) | split follows the list | none |
| `ProgressCalculator` / `TrainingPlanService.Statistics` | value, per workout | sum by week | Yes | Yes, but **per workout with its own set** (F10) | stamped config per block |
| `PrescriptionJson` | value | serialise/deserialise `decimal` | Yes, exact | none | old prescriptions carry none → defaults |
| `TrainingSelectionFingerprint.Contributions` | value | hashes `Decimal(value)` | Yes | A new value gives a new fingerprint on purpose | n/a |
| `EngineCanonical` / hashes | value | `ToString("0.####")` | Yes | Existing sets: identical text | immutable |
| F9 candidate builder, V-O09/V-O10, F12.3 rule | value + role | band edges | Yes | n/a | n/a |
| API `ExerciseCatalogEndpoints` DTO | column | `IReadOnlyDictionary<string, decimal>` | Yes | n/a | no contract change |
| Admin front end, Android | — | **no reference to contributions** (search of `admin/`, Android `app/`, `docs/`, `tools/`) | n/a | n/a | no change |

## 4. Semantic distinction: contribution, primary muscle, set fraction

| Concept | Meaning | Where it lives | Type |
|---|---|---|---|
| **Contribution** (coefficient) | fraction of one hard set that counts for one muscle in weekly effective volume; a modelling estimate, not activation | sealed set (and catalog column as origin) | decimal in [0, 1], tenths |
| **Primary muscle** (role) | functional classification of the exercise: the muscles it is *for* | catalog `PrimaryMuscles` list; read by `PrimaryMuscleRole` (F12.6) | list of groups |
| **Participation** | whether a relation exists for the engine | catalog lists (primary + `EffectiveSecondaryMuscles`); stated zero removes | derived |
| **Set fraction** | how much of a *logged* set counts (segments, techniques), `LoggedSets.SegmentsWeight` | logging | separate decimal |

`TrainingStimulus.Scale` is **the admission list of the contribution coefficient of the catalog column** (same magnitude: the dictionary it validates is the one `Of` multiplies, `TrainingPrescription.cs:244`).
`muscle-contribution-scale.md` §2.6 called it "a different thing"; it is not a different quantity, only a different *layer* (the column, not the set). It does not represent a set fraction, an intensity or a priority.
The rule "a primary counts a whole set" mixes role and magnitude; the F12.6 semantics already separate them in the engine, and the validator is the last place that still ties them.
Separating them completely is safe: the consequences are T1–T3 (made explicit below), V-O10 (already reports a principal below 0.7), and the admin `KeepGrading` forcing 1.0 on edit.

## 5. Recommended numeric representation

Compared on the eleven grid values and on weekly sums (`EVALUATION-V1.txt` §1, 11 values × 40 set counts = 440 cases):

| Representation | Exact tenths | Exact weekly sum | Canonical text / hash | Wire/storage compatibility | Verdict |
|---|---|---|---|---|---|
| `decimal` | yes | **0 mismatches** | `0.####`: five spellings of 0.3 give one | identical to today (jsonb numbers, canonical text, DTO) | **recommended in memory and I/O** |
| scaled integer (tenths) | yes | 0 mismatches | would write `5` for 0.5: changes the canonical content and the hash of every set unless converted at the boundary | breaks the DTO and the stored text | use only as the *validation* form (`Tenths(v)`), not as the stored form |
| `double` | no | **100 of 440 differ** | `0.1+0.2` spells `0.30000000000000004`: two spellings of 0.3 | works, hashes diverge | rejected |
| `float` | no | **83 of 440 differ** | worse | works | rejected |

Rules (all exercised by tests or by the report):
* Validation: `value in [0,1] && decimal.Round(value,1) == value` (existing `OnContributionScale`). `0.05, 0.15, 0.25, 0.75, 1.1, -0.1, 0.30000000000000004` are refused; `0, 0.1 ... 1` accepted.
* Non-numeric input: `NaN`, `Infinity` (JSON literals) throw `JsonReaderException`; `"0.3"` as a string throws `InvalidOperationException`; `1e400` throws `FormatException` in `ContributionSetContent.Parse`. A `double` must never be cast into a contribution: `(decimal)(0.1+0.2)` silently becomes `0.3`, hiding an inexact input.
* Comparison: with decimal, `==` against a tenth literal is exact; never compare a contribution computed in `double` (`RecoveryAdvisor` uses double only for the *result*, after the cast).
* Round trip API ↔ storage ↔ engine: JSON ↔ decimal ↔ integer tenths ↔ decimal is exact for the 11 values (test `RepresentingTheCurrentValuesInTenthsChangesNeitherTheSetNorTheHash`, and report §1).
* Hash determinism: unchanged canonical form; the hash of the current contribution set is the same before and after a tenths round trip (`1f18485ab8a3b807…`, report §3).

## 6. Changes required, by project and layer (not made)

| Project / layer | Change | Size | Behaviour on legacy values |
|---|---|---|---|
| `Trazo.Training` | `MuscleContribution` helpers: `OnScale`, `Tenths`, `FromTenths`, constants `PrincipalMinimum` (0.7, today in `PrimaryMuscleRole`) and `RelevantMinimum` (0.5). Predicates `IsPrincipal(c, listedPrimary)` and `IsRelevant(c)` | small | identical |
| `Trazo.Training` engine | T1 → `IsPrincipal`; T2 and T3 → `IsRelevant`; `TrainingExerciseSelection.cs:126` documented (or counts only relevant relations: owner/technical decision, section 13) | 4 lines | **byte-identical plans**, pinned by the 134-scenario report |
| `Trazo.Application.EngineConfig` | new validator rule V-X (proposed id): a set value above zero for a relation the catalog does not count (not primary, not effective-secondary) is **reported**, not ignored; text of `EngineConfigEntities.cs:7` updated | small | none (set 1 passes: it writes 274 positive relations and the engine reads the same 274) |
| `Trazo.Application.Catalog` | none now. Decision D-1 below decides whether the column gets tenths and the role-aware rule | 0 or small | n/a |
| `Trazo.Api` | none now. If the column gets tenths, `KeepGrading` must stop forcing `1m` on primaries | 0 or small | n/a |
| `Trazo.Infrastructure` | none: no migration (text/jsonb without constraints, no CHECK) | 0 | none |
| Android, admin front end | none: they do not read contributions | 0 | none |
| Documentation | corrections in `muscle-contribution-scale.md` §2.6 and `primary-muscle-role.md` (done with this proposal) | docs | n/a |

## 7. Historical compatibility and migration

Facts: (1) the contribution sets are immutable, append-only, protected by triggers, hashed over their stored text; (2) each block stores its `EngineConfigId`; (3) statistics read each workout with the configuration it was made under
(`EngineConfigService.ContributionsForRecordAsync`, F10: stamp, else date, else *unknown, never today's*); (4) each prescription copies its coefficients.

Consequences for decimals:
* **No database migration.** `engine_contribution_sets."ContentJson"` is `text`; `exercise_catalog."MuscleContributions"` is `jsonb`; there is no `CHECK` on either (`20261226100000_EngineConfigTables.cs`, `20261213100000_ExerciseStimulusAndRepRanges.cs`).
* Existing sets are read unchanged and keep their hashes (`ContributionSetContent.Hash` of the current set is equal before and after a tenths round trip).
* A later decimal set never recalculates past results: the study reads the same 16 workouts with their own set (488.2 effective sets) and, *wrongly*, with the later set for all (478.4): a silent recalculation would move history by **−9.8**; the F10 path moves it by 0 (report §5).
* A block already planned keeps the coefficients it was planned with, whatever is published later.
* Old prescriptions without stored coefficients are completed by the defaults `1` and `0.5`; those defaults must stay as they are.
* API and Android: no contract change (the DTO already carries `decimal`; Android has no consumer).

## 8. Quantitative evaluation (reproducible)

Run: `TRAZO_DECIMAL_WRITE=1 dotnet test tests/Trazo.UnitTests --filter FullyQualifiedName~DecimalContributionStudyTests` regenerates `EVALUATION-V1.txt`; without the variable the test compares byte for byte.
Two independent processes (output redirected with `TRAZO_DECIMAL_OUT`) produced files with the same SHA-256 as the committed copy (`ecd01a7f003e301d1d48dfc46d417db32b5b54e637c0f2e2c4fe4fcf86ee4254`; the last line of the report carries its own hash).
Scope: 153 active exercises, 463 relations, 134 synthetic scenarios (65 hypertrophy, 69 strength), one four-week block each, generated by the real `MesocycleGenerator` on in-memory copies. **Nothing is read from or written to a database, a sealed set or a configuration.**
The hypothetical values (S, M, P9, Z worlds) are placeholders to exercise the code and are **not proposals of any value**.

| World (what it isolates) | Same plan as A | Sets/wk | Effective sets/wk | A-plan re-read | V-O10 problems |
|---|---|---|---|---|---|
| A current (reference) | 134/134 | 64.97 | 105.52 | 105.52 | 0 |
| **B representation only** (tenths + canonical JSON) | **134/134** | 64.97 | 105.52 | 105.52 | 0; same set hash |
| **D F12.3 only** (seated-calf-raise/Calves 1.0 → 0.7) | 134/134 | 64.97 | 105.52 | 105.52 | 0 |
| S0.1 / S0.2 / S0.3 / S0.4 secondaries | 14 / 14 / 14 / 20 | 69.59 / 68.39 / 67.64 / 66.04 | 97.26 / 99.27 / 101.97 / 103.56 | 91.20 / 94.78 / 98.36 / 101.94 | 0 |
| S0.6 / S0.7 / S0.8 / S0.9 secondaries | 24 / 16 / 16 / 10 | 63.81 / 62.35 / 61.21 / 60.45 | 107.20 / 108.33 / 109.51 / 110.29 | 109.10 / 112.68 / 116.26 / 119.84 | 0 / 69 / 69 / 69 |
| M mixture (0.4 and 0.6 alternating) | 20 | 66.04 | 103.56 | 101.94 | 0 |
| P9 principals (1.0 → 0.9) | 2 | 69.51 | 103.00 | 96.76 | 0 |
| Z set only (zeros → 0.1, set only) | 134/134 | 64.97 | 105.52 | 105.52 | 0 |
| ZC set and list (the catalog's effective list follows) | 2 | 63.42 | 109.93 | 113.84 | 0 |

Reading:
1. **Representation (B vs A): nothing changes.** Same plans, same totals, same hash. A tenth is exactly representable end to end; the technical change is neutral.
2. **The only documented coefficient change (D) changes nothing in this simulation** (the exercise is not selected in any of the 134 scenarios).
3. **Everything that moves comes from the coefficients.** A uniform secondary value changes 90 / 90 / 90 / 85 / 82 / 88 / 88 / 93 % of the plans (0.1 … 0.9); the volume re-read of the *same* plan moves 91.20 … 119.84 against 105.52, i.e. the effect of a value on what is counted is proportional and monotonic (per muscle: triceps 8.93 → 6.26 at 0.3 and 11.60 at 0.7).
4. **Primary vs synergist:** lowering every principal to 0.9 reduces the counted volume of the same plan by about 8 % in total (10 % for chest, 10.42 → 9.37), keeps all 134 plans valid, but changes 132 of them and makes T1 select **0** hinges (3 today): the role is preserved by F12.6 while one *quantity-like comparison* still reads 1.0.
5. **T2/T3 flip at the band edge:** a secondary at 0.4 or lower stops counting as "relevant" (hinges kept by the glute-only filter 6 → 3, superset pairs 1432 → 1532); at 0.6 or higher nothing flips. That is the documented band edge (RelevantSynergist 0.5–0.6; Marginal 0.1–0.4), so it is consistent *if* it is made explicit.
6. **Participation (H):** writing 0.1 for the 187 zero relations of listed secondaries in a set changes **nothing** (0 of 187 read); making them count requires the catalog list to follow (456 participating relations instead of 274, mean counted muscles per exercise 1.80 → 3.00, which also changes strength selection through `TrainingExerciseSelection.cs:126`).
7. **History:** reading 16 logged workouts with their own configuration gives 488.2; with the later set for all 478.4; with the earlier set for all 492.0 (report §5).

Limits: a simulation of the selector and of the volume counting; not a physiological outcome. The 134 scenarios are the existing F5.8/F12 battery, one block each, no history rotation.

## 9. Tests to add during implementation

1. Behaviour-preserving refactor: the 134-scenario plan keys of world A equal before and after T1–T3 become predicates (golden of the plan keys, same method as `ProposalEvaluation`).
2. Predicate truth tables: `IsPrincipal` and `IsRelevant` over the eleven tenths, with and without listed-primary, equal to the legacy comparison on {0, 0.5, 1}.
3. `MuscleContribution`: accepts the eleven tenths; refuses 0.05, 0.15, 0.25, 0.75, 1.1, −0.1; `Tenths`/`FromTenths` round trip; the canonical spelling is unique; non-finite and string inputs refused.
4. V-X: a set that writes a positive value for a relation the catalog does not count is reported; set 1 passes; V-C16 (no row dropped) still holds.
5. A decimal set reaches the engine through `SealedContributionProvider` (exists: `ASealedDecimalSetGivesTheEngineItsOwnValuesWithoutPassingTheCatalogValidator`); a stated zero removes a relation (exists).
6. History: F10 tests with a decimal later set; a block planned before keeps its prescription coefficients; old prescriptions still read with the defaults.
7. Hash stability: the canonical content and hash of set 1 and of every sealed set in the repository fixtures are identical after the change.
8. If decision D-1 opens the column: validator cases for a principal at 0.7–0.9, a secondary at tenths, and `KeepGrading` preserving a decimal primary.
9. Study reproducibility: the committed `EVALUATION-V1.txt` equals a fresh run (exists).

## 10. Risks and mitigations

| Risk | Mitigation |
|---|---|
| Silent behaviour flip at T1–T3 when the first decimal set is published | make them predicates first (delivery 1), pinned by the golden; review each flip as a *band edge*, not as an accident |
| A set value that the engine ignores (H) gives the false impression that a relation was weighted | V-X reports it; shadow comparison must show counted relations, not only written ones |
| Two sources of truth (column and set) diverge after the first decimal set | decision D-1; until then document that the sealed set is the only counting source (already true) |
| Strength selection counts keys (`:126`), so a 0.1 relation counts like a 0.9 one | decide whether the key count means "relevant relations"; golden shows the impact before choosing |
| Someone casts a `double` into a contribution | `MuscleContribution` takes decimal or integer tenths only; tests 3 |
| Principal below 0.7 or non-primary at 0.7+ in a candidate set | V-O10 already reports it; it blocks the candidate, never repairs |
| Over-reading the simulation | stated limits; hypothetical values are never proposals |

## 11. Implementation sequence (small, verifiable deliveries)

1. **Named predicates** (T1–T3), no value change. Golden: 134 plan keys, report hash. Zero behaviour change.
2. **`MuscleContribution` helpers and unified validation** (`OnScale`, tenths), reused by V-C04 and V-O10; wording corrections. Zero behaviour change.
3. **V-X rule** (a set cannot carry a relation the catalog does not count). Set 1 passes.
4. **Decision D-1 and, if taken, the catalog layer**: tenths in `Scale`'s successor, role-aware replacement of the whole-set rule, `KeepGrading` fix, admin editor wording.
5. **Candidate decimal set and shadow evaluation** with approved values only (existing F9 shadow machinery; separate owner decisions to publish and activate).
Each delivery is a separate PR, integrates with CI green, does not publish, seal or activate anything and does not deploy.

## 12. Acceptance criteria for "the transition is complete"

* A set with any of the eleven tenths for an existing relation validates, hashes, is stored and counted exactly (tests 3, 5, 7).
* The 134-scenario golden of the legacy set is byte-identical after every delivery.
* No `==`/`>=` against a literal coefficient remains outside the named predicates (a test greps the engine for them).
* A relation that a set writes and the engine would ignore is reported (V-X).
* History is read per workout with its own set; a published decimal set changes no past figure (F10 tests with decimals).
* The documentation names one source of truth for counting and says what the catalog column is for.
* No migration was needed and none was written; the API contract and the Android app are unchanged.

## 13. Decisions

**Technical decisions made in this proposal (no owner input needed):**
* Representation: `decimal` in memory and in storage/wire; integer tenths only as the validation form.
* No migration; no change of hashes; no API/Android change.
* T1–T3 become named predicates equal to the legacy comparison on the legacy values.
* `TrainingStimulus.Scale` and the whole-set rule are not touched by the decimal sets; they are documented as the admission rules of the catalog column.
* The sealed set is the only counting source (already the case).

**Decisions that need the owner:**
* **D-1: what the catalog column is for after the first decimal set.** (a) Origin/seed only, with the legacy guard kept and the admin editor not offering coefficient edits; (b) the column also carries tenths (new scale, role-aware rule, `KeepGrading` fix). Recommendation: (a) now, revisit with the admin editor.
* **D-2: the meaning of the key count in strength selection** (`TrainingExerciseSelection.cs:126`): keep counting any positive relation, or only relevant ones (≥ 0.5). Recommendation: relevant ones; the golden quantifies the effect before the choice.
* **D-3: band edges as thresholds.** Confirm that "relevant" is 0.5 and "principal" 0.7 for T1–T3 (they equal the documented band edges). Recommendation: confirm.
* **D-4 to D-n (unchanged, separate):** the coefficient values, publication, activation (F12.6, D-28).

## Alternatives compared

| | A. Only unblock the representation | B. Contribution type separate from `Scale` (**B+ with predicates is recommended**) | C. Separate contribution, role and set weighting everywhere |
|---|---|---|---|
| What | replace 0.25 list by tenths, drop whole-set rule | A value type with one validation and spelling; predicates for T1–T3; `Scale` stays for the column | new model for role, participation and weighting; prescription and set formats change |
| Cost | tiny | small (≈ 5 small PRs) | large (new prescription format, migration of stored prescriptions, API) |
| Risk | T1–T3 flip silently; H unseen; `Scale` stays conceptually muddled | low; golden-protected | high; touches history and every consumer |
| Semantic clarity | low | high where it matters | highest |
| Compatibility | good | good | needs versioned formats |
| Verdict | rejected: it hides the three real hazards | **recommended** | rejected: no measured need; the participation coupling is solved by one validator rule (V-X), not by a new model |

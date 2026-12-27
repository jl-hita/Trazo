# Integrated review of the decimal-contribution chain (#428 to #432)

Scope: the five pull requests read as ONE functional change, the history of prescriptions made before it, what V-X changed in reports, and the exact sequence to integrate it. It repeats none of the audits of the individual deliveries (see DELIVERY-1, -2 and -3). Nothing here approves a coefficient, publishes, seals or activates a set, or touches production.

State read on 24-12-2026: all five are open and CLEAN, each branches from the current `main` (361f87b8) through the previous one, `main` merges the last one without conflict, and every CI check of each head is green.

| PR | Branch | Base | Head |
|---|---|---|---|
| #428 | `feature/f12-6-primary-semantics` | `main` | `c4f45799` |
| #429 | `feature/decimal-contributions-proposal` | #428 | `0bf321ad` |
| #430 | `feature/decimal-contribution-predicates` | #429 | `23d1101d` |
| #431 | `feature/decimal-contribution-vx` | #430 | `49bd5988` |
| #432 | `feature/decimal-catalog-scale` | #431 | `0bf36cd8` |

## 1. Integrated review

| Aspect | State | Evidence | Problem found | Action |
|---|---|---|---|---|
| The catalog is origin and seed | Holds | The seeder and the publisher copy the column into a set; no engine code reads the column (`EngineProvidersTests` reader allow-list, `MuscleContributionTests` source scan) | none | none |
| The sealed set is the engine's source of truth | Holds | `EngineConfigService` builds `SealedContributionProvider`; `CatalogFactsProvider` is used only by consumers that read facts (admin overview, shoulder-press repair) | none | none |
| A set's relations are not ignored for not being in a list | Holds | V-X in `TrainingStimulus.Of`; `VxReviewEvaluation` (182 of 187 read, the other 5 belong to an exercise the engine does not plan) | none | none |
| Absence is not zero; a stated zero means something | Holds | `RelationState`, `ContributionRelationTests` (31), `HistoricalReadingTests` cases C and D | none | none |
| The role is independent of the coefficient | Holds | `PrimaryMuscleRole` reads the list; V-O10 reports only a missing list; notes for size/role are non-blocking | none | none |
| The named predicates are the single definition | Holds | `MuscleContribution` (HasAny, Relevant, Principal, bands, OnScale, Refusal); source scan test | none | none |
| One decimal validation | Holds | V-C04 and the catalog validator both call `MuscleContribution.Refusal`; messages use the invariant culture | none | none |
| No lossy conversion or rounding | Holds, one observation | Contributions are `decimal` in the model, the set, the catalog column and the prescription. The only `double` is the recovery advisor's own score (`RecoveryAdvisor.EffectiveSets`), a heuristic that is already a double product with intensity factors; it stores nothing and compares no coefficient | none | none; kept as is |
| No duplicated active source | Holds | One set per configuration; the catalog column is not read by the engine | The catalog endpoint serves the column to clients as information | The Android app does not read it (no reference in the app source); it must not be read as engine truth, stated in D-1 |
| Lists that mean role or classification are still lists | Holds | Slots, `PrimaryMuscleRole`, limitation areas, quality-analyzer raw counts and the stored stimulus of old prescriptions read lists on purpose (DELIVERY-2 classification) | none | none |
| Compatibility of legacy coefficients | Holds | 0 of 134 plans differ in the legacy worlds in each delivery (A, B, C and D evaluations) | none | none |
| End to end, not only in isolated tests | Holds | The chain's CI regression and the evaluations run the real generator, validator, catalog mapper and providers; two integration tests of F10 read stamped history from a disposable database | none | none |
| History of prescriptions | Holds for everything that exists; one explicit guard added | Section 2 | A set sealed in the future with a relation no list names reads differently from before | `ContributionReadingGuard` lists those relations read-only; documented rule and query below |

Result: the chain is **technically ready for integration**. No defect required changing #428 to #432.

## 2. History of prescriptions

### What is persisted, and what is reproduced

| Data | Where | Written when | Mutable later |
|---|---|---|---|
| The exercise, its sets and its primary and secondary lists | the prescription JSON of the session | when the plan is generated, swapped or extended | by the user's own edits |
| The secondary muscles that count (`effectiveSecondaryMuscleGroups`) | the prescription JSON | at generation; absent in the oldest prescriptions (completed from today's catalog by `PrescriptionJson.CompleteStimulus`) | no, except the completion of the oldest ones |
| The coefficients of the exercise (`muscleContributions`) | the prescription JSON | copied from the set in force at generation; absent in older prescriptions (then 1 for the primary muscles and 0.5 for the effective secondary ones) | no |
| The configuration the block was generated with | the mesocycle (`EngineConfigId`) | at generation | no |
| The coefficients of that configuration | the sealed set (`engine_contribution_sets`), hashed, immutable | when sealed | never |

What is recomputed on each read, never stored:

* The dose of a prescription: `TrainingStimulus.Of(lists, stored coefficients)`. It uses the stored lists and the stored coefficients; nothing from today's set.
* The statistics (progress per muscle, block summaries): per workout, `ContributionsForRecordAsync(stamp, date)` gives the provider of the workout's own configuration (F10); the exercise lists come from the current catalog row. A workout with no stamp and no date counts for nothing (unknown, never today's values).

### Distinctions

* **Persisted historical data**: the prescription JSON, the stamp and the sealed set. Never rewritten by this chain.
* **Reproduction of the original calculation**: reading with the stamp's set and the stored lists and coefficients. Exact, as shown below.
* **Reinterpretation with the current semantics**: reading the same records with V-X. It differs from the original only if a stored or sealed coefficient above zero names a muscle that no list names.
* **Voluntary recalculation with a later configuration**: only on request, in memory, over the same lists; it writes nothing (case E).

### Regression cases (`HistoricalReadingTests`, 7 tests)

| Case | What is read | Before V-X | After V-X | Preserved |
|---|---|---|---|---|
| Whole catalog | every exercise of the reviewed catalog with its coefficients | reference function that applies the lists first | `TrainingStimulus.Contributions` | identical for all 152 candidates |
| A | a relation the lists name | counts its stored value | same | yes |
| B | a relation only the stored set states | ignored | counts its stored value | **no, by design**; none exists in the catalog or in set 1 |
| C | a stated zero for a listed muscle | removed | removed | yes |
| D | no row for a listed muscle, or a prescription with no coefficients at all | default 1 or 0.5 | same | yes; a muscle no list names counts nothing |
| E | recalculation with a later configuration | n/a | different values, stored text unchanged | the record is not touched |

### Why the history is reproduced exactly

The only reading that changed is B. For B to exist, a stored coefficient above zero must name a muscle that no list names. In the reviewed catalog and in set 1 (captured from it) there is none: the first test proves identical results, exercise by exercise, and the delivery evaluations show 0 of 134 plans moving in every legacy-coefficient world. The catalog validator already refused such a row (a coefficient must name a muscle of the exercise, and a counted secondary must be in the effective list), so a prescription written by the product cannot carry one.

### What is not reproducible and why

* The oldest prescriptions that have no `effectiveSecondaryMuscleGroups` are completed from today's catalog list (before this chain too). If an administrator edits that list later, those old sessions read the new list.
* The statistics read the exercise lists from the catalog row as it is today (before this chain too). A list edited after the workout moves the muscles that have no row in the workout's set. Set 1 states a row for every muscle its lists name (relation states in set 1: 274 positive, 0 zero, 0 not stated), so the edit would change only a muscle that the set does not state.

Neither limitation comes from this chain. Removing them needs a stored snapshot of the lists with each prescription or each workout: a migration and a product decision (decision D-52), not done here.

### The guard

`ContributionReadingGuard.RelationsOnlyTheSetStates(set, lists)` returns the relations above zero that a set states and no list names, read-only. Rule: **before integrating, and before sealing any set, the list must be empty or its relations must be reviewed**; a set with a non-empty list reads differently under V-X than before, and the workouts stamped with it would be counted with V-X. Only set 1 exists in the repository and in the tests. The owner can confirm there is no other set in the production database with this read-only query (it changes nothing):

```sql
SELECT "Version", "ContentHash", "PublishedAt" FROM engine_contribution_sets ORDER BY "Version";
```

If it returns only version 1, there is nothing to migrate. If it returns another, its content is checked with the guard against the production catalog lists before integrating.

## 3. V-X: before and after

The reports before V-X are kept (`EVALUATION-V1.before-delivery-2.txt`) beside the new ones (`EVALUATION-V1.txt`, `delivery-2/`, `review/EVALUATION-VX-RELATIONS.txt`).

| Question | Before V-X | After V-X |
|---|---|---|
| 187 relations of "Z set only" read | 0 (the lists decided) | 182; the other 5 belong to `rowing-machine`, a Cardio exercise the engine does not plan |
| Relations that count in the world | 274 | 456 (274 + 182) |
| Plans that differ from the previous code | n/a | 132 of 134, only in "Z set only" |
| Of those, plans that differ from "ZC set and list" (same relations also in the lists) | n/a | 0 |
| Selection of exercises changes / only the number of sets | n/a | 112 / 20 against "A current" |
| Legacy worlds (A current, B representation only, D F12.3 only) | n/a | 0 plans differ |
| Primary lists changed | n/a | 0 (the role is read from the lists) |
| Unexplained differences | n/a | 0 |

The F12.3 proposal report (`docs/muscle-evidence-registry/proposals/EVALUATION.txt`) had to be regenerated because two of its hypothetical worlds declared relations outside the lists; they are now read, and the numbers moved (C 242 to 233 of 260, C2 164 to 168 of 260; A and B unchanged). That is the new semantics and not a regression; the old report is in git history.

A larger set of covered muscles is a property of the hypothetical values; it is not evidence of more hypertrophy.

Reproduced in two independent processes: the V-X report is byte-identical (SHA-256 in its last line), as are the delivery-1 and delivery-2 reports.

## 4. Integration plan (not authorised; for the owner to authorise explicitly)

Repository facts: merge commits, squash and rebase are allowed; branches are not deleted after merging; required checks on `main`: `build-and-test` and `build`; `deploy.yml` runs only on `workflow_dispatch` and nothing in a merge starts it. Backend CI also runs on a push to `main` that touches `src/**` or `tests/**`; its `reuse` job skips the tests when the tree is exactly the one a pull request already approved.

Use **merge commits** (squash would rewrite the chain and make the next pull request conflict).

For each step, in order:

1. Check the pull request is CLEAN, its base is the intended one and the checks of its head are green.
2. Merge with a merge commit.
3. Wait for Backend CI on the new `main` (it runs the tests or reuses the approved tree) and read the result.
4. Retarget the next pull request to `main` (`gh pr edit <next> --base main`), wait for its checks to be green again on the new base, and repeat.

| Step | Merge | Then | Expected CI on the new `main` |
|---|---|---|---|
| 1 | #428 | retarget #429 to `main` | Backend CI (code and tests change) |
| 2 | #429 | retarget #430 | Backend CI |
| 3 | #430 | retarget #431 | Backend CI |
| 4 | #431 | retarget #432 | Backend CI |
| 5 | #432 | none | Backend CI |

Alternative with the same final state: merge only #432 (it contains the four before it, and `main` merges it without conflict) and close the other four as contained. Not recommended: it hides which behaviour each pull request introduced.

After the last merge: confirm `main` equals the head of #432 plus the merge commits, confirm `deploy.yml` still has only `workflow_dispatch`, and confirm no deployment ran. **Deploying is a separate decision.** The chain changes no coefficient and activates no configuration, so a deployment would not change what any plan or statistic says; that is covered by the evidence above and is not an approval to deploy.

Rollback before deployment: revert the merge commits in reverse order (a revert is a new commit and a new pull request). After a deployment, rollback is a deployment of the previous commit.

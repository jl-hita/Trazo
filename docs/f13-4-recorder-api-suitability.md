# F13.4 — Decision coverage, selection recorder, explanation route and alternative suitability

Status: implemented on the backend and tested; **not merged, not deployed, nothing activated**. This delivery is based on the F13.3 branch (pull request 450), which is based on 449; it cannot be merged before them. The Android app is unchanged (see section 7).

## Level A — What changed for people

* Every operation that changes a plan now leaves a record of **who decided** (the user or the engine) and what it replaced, not only swaps and additions: manual plan edits, re-applying a durable edit, a change of limitations, a change of training days, a session-time change, a volume adjustment, a load change, a regeneration and the engine's own adaptations.
* A new route returns **why an exercise stands in a session**, from those records. It is data, not text: the apps write the wording in the user's language.
* The swap popup data gain a **suitability** statement per alternative with four categories: *matches*, *close*, *partial*, *different*. It says what the catalogue can compare and never claims equal hypertrophy.
* What is not yet recorded is said so. The engine's own reasons (the need, why it was chosen over others) are **not stored yet**, so for an exercise nobody changed the route answers "not recorded". Nothing is invented.

Premium rules, as decided by the owner: a Premium user reads explanations; a user whose Premium lapsed keeps reading what was **already recorded** and gets nothing new; a manual plan has no explanations.

## Level B — Technical description

### 1. Decision kinds and meaning of "not recorded"

`DecisionKinds` now maps every plan-changing adaptation row to a kind (`DecisionKinds.FromAdaptationKind(rowKind, source)`); rows that are not decisions (a skipped session, a review, an unknown user kind) map to no kind and get no record. The record is derived inside `TrainingPlanService.Traced` for every operation that carries changes, so no operation can forget it.

For a slot the reader distinguishes:

| State | Meaning |
|---|---|
| Absent | the row predates decision records, or the operation is not a decision: *not recorded* |
| Valid | a readable record, shown as such |
| Unreadable | a record is present but does not parse or has unknown fields: **fail closed**, the exercise is never claimed as the engine's |
| Not applicable | the aspect cannot hold for this author (an engine reason for a user's choice) |

### 2. Regeneration

A regeneration (days, limitations, session time, plan regeneration) writes **one** decision. It lists `EndedSessions` (sessions discarded), `CreatedSessions` (new ones) and `Replacements` (exercise swapped out by the engine to honour a limitation, with `chosenBy`). Sessions it creates inherit nothing from the discarded ones: their exercises are the engine's own selection, so a manual choice is never attributed to the engine and an engine choice never to the user. The earlier records of discarded sessions are not edited (they remain readable through `EndedBy`). When the engine replaces an exercise because of a user's change of limitations, the replacement is the engine's choice, and it supersedes an earlier user swap in that slot.

### 3. Selection recorder (F13.2)

`DecisionRecorder` implements the engine's `ISelectionObserver` and turns the real selection trace into `EngineSelectionFacts` per placed exercise: the need (gap, muscle below range), the criterion and the alternatives considered, the position in the pool (a position, never the priority value), the constraints that removed candidates (grouped by rule) and rotation continuity. An aspect with no event is **null**, which the explanation builder reports as not recorded. When the trace was truncated (more than `SelectionLimits.MaxEventsPerRun` events), the facts are marked partial. Tests run the real generator on the real catalogue: the plan is identical with and without the recorder, the facts are reproducible, and an exercise that was not placed has none.

**Not wired in production.** The generator accepts one observer and that slot is held by the objective-steering observer, and the facts need an additive nullable column (or a table) to be stored with the block. Both are small, but they change what production writes, so they are left as a pending decision (section 8). Until then the route reports engine reasons as not recorded.

### 4. Explanation route

`GET /api/v1/plans/current/sessions/{sessionId}/exercises/{exerciseId}/explanation`

* The session is looked up inside the caller's own active plan: another user's session is "not found" (no information about its existence).
* Premium and generated plan: `access: "full"`. Lapsed Premium on a generated plan: `access: "history"`, `readOnly: true`, same recorded content. Manual plan: 400 `not_allowed`. No plan: 404.
* The answer is `decision-explanation/1`: author, whether the engine's reason applies, the nine aspects with their basis (Demonstrated, Partial, NotRecorded, NotApplicable), the chain of decisions that touched the slot, and `endedBy`. It carries codes and numbers, never user-facing text, internal ids of other users or configuration.
* Volume: when a decision changed the prescription, the direct, secondary and total-equivalent volume change is included; "participates without magnitude" is never shown as zero.

### 5. Alternative suitability (implemented)

`TrainingAlternativeSuitability.Of(alternative)` returns, for each alternative, a category and a list of dimensions; the field is optional on `AlternativeView` (`suitability`), so older apps ignore it.

| Category | Rule | Pairs in the real catalogue |
|---|---|---|
| matches | the search says same | 638 |
| close | similar, not clearly less loadable | 56 |
| partial | similar and clearly less loadable, or matched by muscles only | 260 |
| different | a primary muscle or a direct function is lost | 240 |

Dimensions: primary muscles, direct functions, movement pattern, load capacity (kept / lost / differs / lower), and material (available). Hypertrophy equivalence, progression beyond load and known limitations are always `notCompared`: the catalogue has no data. No score, no "equivalent", no "poorly suited". The category is recomputed from the finder's output, never stored, so no stored swap is reinterpreted.

### 6. Tests

* Pure: classifier rules and whole-catalogue consistency and determinism; operation mapping and regeneration semantics; recorder against the real generator and the real catalogue.
* End to end (`DecisionPersistenceTests`, run on SQLite locally and on PostgreSQL with the real migrations in the pipeline): a swap stored with author and supersedes and read back; successive swaps as a chain with no earlier row edited; a block swap; an added exercise; a days change as one decision with no duplicates and no inheritance; a limitation change; a lapsed Premium keeping the recorded explanation but not making decisions; a manual plan and another user's session; a row without decision and an unreadable one never turned into an answer; suitability on every alternative.
* **Local limitation:** the PostgreSQL variants cannot run on the development machine (no database server there); they run in the pipeline. The SQLite variants share the same scenarios.

### 7. Android

The Android app (`AlternativeView` in `Models.kt`, popup in `WorkoutScreen.kt`) already reads `similarity`, `lostMuscles`, `lostFunctions` and `lessLoadable`. It ignores the new `suitability` field. Showing the four categories needs: an optional field in the DTO, popup rows and strings in the 28 languages (not machine-translated into the product without review), and the physical-device check. Volume parts (direct, secondary, total equivalent, without magnitude, unknown) are likewise not read by the app today: `MuscleVolume` and `BlockMuscle` carry a single effective-sets figure. No endpoint was invented and no Android file, `minSdk` or recommended version was changed. A screen for explanations would be incomplete until engine reasons are stored, so none was started.

### 8. Pending decisions

1. **Presentation of explanations** (where the entry point lives, how much detail to show).
2. **Lapsed-Premium rule** as implemented (history stays readable, nothing new) — confirm it is also what the store and legal text will say.
3. **Storing engine reasons**: an additive nullable column on the block or a table, plus a composite observer (objective steering and recorder). Needed before the route can say anything about engine-selected exercises.
4. **Performed volume** audience, window and tier before it is exposed as a product feature.
5. **Final wording of the four suitability labels** (working labels only here).

### 9. What this delivery did not do

No change to generation, coefficients, volume targets, priorities or production configuration; policy B not activated; no migration; no change to workflows, `deploy.yml`, `minSdk` or the recommended version; nothing merged, deployed, published, sealed or activated.

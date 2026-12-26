# F13.5 — The engine's own reasons: composition, persistence, connection and contract

Status: implemented and tested on the backend; **not merged, not deployed, nothing activated**. Based on the F13.4 branch (pull request 451), which is based on 450 and 449; it cannot be merged before them. Android is not changed (see `f13-5-android-specification.md`).

## Level A — What changed for people

Before this delivery the explanation route could say who decided an exercise but not **why the engine chose it**: that part always read "not recorded". Now, when TRAZO builds a block (a new plan, the next block, or the sessions regenerated after the user changes the training days), it keeps the reasons the engine itself emitted while choosing each exercise — what the plan needed, the criterion that decided, what lost, which constraints removed options, how it continued the previous block — and stores them with the sessions. The explanation route reads them back later without running the engine again.

What stays true:

* Only reasons the engine really emitted are stored. Nothing is reconstructed afterwards; an exercise the engine did not place through a recorded step has no stored reasons and reads "not recorded".
* A choice made by the user, or an exercise that replaced another, never carries the engine's reasons; the old record stays in the history but is not shown for the new choice. Going back to the original exercise is still the user's choice.
* A plan that was generated before this delivery has no stored reasons: its explanations read "not recorded", exactly as before.
* If the engine's trace was cut, an observer failed, or a later engine decision touched the session, the stored reasons are shown as **partial**, not complete.
* Premium rules are unchanged: current explanations need Premium, what was already recorded stays readable after Premium lapses, manual plans have no engine explanations, and a user can only read their own sessions.

## Level B — Technical description

### 1. Composed observer (D-151, part 1)

The generator accepts one observer. `CompositeSelectionObserver` composes the caller's observer (the objective steering, or none) with the `DecisionRecorder`:

| Concern | Rule |
|---|---|
| Events | every event goes to both, the primary first; neither can hide an event from the other |
| Steering (`Prefer`) | the primary's only; the recorder has no say, so it cannot change which exercise is chosen |
| Run context and constraint declaration | the primary's only |
| Recorder fault | swallowed; marks its own record as cut (`Truncated`); the primary is unaffected |
| Primary fault | the recorder still sees the event, then the fault is raised as it would have been without the recorder (the generator counts it as an observer fault) |
| No recorder | `Compose` returns the caller's observer untouched: the generator is called exactly as before |
| No primary (legacy rule) | the recorder alone observes; the plan is unchanged |

`MesocycleGenerator.Generate` takes an optional `recorder`, composes it itself and returns it in `MesocycleGeneration.Recorder`, so the recorder of the generation finally used travels with that generation (the block builder may run the generator several times for checks and fallbacks; each run has its own recorder). Tests (`ComposedObserverTests`) run the real generator on the real catalogue with the real objective rule over 16 scenarios of the battery: plans serialise identically with and without the recorder, the steering outcomes are identical, and with the legacy rule and no observer the plan is also identical.

### 2. Storage (D-151, part 2)

New table `plan_engine_facts` (migration `20261227100000_PlanEngineFacts`, additive, no change to an existing table, so a previous version of the code running during a rolling deploy is unaffected):

| Column | Meaning |
|---|---|
| `Id`, `PlanId`, `SessionId`, `ExerciseId` | the row; one per session and exercise (unique) |
| `GenerationId` | all rows of one generation run share it |
| `Origin` | `initial` (new plan), `block` (next block), `days` (days change) |
| `AdaptationId` | the decision that originated the generation: the days-change adaptation; null for a new plan and the next block |
| `EngineVersion`, `SchemaVersion`, `Truncated`, `RecordedAt` | provenance |
| `FactsJson` | `engine-facts/1`: only the aspects the engine recorded; an absent aspect is "not recorded" |

* **Append-only**: no property can change after save (the context refuses it for every provider) and a PostgreSQL trigger refuses UPDATE and TRUNCATE for statements outside the application. Rows are deleted only through the foreign keys (session or plan), which is what removing a user's data needs.
* **Referential integrity**: foreign keys to the plan, the session and the decision, all cascading.
* **Same transaction**: the rows are added to the same `SaveChanges` as the sessions (and, for a days change, the decision), so they exist together or not at all. A concurrent creation that loses the unique index leaves neither.
* **Closed reader** (`EngineFactsStore`): an unknown field, wrong type or unknown schema is "unreadable" and is read as "not recorded"; facts are never completed or guessed. A record with no aspect is not stored.
* **Migration**: no way back that loses plans; reverting drops the table, which loses only explanations. A plan generated before it has no rows and reads as before.

### 3. Connection to generation (Phase 3)

| Operation | Rows | Notes |
|---|---|---|
| New plan | yes, `initial` | |
| Next block (generated when the week is read) | yes, `block` | |
| Days change | yes, `days`, tied to the days-change decision | sessions of earlier weeks keep their rows byte-identical; discarded sessions' rows go with them |
| Session-time change | **no** | it rewrites existing sessions in place; the earlier rows stay, and the explanation marks them partial when a later decision touched the session |
| Limitation change | no new rows | the engine's replacement is recorded in the decision (F13.4), not as a selection trace |
| User swap, user addition, manual edit | no | a manual choice never gets an engine row |
| Load change, volume adjustment, adaptation | no | they are decisions (F13.4); they do not select exercises |
| Manual plan | no | there is no generator |

How a row is attached to a saved session (`EngineFactsFor`): the generator opens its gaps for the first week of the block and repeats them; a gap's session is its position in the week. A row is created only when the saved session holds an exercise the recorder saw placed through a gap at the same position of the week and the session pairs with the generator's own (same week and title). Anything that does not pair is not claimed. The reason recorded for a position is therefore the one of every week that holds the same exercise there; this is stated in the contract, not hidden.

### 4. Explanation contract `explanation-api/1` (Phase 4)

Route (unchanged): `GET /api/v1/plans/current/sessions/{sessionId}/exercises/{exerciseId}/explanation`.

```
{
  "contract": "explanation-api/1",
  "access": "full" | "history",           // history = Premium lapsed: what was recorded stays readable, nothing new is made
  "readOnly": bool,
  "engineRecord": null | {                 // where the engine's reasons come from
     "origin": "initial" | "block" | "days",
     "recordedAt": "...", "engineVersion": "...",
     "complete": bool,                     // false: trace cut, observer fault, or a later engine decision touched the session
     "decisionId": null | guid },
  "explanation": {                         // decision-explanation/1
     "exerciseId", "author": "engine" | "user" | null, "engineReasonApplies": bool,
     "basis": "Demonstrated" | "Partial" | "NotRecorded" | "NotApplicable",
     "sections": [ { "aspect", "basis", "facts": [ { "code", "values": { ... } } ] } ],
     "chain": [ decisions that touched the slot, newest first ], "endedBy": null | guid } }
```

* **Bases**: Demonstrated (recorded and complete), Partial (recorded but incomplete), NotRecorded (nothing recorded: a plan older than this delivery, an exercise without a stored step, an unreadable row), NotApplicable (the aspect cannot hold: an engine reason for a user's choice). "Unknown" is the Partial or NotRecorded state; it is never turned into a statement.
* **What the screen can show**: the exercise (`exerciseId`, name from the catalogue), the need (`NEED.GAP`, `NEED.MUSCLE_BELOW_RANGE`), the deciding criterion (`DECISION.CRITERION`, only when the engine observed it), the options considered (`DECISION.CONSIDERED`, `ALTERNATIVE.LOST` with the exercise ids that lost and the rule), the constraints that removed options (`CONSTRAINT.REMOVED`, by rule), continuity with the previous block (`CONTINUITY.ROTATION`), the position in the pool (`PRIORITY.POOL_POSITION`, a position, never a value), the volume change of a decision (`VOLUME.*`, `PARTICIPATION.*`) and who decided (`AUTHOR.*`).
* **Never present**: sentences, translations, scores, percentages or any figure the engine did not compute. Wording belongs to the apps' string resources keyed by fact code; an app that does not know a code shows nothing for it. Fields are only ever added.
* **Security**: the session is looked up inside the caller's own active plan; another user's session, an unknown session and a session of a plan that is not active are indistinguishable (same 404). Manual plan: 400 `not_allowed`. The route returns codes and numbers only: no internal ids of other users, no configuration, no seeds.

### 5. Alternative suitability (Phase 5)

Reviewed; no change to the classification or the catalogue. Contract for the app (field `suitability` of each alternative, optional): `category` ∈ {`matches`, `close`, `partial`, `different`}; `dimensions[]` each with `dimension` and `state`; the dimensions the catalogue cannot compare (`hypertrophyEquivalence`, `progressionBeyondLoad`, `knownLimitations`) are always `notCompared`. No global score, no "equivalent". The app shows the category as a label, lists what is kept and lost from the dimensions, and shows nothing for a dimension state it does not know.

### 6. Tests

* Pure: `EngineFactsStoreTests` (round trip, closed reader, absent/unreadable, pairing of rows to saved sessions, nothing claimed when the pairing fails), `ComposedObserverTests` (real generator, real objective rule, identical plans, fault isolation).
* Persistence and API, SQLite everywhere and PostgreSQL in the pipeline (`EngineFactsPersistenceTests`): new plan stores rows and reads them back; an exercise without a row reads "not recorded"; a swap never passes the original's reasons on, also when the user goes back; the next block stores its own rows and leaves the first block's byte-identical; a days change stores rows tied to its decision and keeps the rows of what it did not regenerate; a lapsed Premium reads what was recorded; an unreadable row is never an explanation; append-only and link enforcement; cascade removal; atomic save; user isolation and identical 404.
* Migration on PostgreSQL (`PostgresMigrationTests`): additive table, existing rows untouched, UPDATE and TRUNCATE refused, unique and foreign keys enforced, cascade, down and up again.
* **Local limitation:** PostgreSQL is not available on the development machine; the PostgreSQL variants and the migration test run only in the pipeline.

### 7. Limitations

* Plans generated before this delivery have no stored reasons (they are never reconstructed).
* A session-time change keeps the old row and reports it as partial; a later delivery could record a new generation for it.
* The recorded reason of a position repeats across the weeks that hold the same exercise there.
* Account deletion (the user's and the administrator's) removes the rows explicitly before the adaptations and sessions they link to, and the foreign keys would remove them anyway.
* The rows are part of the account data export (`engineFacts`: plan, session, exercise, origin, date, engine version and the stored facts), as the account-coverage guard requires for every table about a person.
* No Android screen exists; the route is not consumed.
* The production behaviour is inert until this chain is merged and deployed by the owner.

### 8. Decisions

* D-151 (closed here): reasons are stored in an additive append-only table linked to the session and, when there is one, to the decision; composed observer; connected for new plans, next blocks and days changes.
* Open for the owner: where the screen lives and how much detail it shows; the final wording of the four suitability labels; the audience, window and tier of performed volume.

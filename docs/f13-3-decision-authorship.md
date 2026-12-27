# F13.3 — Who decided what: authorship, substitutions and supersedes

Status: implemented and tested; written when a user swaps or adds an exercise. It changes no generated plan, no coefficient, no volume target and no priority. Nothing is activated. The design behind it is in the F13 design document (pull request 447); this document is the part that is now code.

## Level A — What it means for people

When TRAZO builds a plan, the training engine chooses the exercises. Afterwards the user may change them: swap one exercise for another, or add one. From now on each of those changes is written down at the moment it happens, with:

* **Who decided**: the engine, the user or an administrator.
* **What was replaced**: the original exercise and the new one.
* **How far it reached**: only that session, or that session and the pending ones of the block; and whether it reached all of them or only some.
* **What it replaced in each session**: the engine's own choice, or an earlier decision (for example a second swap on top of a first one).
* **When it happened and which block it belongs to.**
* **What the alternatives search said about the pair** at that moment (same, similar or different, which muscles or functions are lost, whether it takes less load), kept exactly as it was said.
* **Why**, when the reason is known. Today the only recorded reason is "the user chose it"; nothing about the choice is judged.

Three rules follow, and the tests check each of them:

1. **The original decision is never changed.** A later swap is a new entry that points back at the one it replaces. The old entry stays exactly as it was written.
2. **After the user decides, the engine's reasons for the original exercise stop applying.** The new exercise does not inherit them. It is shown as the user's decision, with only what is demonstrated: what it replaced, how far, and what the search said about the pair.
3. **Volume is read from the exercise really prescribed.** After a swap, the weekly volume change is computed from the stored "before" and "after" prescriptions, with the direct work and the secondary credit of each exercise, and it names the author of the change. A swap by the user is never described as an adaptation by the system.

Entries made before this existed have no author. They are shown as "not recorded"; nobody guesses.

Equivalence, similarity and difference stay three different things. The record keeps the search's own word (similar stays similar); it never upgrades it.

## Level B — Technical contract

### Where it is stored

No schema change and no migration. `PlanAdaptation.ChangesJson` already holds the exact prescription of every touched session before and after. The decision is an optional root object `decision` of that same JSON (`decision-authorship/1`). The row keeps its layout version (`SchemaVersion` 2): readers that predate the object ignore it. A rolling deployment is therefore safe, and reverting needs no data change.

`PlanAdaptation.Source` (`engine`, `user`, `admin`) is kept as it was; the decision repeats the author because the decision is the thing explanations read.

### The record

`DecisionRecord` (`src/Trazo.Application/Planning/DecisionAuthorship.cs`):

| Field | Meaning |
|---|---|
| `author` | `engine`, `user`, `admin` |
| `kind` | `swap`, `addition`, `edit` (only the first two are written today) |
| `scope` | `session`, `block` or absent |
| `status` | `applied`, `partiallyApplied`, `notApplied` (as at the time it was made) |
| `reason` | code, today only `userChoice` |
| `originalExerciseId`, `replacementExerciseId` | what it replaced and what it put there |
| `slots` | per session reached: the session id, the basis (`engineSelection`, `adaptation`, `unrecordedChange`, `none`) and, for `adaptation`, the id of the earlier decision it replaces |
| `decidedAt`, `mesocycleId`, `originWorkoutLogId` | context |
| `sessionsRequested`, `sessionsApplied` | how far it reached |
| `comparison` | the alternatives search's statement about the pair, as said then |

### Reading is closed

`DecisionAuthorship.Read` returns one of three states: absent (rows written before), valid, or unreadable. An unknown schema, author, kind, status, scope, reason or basis, an unknown field, or a slot whose basis and id disagree is **unreadable**, never ignored or repaired. An unreadable decision on a plan also stops any exercise of that plan from being claimed as "the engine's own choice".

### Supersedes

`DecisionHistory.Resolve` is called before a swap changes the prescription. For each session reached it finds the newest recorded decision that put the exercise there; if none exists it says `engineSelection` (no swap mark, nothing unreadable) or `unrecordedChange` (the prescription says the exercise replaced another but no record exists). `DecisionHistory.Of` follows the links back and returns the chain, newest first, with `EngineReasonApplies` true only for an exercise nobody changed.

### Where it is written

* `SwapExerciseUnderLockAsync` — the user's swap (session or block), with the comparison from the search.
* `AddExerciseUnderLockAsync` — an exercise the user adds to one session.

Both write the decision in the same save as the prescription it describes. Other operations (limitations, day changes, session-time changes, durable adjustments, engine adaptations) are **not yet recorded** and read as "not recorded". Recording them is additive work for the next delivery; it needs no new design.

### The decision about the extra columns

The F12.20 report proposed a slot id and a "swapped from" id on the performed-set row. They are **not needed now**: the stored session prescription already carries `swappedFromExerciseId`, and the decision chain gives the history. The one remaining ambiguity (the same exercise in two slots of one session) is already flagged by the performed-volume service and needs no column until it matters in practice. No migration was made.

### Tests

`tests/Trazo.UnitTests/Planning/DecisionAuthorshipTests.cs`: round trip; legacy rows absent; fail-closed reading (six fields and an unknown field); write-once; append keeps the decision; successive swaps and a swap back; untouched exercises keep the engine's reason; block-scoped swaps with partial reach; recorded engine facts do not travel to the replacement; volume after a swap from the exercise really prescribed; not-recorded and truncated engine facts; participation without magnitude never an amount; access policy; determinism whatever the order of the rows.

### Not covered

* A durable adjustment re-applied to a later block, a regeneration after a day change and an adaptation swap are not recorded yet.
* The engine's reasons for its own choice (priority, need, tie-break, constraints) need the selection recorder (F13.2). Until it exists they read "not recorded".
* Nothing is exposed through an API yet; the access policy is a tested pure function.

# Load progression and availability

When a load goes up, holds or goes down, and **which number, if any, may be said**.

## Where it lives

| Question | Code |
|---|---|
| Progress, hold, reduce or "not enough information" | `TrainingExerciseProgressionEngine` |
| The same for a user's history, with the loads that exist | `AdaptationPlanner.Advise` / `AdviseRange` |
| Which loads exist | `LoadAvailability` |
| Load of a new block in another range (an estimate, not a progression) | `TrainingLoadEstimator` |

The progression says **which way**. `LoadAvailability` says **to what**. No other code may turn a direction into a weight.

## Which numbers may be shown

1. A load the person logged for that exercise, shown as that: repeating it, or going back to it.
2. A load they wrote or accepted.
3. A load known to be available (`LoadAvailability`).

A computed, estimated or assumed weight is never one of them.

## Availability

`LoadAvailability` holds the exact loads that can be put on **one exercise**, in kilograms and counted the way they are logged (per
hand, total, stack mark). It answers only about a current load that is one of them (`Covers`): anything else means another machine,
another gym, another convention or other units, and nothing is taken from it.

**Nothing feeds it yet.** TRAZO stores the kinds of equipment a person has, not their plates, dumbbells, stacks or gym, and has no
pounds. So it is `Unknown` for every user, and in production no next weight is computed. A source (something the user declares, per
exercise) is a product decision still to be taken.

Nothing is read from the history (two loads in a row do not give a third) nor from the kind of equipment.

## Without a known load

| What the progression says | What is given |
|---|---|
| Go up | `loadGuidance: next_available`; the load last used as a reference. A jump that is too big is left to repetitions |
| Less help (assisted) | `next_available`: the next level down |
| Added weight for the first time | "Start with the smallest you have" |
| Too heavy (two failed sessions, or a lower estimate) | `loadGuidance: lower_available`; no number, and apps that read the field do not put the heavy load in the fields |
| Very easy (calibration) | No jump: it is confirmed like any other session |
| New block, estimate at or above what was lifted | The load already lifted |
| New block, estimate under it | No target |

With a known next load the engine's rules apply to it unchanged: within 5 % it is proposed; above it, repetitions first, and an explicit
ceiling on the exercise holds.

## What the load shown with a session does (`lastPerformance`)

- The progression's own answer for that repetition range: confirmations, sets and reserve as below.
- The estimate from several sessions may only say "lighter".
- After pain nothing harder is proposed; with assistance, never less help than is known to be fine.
- A target written earlier that the advice has left behind is not shown (the stored one is kept).
- A manual plan is never changed. Without a number there is no recommendation to accept; Premium sees the direction.

`loadGuidance` is an optional field: an older app ignores it and keeps the load last used.

## How many sets count

| Prescribed | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|
| Needed | 1 | **2** | 2 | 3 | 4 |

One set may be missing, but one set alone is never enough when two or more were prescribed. The missing set is only excused when it was
written down with an outside reason (`time`, `equipment`, `motivation`) or done at another load. A session that does not count earns
neither load nor repetitions. This is a product decision, not evidence.

## Limits

- No declared loads yet, so no numeric increase anywhere.
- Plans written before engine 0.34.0 keep the targets stored in them.
- An app without `loadGuidance` puts the last load in the fields even when a lighter one is called for.
- A heavier load the person logged themselves can be carried as the next one.
- Loads are in kilograms.

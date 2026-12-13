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

`LoadAvailability` holds what is known about the loads of **one exercise**, in kilograms and counted the way they are logged (per hand,
total, stack mark). It answers only about a current load it knows something about (`Covers`).

The only thing that feeds it is **what the person answers when asked for the next weight they have** (decision D-P14, option C). TRAZO
knows no plates, dumbbells, stacks or gyms, and has no pounds. Nothing is read from the history (two loads in a row do not give a third)
nor from the kind of equipment.

### One answer is one pair, not an inventory

An answer is `exercise, load asked from, direction (heavier | lighter), next weight or "I do not know"`. It says what comes next after
that load in that direction and nothing else: it is not read the other way round, not carried to another load and not shared with
another exercise (dumbbells, barbell, cable and machine variants are different exercises). Knowing only the next heavier one, a load that was too heavy gets the direction: no lighter weight is worked out from that step, in the number or in the text.

It stops counting (`LoadAnswers.Current`) when:

| Cause | Why |
|---|---|
| It is older than 42 days (`StaleHistory.Days`) | The same age at which history stops being a reference |
| A workout of the exercise in the same work (same repetition range), from the one it came with on, has a working load that is neither the load asked from nor the answer | Another machine, another gym, or the situation moved on |
| A workout of the exercise in other work (another range, or a deload) has a working load between those two | The answer was then not the next weight |
| The workout it came with is undone | It is stored with it |
| A later answer about the same exercise, load and direction | The later one wins |

An exercise that comes twice a week (a heavy day and a volume day) has a load of its own on each, so the loads of one say nothing
about the answer given on the other. The work a workout asked for is read from its session; if it cannot be read, it is taken as the same.

TRAZO cannot tell two gyms apart. Somebody who changes gym and keeps lifting one of the two weights of the pair will not be asked
again until the answer expires; they can always log what they really lifted, which drops it.

### When it is asked

`lastPerformance.loadQuestion` is present only when the view gives a direction without a number (`loadGuidance`), the working load of
the last workout is also its heaviest (otherwise it is not clear which load the question is about) and there is no answer that still
counts. It follows the guidance, so it is Premium and is never asked while pain, a pause, a deload or poor recovery hold the load.
There is no question for the first added weight of a bodyweight exercise, nor before anything was logged.

### Contract

`GET` session views, in `lastPerformance`:

```json
"loadQuestion": { "fromKg": 60, "direction": "heavier", "recommendableKg": 63, "plausibleKg": 90 }
```

`recommendableKg` (null going down) is the heaviest answer that can be proposed at once: the 5 % ceiling. `plausibleKg` is the
furthest answer taken at all (half as much again or 10 kg, whichever is more, the proportion of `LoadJump`): beyond it the value is as
likely pounds or a typing mistake.

`POST .../sessions/{id}/log`, optional, at most 30:

```json
"loadAnswers": [ { "exerciseId": "bench-press", "fromKg": 60, "direction": "heavier", "nextKg": 62.5 } ]
```

No `nextKg` means "I do not know". An answer that is not usable (wrong direction, implausible, more than two decimals, an exercise the
session does not have) is dropped; **it never refuses the workout**. Answers are kept in `workout_logs.LoadAnswersJson` (nullable,
migration `WorkoutLoadAnswers`; reverting it drops only the answers) and are part of the account export.

### What an answer does

It only tells the progression which weight exists. Whether to move is still the progression's decision.

| Case | Effect |
|---|---|
| Next weight within 5 % and an increase earned | Proposed (generated plan); offered as a recommendation to accept (manual plan) |
| Above 5 % | Proposed only once the repetitions done already support it (Epley, the engine's rule for any known load); otherwise more repetitions first. Not asked again |
| Lighter, and a reduction called for | Proposed (`suggestionBasis: "decrease"`) |
| "I do not know" | The direction without a number; not asked again while the answer counts |

## Without a known load

| What the progression says | What is given |
|---|---|
| Go up | `loadGuidance: next_available`; the load last used as a reference. A jump that is too big is left to repetitions |
| Less help (assisted) | `next_available`: the next level down |
| Added weight for the first time | "Start with the smallest you have" |
| Too heavy (two failed sessions, or a lower estimate) | `loadGuidance: lower_available`; no number, and apps that read the field do not put the heavy load in the fields |
| Very easy (calibration) | No jump: without a known weight it is confirmed like any other session |
| New block, estimate at or above what was lifted | The load already lifted |
| New block, estimate under it | No target |

With a known next load the engine's rules apply to it unchanged: within 5 % it is proposed; above it, only when the repetitions of
the confirming sessions already support it (at least the top of the range), and an explicit ceiling on the exercise holds.

### Calibration: the one step above 5 %

When **one** session has every set at the top of the range with two or more repetitions in reserve beyond the target (all written
down), the load is far below the person's and the confirmations are not waited for. The answered weight is proposed if it is at most
**10 %** above (and at most what the estimate for the bottom of the range allows). It never names any other weight. One failed session
after such a jump takes it back to the load before.

This applies where the progression writes or offers a change (the target of the next session of a generated plan, the recommendation
of a manual one). The card of a session and the question itself (`recommendableKg`) keep the flat 5 % ceiling, which is stricter than
the two rules above: the app may say "keep the load and add repetitions" on the day of the answer and the next session may carry the
answered weight, with the reason written beside it. Both ceilings are product values, not evidence.

### Assisted exercises

The number is the help given by the machine: less of it is harder. The only level ever named is the one the person answered as the
next one with less help. **There is no ceiling on the size of that step** (only the implausibility limit of the answer), because
how much harder it is depends on the body weight, which the progression does not read; a percentage of the help would not measure it.
This is open (INC-091). After two failed sessions the progression asks for a review and never adds help by itself.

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

- A number appears only after somebody answers; until then there is no numeric increase or reduction.
- Gyms are not told apart (see above).
- A new block does not use the answers: it writes loads already lifted, and the advice applies from the sessions on.
- Added weight for the first time is never asked.
- Plans written before engine 0.34.0 keep the targets stored in them.
- An app without `loadGuidance` puts the last load in the fields even when a lighter one is called for.
- An app without `loadQuestion` never asks and keeps the direction.
- A heavier load the person logged themselves can be carried as the next one.
- Loads are in kilograms.

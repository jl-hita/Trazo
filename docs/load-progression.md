# Load progression

When a load goes up, holds or goes down, and what is still not solved about **how much**.

## Where it lives

| Question | Code |
|---|---|
| Progress, hold, reduce or "not enough information" | `TrainingExerciseProgressionEngine` |
| The same, for one repetition range of a user's history | `AdaptationPlanner.Advise` / `AdviseRange` |
| Load of a new block in another range (an estimate, not a progression) | `TrainingLoadEstimator` |

## How many sets count

A session counts towards progressing only with enough of its prescribed sets done at the working load (that of most completed sets):

| Prescribed | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|
| Needed | 1 | **2** | 2 | 3 | 4 |

One set may be missing, but **one set alone is never enough when two or more were prescribed**. The missing set is only excused when it
was written down with an outside reason (`time`, `equipment`, `motivation`) or done at another load; with any other reason, without one,
or not written at all, the session does not count. A session that does not count earns neither load nor repetitions, and the two
confirmations start again after it. The reserve, the top of the range, pain, a progression pause and poor recovery apply on top of this.

This is a product decision, not evidence: no source fixes how many sets confirm that a load has been outgrown. Asking for every set was
the alternative; it would let one set lost for time block a progression that the other sets support.

## What the load shown with a session does (`lastPerformance`)

- **`increase`** only when the progression engine says the load goes up for that repetition range: the latest sessions at the top of the
  range with their sets done (see the table above) and the reserve at or above the target. How much is the same step and the same 5 %
  ceiling this screen already had.
- **`estimate`** may only **lower** the load shown. One good set never earns a heavier one.
- **After pain** nothing harder is proposed. With assistance the number is the help, so it is never less help than is known to be fine,
  neither in the proposal nor in a target written for the session.

## Increments: not solved

TRAZO does not know which plates, dumbbells or stack a person has. The engine assumes a general step of **1 kg under 20 kg and 2.5 kg from
there on** (`TrainingLoadEstimator.IncrementFor`), which may not exist on their equipment. It is a product default, not evidence, and it is
used by the progression and calibration, the load shown with a session, reductions, the first added weight and the assistance step (2.5 kg),
the rounding of estimates and of a new block's loads, and the hint of the Android app during a session.

No step is read from the loads in the history: mixing two sets of equipment can produce a step that does not exist. A design that gives a
figure only when it is known to be available is a future proposal and is **not implemented**.

## Limits

- The load estimate for a new block in another range starts from one set and is capped at 10 % up.
- Loads are in kilograms.

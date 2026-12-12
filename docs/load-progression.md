# Load progression and increments

One rule decides when a load goes up, by how much, when it holds and when it goes down. This page says what the rule is, where it lives and
which parts of it are evidence and which are choices of the product.

## Where it lives

| Question | Code |
|---|---|
| Progress, hold, reduce or "not enough information" | `TrainingExerciseProgressionEngine` |
| The same, for one repetition range of a user's history | `AdaptationPlanner.Advise` / `AdviseRange` |
| How large a step is on this equipment | `TrainingLoadStep` |
| Load of a new block in another range (an estimate, not a progression) | `TrainingLoadEstimator` |

Who asks: the automatic adaptations of generated plans, the recommendations of manual plans (written only when accepted), the load shown
with a session (`lastPerformance`) and the loads carried into a new block. None of them has a progression rule of its own.

## What the rule does

| Situation | Result |
|---|---|
| Fewer than two comparable times at the top of the range (three without the reserve written) | add repetitions or confirm the top |
| Top of the range confirmed, every planned set (one may be missing), reserve at or above target | increase |
| Every set clearly easier than asked (two or more repetitions in reserve above the target) | calibration: up to 10 % |
| The increase is larger than 5 % (or the ceiling of the exercise) | only if the repetitions done support it; an explicit ceiling holds |
| Below the minimum repetitions or below the target reserve | hold |
| Two failed times at the same load | reduce (suggestion) |
| Deload, pain, strong discomfort, pause, poor recovery, session not finished | hold; protections are read before anything else |
| No usable history | no load is proposed |

`lastPerformance.suggestionBasis: "increase"` takes from this rule whether the load goes up. The load shown is at most what fits within 5 %
of the heaviest load last used: a larger change (calibration, or a step the repetitions support) is only given by the progression itself,
which writes it as the target. With no step that fits, the last load is repeated. `"estimate"` may only **lower** the load shown; one good
set never earns a heavier one.

## Increments

Three things are kept apart: the steps that exist on the user's equipment (only known through what they have lifted), the step the engine
works with, and the load the user can put on. The catalog names the kind of equipment, not the plates or stack someone has.

1. **Read from the history** of that exercise: at least 3 different loads, all a whole number of the smallest difference apart, between
   0.5 and 5 kg.
2. **Larger than 2.5 kg only on equipment with fixed jumps** (dumbbells, kettlebells, cables, machines, leg press). On a bar, large jumps in
   the history mean they were chosen, not that small plates are missing.
3. **Otherwise the general default:** 1 kg under 20 kg, 2.5 kg from there on.

| Equipment | Step used with enough history | Without it |
|---|---|---|
| Barbell, trap bar, EZ bar, Smith, unknown, custom exercise | what was used, up to 2.5 kg | 1 / 2.5 kg |
| Dumbbell, kettlebell | what was used, up to 5 kg | 1 / 2.5 kg |
| Cable, stack and plate machines, leg press | what was used, up to 5 kg | 1 / 2.5 kg |
| Bodyweight, assisted | not read from the history | 2.5 kg of added weight or help |

A larger step never makes a load go up sooner: beyond 5 % the repetitions have to support it first.

`ExerciseView.loadStepKg` carries the observed step (null without one) so the app's hint during a session uses the same figure. An older app
ignores it and an app talking to an older server falls back to the default.

## Evidence and product decisions

- **Consensus:** the ACSM progression position stand (2009, doi 10.1249/MSS.0b013e3181915670) suggests raising a load by 2–10 % once it can be
  done for one or two repetitions more than the target.
- **Evidence:** progressing by repetitions or by load gave similar strength and hypertrophy results over 8 weeks in trained people
  (Plotkin et al. 2022, PeerJ 10:e14142), so waiting and adding repetitions while a jump is too large is a reasonable option. It was a study
  with lower body exercises and sets to failure; it does not validate any figure below.
- **Product decisions, not science:** two or three confirmations, the 5 % and 10 % ceilings, the defaults of 1 and 2.5 kg, reading the step
  from the history and its limits (3 loads, 0.5–5 kg), and the Epley relationship used for estimates (an approximation).
- **Physical limits:** the loads that exist on a given dumbbell rack or stack. TRAZO does not know them unless they appear in the history.

The same rule serves strength, hypertrophy and general fitness: what differs between them is the repetition range and target reserve of each
prescription, which the rule reads.

## Limitations

- There is no per-user or per-gym list of plates, dumbbells or stacks, and no table of default steps by equipment (not approved).
- Loads are in kilograms. A rack in pounds written as kilos gives a step near 4.5 kg, read only if the differences are regular.
- A stack with jumps over 5 kg is not read and keeps the default.
- The load estimate for a new block in another range starts from one set and is capped at 10 % up.
- The catalog does not mark loads per arm; a dumbbell load is whatever the user writes, read consistently per exercise.

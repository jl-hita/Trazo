# Extrapolating a result from one exercise or apparatus to another: a proposed vocabulary

Status: **proposal of the researcher (2026-12-25, third round), pending the owner's decision.** No rule, threshold or eligibility criterion of F12.3 was changed, and no category was added to the registry schema.

## The problem

The registry has two link natures for a longitudinal result: `Direct` (the source trained the exercise of the relation) and `Indirect` (it did not). That is too coarse for cases like these:

* the seated calf raise on a **machine** was trained (Kinoshita 2023) and the seated calf raise with a **dumbbell** was not;
* the bench press was trained (Lanza 2024) and the dumbbell press, the incline press and the Smith press were not;
* the stiff-leg deadlift was trained (Kassiano 2024, Morin 2025) and the Romanian deadlift was not.

A reviewer reading "Indirect" cannot tell a near neighbour (same joint configuration, another implement) from a far one (another pattern).

## What the three levels mean

| Level | Question | How it is established |
|---|---|---|
| Functional equivalence | Does the exercise ask the same joint action of the same muscles? | Anatomy and mechanics: joint positions, line of load, muscle length at the loaded range |
| Mechanical similarity | Is the external moment, the range, the resistance profile and the stability demand comparable? | Biomechanics, EMG of both exercises in the same study when it exists |
| Equivalence of growth | Does the exercise produce the same growth per set? | **Only a study that measures both** (or the same exercise on both implements) |

The first two are reasoning and measurement of the **stimulus**; the third is the measurement of the **response**. A result can be carried across the first two levels as a hypothesis; it becomes a finding about the new exercise only with the third.

## Proposed categories of an `Indirect` link

| Category | Definition | Example | What may it do |
|---|---|---|---|
| 1. Same exercise, same implement | The source trained exactly this exercise | Seated machine calf raise (Kinoshita) | Direct (unchanged) |
| 2. Same pattern, another variant | Same pattern and muscles; another grip, angle, tempo or technique | Paused bench press from the bench press | Indirect; a value follows only if the plausible range is narrow |
| 3. Same joint configuration, another implement | Same joint positions and load line; the implement, the support or the stability demand differ | Dumbbell on the knees from the seated machine | Indirect; **never moves a value**; flagged as extrapolation of the stimulus, not of the response |
| 4. Same muscle, another mechanical function | The muscle is trained but the lengthened position, the range or the resistance profile differ | Stiff-leg to Romanian deadlift; cable to dumbbell fly | Indirect; contributes to confidence only |
| 5. Indirect between exercises | The result is borrowed from a different exercise of the same muscle | Lat pulldown for the biceps in a pull-up | Indirect; context only |

Two points keep it honest: category 3 and below are **hypotheses about the new exercise**, and the same result may not be used twice (the stiff-leg deadlift trial of Morin counts once, whatever number of papers report it).

## Problems it would solve

* A near neighbour is told apart from a far one when a reviewer weighs foundation; the second round of this research needed a one-off flag (`extrapolation-held`) for exactly this.
* The 19 links of Lanza 2024 to variants of the bench press (regraded from `Direct` to `Indirect` in registry version 6) would be labelled category 2 (same pattern) or 3 (another implement) instead of an undifferentiated `Indirect`.

## Errors it could introduce

* A category read as a quantity ("category 3 = 0.9 of the original"): there is no such measurement; the category is a label, never a coefficient.
* A new mechanism for moving values around a rule that requires evidence of the relation: categories must not make an extrapolation eligible.
* One more field to maintain on 82 links.

## Compatibility with the current registry and a minimum migration

* The registry already has `nature` (`Direct`, `Indirect`, `NotEvaluated`) and free text in `design`. A category can be added as an optional field `extrapolation` (values 2 to 5) on `Indirect` links only; the validator would reject it on a `Direct` link. No inference, class, foundation or rule changes.
* Migration: of the 82 `Indirect` links of registry version 6 (47 of longitudinal hypertrophy, 27 of biomechanics, 8 of EMG), the 19 of Lanza 2024 are categories 2 or 3, the 4 of REF-0012 and REF-0043 for the Romanian deadlifts are category 4 and the one of Kinoshita for the dumbbell calf raise is category 3; the others keep the free text until a reviewer assigns them. A test would check that the field appears only on `Indirect` links and that every value is in 2 to 5.
* The `extrapolation-held` flag of the second round and the `Traceable` condition that reads it (kept in the test helper so that edition 3 stays reproducible) could be retired once the owner approves the vocabulary: with the foundation of the two seated calf raise relations at `Weak`, the flag changes no value in edition 4.

## Recommendation

Adopt the vocabulary as **documentation** first (in the registry README and in the relation sheets) and add the optional field only if the owner wants the registry to carry it. It does not change any value.

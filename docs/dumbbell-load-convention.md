# Dumbbell load convention

This is the official convention for the weight of an exercise done with dumbbells. It replaces the open question of `docs/dumbbell-load-semantics.md`
(audit) and takes effect on **2026-12-29**. It relates to the roadmap item X-2 of `docs/priority-roadmap.md` (PR #466) without changing it.

## The rule (users)

1. Two independent dumbbells (one in each hand): the weight of a set is the weight of **one** dumbbell. Two 20 kg dumbbells are logged as **20 kg**.
2. A single dumbbell, held with one or two hands (goblet-style, overhead extension, pullover, a dumbbell between the feet): the weight of **that** dumbbell.
3. One-sided exercises: the weight of the dumbbell actually used, never multiplied by two.
4. What you logged before the convention stays exactly as it was. It is not converted, recalculated or reinterpreted.
5. Total load (tonnage) is a separate, derived figure: weight of one dumbbell x repetitions x dumbbells that carry the set. It is computed only for sets logged from the
   rollout date on and only for classified dumbbell exercises.

In the app, an exercise with dumbbells shows a small "i" next to the weight that says which of the two cases applies.

## The data (developers)

* `exercise_catalog."DumbbellCount"` (nullable integer): `2` = two independent dumbbells, `1` = a single dumbbell, `null` = not a dumbbell exercise **or not classified**
  (never assumed). Seed field `dumbbellCount`; API field `dumbbellCount` on the catalog (detail, compact), admin, plan exercise and load recommendation views, and on
  `ExerciseProgressView`. It is **not** deduced from `isUnilateral` and it takes no part in selection, fingerprints, coefficients or priorities.
* Validator: a seed exercise requiring `dumbbell` must carry 1 or 2 (test `DumbbellConventionTests`); any other exercise must not. The admin editor accepts 1 or 2 only for an exercise
  that requires dumbbells, and keeps the stored value when it does not send one. A custom exercise with dumbbells and no value stays unclassified (no hint, no total).
* Every load-dependent calculation keeps using the number as logged, which is now the weight of one dumbbell: `LoadAvailability` (the increments of the loads the user owns are
  the single-dumbbell weights, as users already counted them), `LoadEstimation`, the Epley one-repetition-maximum estimate (the maximum of one dumbbell), progression, load
  recommendations and the history. None of them multiplies or converts.
* `ExercisePointView.VolumeKg` is unchanged for every exercise and date (logged weight x repetitions). The new `TotalLoadKg` is
  `DumbbellConvention.TotalLoadKg(weight, repetitions, dumbbells)` summed over the sets, null before `DumbbellConvention.EffectiveFrom` and for unclassified exercises.
  What a logged repetition is: a set of any exercise stores ONE weight and ONE repetition count (`ProgressSetRow`: weight, repetitions, set number); it never stores a side.
  For a two-handed or two-dumbbell exercise every repetition lifts the whole load, so `weight x repetitions x dumbbells` is the external load moved (two 20 kg dumbbells, 10 repetitions: 400 kg).
  For an exercise done one side at a time (`isUnilateral`: single-arm row, single-leg calf raise, lunges, split squat) the engine treats a set as done on both sides (its time doubles), but the log does not say
  whether the repetitions are per side or the total of an alternating walk, nor whether the second side matched the first. Doubling would invent the second side and not doubling would drop it, so
  **`totalLoadKg` is null for every one-sided exercise** and only `volumeKg` (as logged) exists for it. Number of dumbbells is not number of limbs: a lunge with two dumbbells and a row with one both go through the same missing fact.
  What is missing is a repetition basis per set (per side / total) that the app would ask for; until the product defines it and the app records it, no total is computed. This is the minimal solution; it is not built.
  `totalLoadKg` is not hypertrophy volume: stimulus and weekly volume count sets (weighted by muscle contribution), never kilograms, and only the progress view reads this field (a test enforces it).

## Classification (reviewed one by one from each exercise's own instructions)

Two dumbbells (weight = each one): arnold-press, bulgarian-split-squat, chest-supported-db-row, db-bench-press, db-fly, db-squat, dumbbell-bent-over-row, dumbbell-curl,
dumbbell-farmers-walk, dumbbell-front-raise, dumbbell-reverse-fly, dumbbell-romanian-deadlift, dumbbell-shoulder-press, dumbbell-shrug, hammer-curl, incline-bench-y-raise,
incline-db-curl, incline-db-press, lateral-raise, reverse-lunge, seated-dumbbell-calf-raise, seated-dumbbell-lateral-raise, walking-lunge.

One dumbbell: dumbbell-single-leg-calf-raise, overhead-tricep-extension, single-arm-db-row, weighted-dip, weighted-pull-up, dumbbell-pullover (inactive until D-35),
seated-dumbbell-overhead-tricep-extension (held inactive until D-35).

No seed exercise is left unclassified. Bulgarian split squat, reverse lunge and walking lunge are one-sided and use two dumbbells (2); single-arm row and single-leg calf raise
are one-sided with one (1); this is why the field is separate from `isUnilateral`.

## Compatibility and rollout

The column is additive and nullable, so the previous backend keeps working with it. An older Android app ignores the new fields and keeps logging a number. An older server sends
no `dumbbellCount`, so the new app shows no hint. Old history is never rewritten; the first day of the convention is `2026-12-29` (UTC).

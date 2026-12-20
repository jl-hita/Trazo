# Selection observation (stage F5): watching how the generator chooses

Status: implemented, passive and optional. It changes nothing the generator decides, adds no rule, no priority, no coefficient, no table
and no migration, and nothing outside the tests calls it yet. Code: `Trazo.Training/Engine/TrainingSelectionObservation.cs` and the
`watch` calls marked in `TrainingProgramGenerator*.cs` and `TrainingExerciseAlternativeFinder.cs`. Tests:
`Trazo.UnitTests/Training/SelectionObservationTests.cs`.

## How to ask for it

```csharp
var recorder = new MyObserver();                       // implements ISelectionObserver
var result = TrainingProgramGenerator.Generate(request, catalog, recorder);
var swap   = TrainingExerciseAlternativeFinder.Find(id, [], catalog, excluded, goal, level, equipment, observer: recorder);
```

`observer` is the last, optional parameter of both calls and is `null` by default: without it no event is built and no observer is called, and
the decisions are the ones that existed before. (Not literally free: the code that can build events is kept as closures, which a measurement put at
about 1.9 KiB of extra allocation per generation request without an observer.) An observer must not throw; if it does anyway, the generator ignores it. Events are immutable
records holding ids, enums, numbers and fresh arrays: they carry nothing the generator will read again.

## What is observed, and where

One generation can build the plan up to four times (the hamstring-hinge decision in `Generate`). Every event carries the number of its
build; `BuildStarted` / `BuildFinished` bracket each one and `ResultReturned` names the build whose plan was returned.

| Event | Point of the generator | What it says |
|---|---|---|
| `PatternPoolObserved` | `Fitting(pattern)`, once per pattern and build | Every catalog exercise of the pattern: the first hard filter that rules it out (`NotReviewed`, `ExperienceTooHigh`, `MissingEquipment`, `Excluded`, or `GoalMismatch` when others are marked for the goal), or its score, tie-break key and rank. `GoalFallback` is true when nothing was marked for the goal and every usable exercise was kept. |
| `PatternNarrowed` | `Compatible(pattern)` (hinge rules) | The exercises a hinge rule removed and its name. |
| `SlotNarrowed` | each narrowing step of a main slot | The candidates, in the generator's order, after `Initial`, `CoreDirectOnly`, `SubstitutedByHorizontalPull`, `SubstitutedBySibling`, `NotYetInSession`, `HighLoadAptitudeOnly`, `MostSpecificToDeclaredLift`, `PairableForSupersets`, `PreferDirectHamstringHinge` and `OrderedOrRotated` (the rotated pool, which carries continuity and novelty through the previous block and the rotation index). |
| `SlotChosen` | the choice of a main slot | The exercise, which branch took it (`LeadsSession`, `DeclaredLiftSecondExposure`, `LeastUsedThisWeekWithinWindow`) and the candidates it chose among. |
| `SlotSkipped` | each `continue` / failure of a main slot | The generator's own reason (`NoCandidateFailure`, `OnlyCandidatesAlreadyInSession`, `NoMaterialToPull`, ...). |
| `AccessoryRanked` / `AccessoryChosen` | `AddOptionalAccessoryExercises` | The ranked candidates of a slot after all its rules and reorderings, with the deficit score of each, and the one that fitted the session (or none). |
| `ShortfallRanked` | `FillShortfalls` | The ranked candidates for a muscle still under its range and the one added, if any. |
| `AlternativesRanked` | `TrainingExerciseAlternativeFinder.Find` | The eligible exercises, the final ranking and the rotation pool of a replacement. |

Ties: the tie-break key the generator uses (`TrainingExerciseSelection.TieBreak(seed, id)`) is recorded for every ranked exercise of a pool,
and a test checks that equal scores are ordered by it.

## What cannot be observed reliably (not reported on purpose)

- **A decisive criterion.** The generator orders accessories with about fifteen chained keys and main slots by successive narrowing; it
  does not record which key decided. The events give the order and the intermediate lists, not a verdict. Naming the deciding rule is the
  work of the candidate decider (next stage), not something this stage invents.
- **Discard reasons for accessory and shortfall candidates, and in the alternative finder.** Their filters are single boolean
  conjunctions; only the survivors are reported. Reporting reasons would require restructuring those filters, which this stage does not do.
- **Tolerance, novelty, continuity.** They do not exist as rules inside the generator: tolerance reaches it as exclusions
  (`Excluded` discards), continuity and novelty as the previous block's exercises and the rotation index (visible in `OrderedOrRotated`).
- **Anything after selection** (set allocation, balancing, hamstring floor, ordering of the session): only the final list of exercises is
  reported (`BuildFinished`), so a difference between the chosen and the final exercises is visible but not explained.
- Time and cost: events are built only when someone observes. Without an observer the only cost measured is about 1.9 KiB of extra allocation per request
  (closures and compiler-generated display classes); no timing benchmark has been run.
- `BuildFinished.ExerciseIds` repeats an exercise once per session of every week of the unit; use distinct values if you need the set.
- `SlotChosen.Considered` is the candidates within the priority window only for the `LeastUsedThisWeekWithinWindow` branch; for `LeadsSession` and
  `DeclaredLiftSecondExposure` it is the whole ordered list, because those branches do not use the window.

## Guarantees and how they are checked

`SelectionObservationTests` (real catalog, 58 requests: goals, levels, material, days, seeds, declared lifts, next block, exclusions,
emphasis, dense sessions, no material to pull, no valid candidate):

- **Parity (non-interference):** the plan and the errors are identical, as canonical JSON, with and without an observer, for every request.
- **Determinism:** two observed runs give the same events in the same order, and the same plan.
- **No side effects:** the request and the catalog are unchanged; an observer that throws, or that empties the lists it receives, changes
  nothing; the seed and the catalog order are untouched.
- **Coverage:** the events include material restrictions, level and exclusion discards, goal fallback, every narrowing step above,
  substitutions, tie-breaks, the failure with no candidate, accessory slots, shortfalls and the second build of the hinge decision.
- **What these tests do not prove:** parity shows that observing does not change the plan; it does not show that the *content* of an event
  (scores, discard reasons, `Considered`) is what the generator really saw. `SelectionObservationFidelityTests` (F5.2, delivery 1) checks part of it against independent oracles on a hand-built squat pool: the score a pool
  entry reports, the discard reason (`MissingEquipment` / `Excluded`) and the list a slot chose among (the 20-point priority window, with its edge).
  Each of those tests fails when the corresponding event content is altered (see the mutation evidence in the delivery's pull request).
  Coverage of the generator's decisions is also partial, as listed above.
- The existing generator, golden and engine-configuration tests pass without regenerating any golden file.

To check parity for a new scenario, generate it twice (with and without an observer) and compare the serialised plans.

## Use in the next stages

A decider for the current rule can read these events and fill `ShadowDecision` (candidates in order, the chosen one, the discards) without
re-implementing the generator; a candidate rule is then compared against it by `ShadowRunner`. Persistence, sampling and any use on real
generations are separate decisions (see `engine-shadow-comparison.md`).

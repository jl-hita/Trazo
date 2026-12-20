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
records holding ids, enums, numbers and read-only copies of lists (since F5.2 delivery 2 every collection of an event is a read-only wrapper the event alone owns): they carry nothing the generator will read again.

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

## F5.2 delivery 2: the event contract, robustness and the rule catalog

Added on top of F5.1 without changing the decisions of the generator, any F5.1 event, the engine version (0.42.0) or any contract of
`RecordedDecisions`, `ShadowRunner` or `EngineConfig`. Code: `TrainingSelectionContract.cs` (identifiers, vocabulary, event types),
`TrainingSelectionRun.cs` (per-run state, deep freezing), `TrainingSelectionFingerprint.cs`, `TrainingSelectionRuleCatalog.cs`.
Tests: `SelectionTraceContractTests.cs`. Design: the F5.2 contract in the audit dossier (not in this repository).

### What a run delivers now

Every observed run is bracketed by two events that did not exist in F5.1: `RunDeclared` first and `RunSummary` last. Between them are the
F5.1 events, unchanged, and (when the caller declared them) `InheritedConstraintDeclared` events right after the header. A run rejected by a gate
carries a `RunRejected` (which gate, how many errors) instead of build events. Every event has `Seq`: 1, 2, 3 ... in delivery order, no gaps,
assigned by the run (a `SelectionEvent` built by hand has `Seq = 0`). Run-level events have `Attempt = 0`.

| Event | Says |
|---|---|
| `RunDeclared` | `Schema` (`selection-trace/2`), `RunId`, engine version, goal, experience, seed, split, training days or sequence length, `EquipmentKey` (sorted, lower-case, `+`-joined), catalog versions, `InputFingerprint`, the engine-configuration stamp the caller gave (as received, never resolved), and whether the caller declared its constraints. |
| `InheritedConstraintDeclared` | Something the caller had already applied (a user exclusion, a limitation exclusion, a priority lowered by tolerance). `AlreadyApplied` is always true: the generator received the result and the trace does not pretend to have decided it. Kind and origin must agree; a contradictory constraint is not declared and is counted in `EventConstructionFaults`. |
| `RunRejected` | Gate G-01 (request) or G-02 (catalog) stopped the run, with the number of errors. Per-error stable codes are not carried yet: that would mean touching the validators. |
| `RunSummary` | Events delivered (itself included), `Truncated`, `ObserverFaults`, `EventConstructionFaults`, `Succeeded`, `ReturnedAttempt`. Always delivered, even past the limit. |

Separate concepts have separate fields: rule identity (`SelectionRule.Id`, the audit ids `U-01` ... `X-05`), stage (`StageId = RuleId`), ordering
(`ORD.*` ids and their keys), discard reason (`SelectionDisposition`), decisive criterion (names equal to the comparison's `DecisiveCriterion`)
and outcome (`GapOutcome`). `ObservationState` keeps *not applicable* (the information does not exist for that decision) apart from
*not recorded* (it exists and the trace does not carry it). `ConstraintsDeclared = false` means the caller said nothing; `true` with no
`InheritedConstraintDeclared` events means it declared there were none.

Gap ids (`SelectionIds`): `a{attempt}/u{unit}/s{session}/main{place}`, `.../acc{place}`, `a{attempt}/short:{muscle}#{n}`, `alt:{exerciseId}`.

The types for the decision events of later deliveries (`GapOpened`, `CandidatesEvaluated`, `OrderingApplied`, `Reordered`, `WindowApplied`,
`RotationApplied`, `WeeklyUseObserved`, `PlacementAttempted`, `AlternativesCut`, `PlanLeadsDeclared`, `AttemptsCompared`, `GapResolved`)
are defined and tested for shape and serialisation, **but nothing emits them yet**. A type existing says nothing about what the trace observes.

### Versioning

`SelectionTraceSchema.Current` (`selection-trace/2`) versions the *format* of the trace. It is neither the engine version (which changes only when
generation changes) nor an engine configuration: it is a diagnostic artefact, never published or activated. F5.1 events are the implicit
`selection-trace/1` layout and keep their exact shape (a test pins every constructor).

### Robustness guarantees (all executed by `SelectionTraceContractTests`)

- **No observer, no cost:** `SelectionRun.Start(null)` is null; nothing is built, hashed or read.
- **Per-run state, nothing shared:** the sequence counter, the event count, the limit and the fault counters live in one object created per `Generate`
  call. There is no static state, clock, random number, identifier generator, logger or file access in the trace files (a test greps them).
- **Observer faults are isolated:** an observer that throws at any position (tested at every position of a run) changes neither the plan nor the other
  events; the failure is counted in `RunSummary.ObserverFaults`. A `Context` that throws is ignored and counted. `Context` is read once per run.
- **Event construction faults are isolated:** an event whose construction throws is skipped and counted in `EventConstructionFaults`.
- **Deep immutability:** before delivery every collection of an event, recursively, is replaced by a read-only copy the event owns. An observer
  that downcasts to an array or a `List` finds a read-only wrapper (writing throws); changing the source collection afterwards does not change the event.
- **Reentrancy:** an observer that calls the generator again gets its own run; both runs keep their own numbering and content.
- **Concurrency:** runs on different threads with their own observers equal the same run done alone, event by event.
- **Determinism:** the same inputs give byte-identical traces. `RunId` is the caller's correlation id, or `input:` plus the start of the fingerprint
  (it then names the *inputs*, not the execution). `InputFingerprint` is a SHA-256 of the request and catalog, insensitive to catalog order and to the order of
  the equipment and exclusion sets; a test fails if a field is added to the request or the candidate without being hashed.
- **Bounded:** at most `SelectionLimits.MaxEventsPerRun` (5,000, provisional) events are delivered per run; past it nothing is built and the
  summary reports `Truncated`. The generation is never affected. Measured today: at most 162 events per run (mean 43) over 2,500 varied requests.

### The rule catalog

`SelectionRuleCatalog` lists the 69 rules of the selection audit, once each, with nature, stage, a one-line description, the dispositions a candidate
removed by the rule may carry, the ordering it belongs to, and whether it reads priority, contributions or the seed. Two columns say how much the trace
explains and must not be confused: `CurrentCoverage` (what the F5.1 events show today: 27 observed, 14 partial, 28 not observed) and `Delivery` (which
F5.2 delivery adds the rest). The catalog describes the generator; it is not read by it, and a test pins the ids, the counts and the dispositions.
`SelectionOrderings` defines the keys of `ORD.POOL` and `ORD.ACC` (read line by line from the generator); the other orderings are identified with no keys
until their delivery reads them. A rule not in the generator is not listed.

### Cost

Measured with an allocation counter over 40 requests x 3 repetitions with the real catalog (151 exercises), on the same machine, per generation request:
without an observer, unchanged from `main` (about 5.8 MB per request, the difference is measurement noise); with an observer, F5.1 added about 86 KB and
this delivery about 212 KB (about 126 KB more: the input fingerprint, about 61 KB for the catalog, and the freezing of about 80 events per run, about 2 KB each).
Time per request was the same within noise (3.6 to 3.8 ms). Freezing uses cached reflection; it was not optimised further because it would trade away the single
place where immutability is enforced.

### Still not covered (belongs to later deliveries)

Caller-side declaration of inherited constraints (delivery 3); the main slot's gaps, candidates, orderings, window, rotation, weekly use, losers and decisive criterion (delivery 4,
below); accessories (5); shortfalls (6); alternatives (7); the projection to the shadow comparison (8). The F5.1 limitations listed above stand.

## F5.2 delivery 3: constraints the caller applied before the generator

The generator receives results, not reasons: one merged list of excluded ids and a catalog whose priorities may already be lowered. Delivery 3 lets the
callers declare, through the `Context` of delivery 2, what they applied. Nothing is re-evaluated and no decision changes; without an observer nothing is built.
Code: `Trazo.Application/Planning/InheritedConstraintDeclaration.cs` and the two optional trailing parameters of `MesocycleGenerator.Generate`
(`observer`, `upstreamConstraints`). Tests: `InheritedConstraintDeclarationTests.cs`.

### Where the constraints really come from

| Source | Applied by | What the generator receives | Declared as |
|---|---|---|---|
| The person's own exclusions (`PlanProfile.ExcludedExerciseIds`) | the profile, read in `MesocycleGenerator.Generate` | ids in `request.ExcludedExerciseIds` | `ExcludedByUser`, origin `User`, `AppliedBy = profile-exclusion` |
| Limitations (`LimitationRules.ExcludedExerciseIds`) | `MesocycleGenerator.Generate`, from the profile's limitations | the same list, concatenated with the above and de-duplicated | `ExcludedByLimitation`, origin `Limitation`, `AppliedBy = limitation-rule` |
| Tolerance (`ExerciseTolerance.Deprioritise`) | `TrainingPlanService` (new plan and each next block), before calling `MesocycleGenerator` | `SelectionPriority` already lowered in the catalog (a preference, never an exclusion) | `PriorityAdjusted`, origin `Tolerance`, `AppliedBy = tolerance`, with the original and the effective priority |

An id in both of the first two lists is declared twice (two reasons the caller applied) although the generator sees it once. Ids are declared once per source, in
ordinal order, blank ids left out; the order of the events is the person's exclusions, the limitation exclusions, then whatever the caller passed as
`upstreamConstraints` (tolerance), after any constraints the observer's own context already declared.

`InheritedConstraints.PriorityChanges(before, after)` finds the tolerance changes by comparing the catalog before and after the step, so the values are the ones
the generator will read and the penalty is not recalculated. A priority that did not change (already at 0) is not declared. The plan service does not call it
yet: no observer exists in production, and the declaration is built only when one is passed (`upstreamConstraints`). Whoever introduces an observer into the plan
service passes `PriorityChanges(...)` there.

### What is not declared, on purpose

- **Which limitation, and why:** `LimitationRules` returns one list. It also returns every exercise that is neither reviewed nor owned whenever the person has a recognised limitation
  (those would be dropped later as `NotReviewed` anyway), and the fixed-bar presses for a shoulder limitation. The sub-reason is lost before the generator and is not reconstructed:
  an exercise in that list is declared `ExcludedByLimitation` because the caller applied it, not because a limitation names it (INC-126).
- **Equipment, level, goal, split, seed, previous block (`PreviousBlockExerciseIds`, `ContinuesPreviousBlock`):** they are inputs, recorded by `RunDeclared` (equipment key, fingerprint), not constraints
  the caller applied. The plan service also removes poorly tolerated ids from `PreviousBlockExerciseIds`; that transformation is not declared.
- **After the generator** (`ProtectPresses`, phases, techniques): not inherited.
- **Other callers:** `AdminPlanningEndpoints` passes the administrator's exclusions straight to the generator and `TrainingPlanService` calls `MesocycleGenerator` at several places
  without an observer. They declare nothing today; with no observer, nothing changes.
- A context whose inner observer throws when read declares nothing (`ConstraintsDeclared = false`) and counts one observer fault.

### Guarantees (executed by the tests)

The plan, the errors and the inputs (catalog, profile lists, upstream list) are identical with and without an observer, with one that throws at any position and with one whose
context throws; the F5.1 pool events agree with the declarations (every exercise the generator marks `Excluded` was declared, and no declared exercise is ranked); concurrent and reentrant
runs each carry only their own constraints; the input fingerprint does not depend on the declarations. Eight mutants (wrong stage, omitted source, duplicated ids, state shared between runs,
wrong order, input changed by observing, wrong kind, context lost) are each caught.

## F5.2 delivery 4: the main-slot gap, its candidates, orderings and choice

Passive: nothing here changes a decision; without an observer no event and no list is built (the slot's closures are the only cost, about 0.2 % of the allocation).
Code: the instrumented slot in `TrainingProgramGenerator.Build`, `TrainingSelectionRows.cs` (what the events carry) and `RotateCuratedPool`'s optional trace.
Tests: `SelectionDecisionFidelityTests.cs`.

### What a main slot emits, in order

| Event | When | Content |
|---|---|---|
| `PlanLeadsDeclared` | once per build, after the sessions' patterns are planned | per session: led family, opening pattern (warnings are localised text and are not carried: `Warnings` is empty) |
| `GapOpened` | the slot starts, after its initial candidate list exists | `a{attempt}/u0/s{session}/main{place}`, pattern, `Origin` (`Fitting` when the session leads that pattern, else `Compatible`), `PoolSize` = real size of the initial list, `Leads` |
| `CandidatesEvaluated` | only for a step that really removed someone | `StageId` = the rule (M-02, M-06, M-08, M-09, M-10, M-11), survivors, removed with disposition (`ExcludedByReduction` / `RemovedByPreference`) |
| `OrderingApplied` (`ORD.POOL`) | when the slot is about to be ordered | rows `[Score, TieBreak, ExerciseId]` as the list holds them; `SeparatedBy` = first key on which a row differs from the previous one, read off the values |
| `RotationApplied` | when `RotateCuratedPool` ran | `Mode` (`IndexRotation`/`Continuity`/`None` for fewer than two candidates), the pool group, the implement family of each, `Offset` (index rotation) or `PreviousUsed` (continuity) |
| `WindowApplied`, `WeeklyUseObserved` | only when the least-used-this-week choice really ran (not for a leading slot or a declared lift) | window reference, members/outside, the weekly counter of each member before the choice |
| `GapResolved` | the slot ends | outcome, selected id, `Via` (the F5.1 value), decisive state/rule/criterion, `Considered` (the list the choice read), `Losers`, `DetailCode` |
| `AttemptsCompared` | when `Generate` decides between the build that drops the deadlift and the one that keeps it | the quadriceps sets of both, the threshold, whether the deadlift is kept |

Skips and failures end the gap as well (`Skipped` with the reason as `DetailCode`: `CoreWithoutCandidate`, `VerticalPullOmittedHasHorizontalPull`, `NoMaterialToPull`,
`PatternMissingSiblingRequired`, `OnlyCandidatesAlreadyInSession`; `Failed` with `NoCandidateFailure`). A substitution by the horizontal pull or a sibling pattern ends `Substituted`
with `SubstitutedByHorizontalPull` / `SubstitutedBySibling`: it replaces the list, so it is not a removal and carries no `CandidatesEvaluated`.

### What is not an event, on purpose

- Pool filters P-01…P-06 stay in `PatternPoolObserved` (one per pattern and attempt, shared by every gap of that pattern); N-01/N-02 in `PatternNarrowed`. They are not repeated per gap.
- M-10 mixes the priority window with superset eligibility in one predicate: no finer cause is invented and no `WindowApplied` is emitted for it.
- `ScoreParts` of the pool ordering are not recorded (the generator does not expose the parts of the score).
- `ORD.ROTATION` still has no key list: the rotation is a sequence of arrangements, not a sort, so it is reported by `RotationApplied`.
- Accessories, shortfalls and alternatives (deliveries 5-7).

### Decisive criterion (from the real logic of the slot)

A leading slot takes the first of its list: the rule that put it first (P-07 if the scores of the first two differ, T-02 if only their tie-break does, else P-08; `NotApplicable` with one candidate).
A declared lift taken for a second exposure: M-09 / `LiftSpecificity`. Otherwise the least-used choice: M-13 / `Rotation` when it picked someone other than the first of the window (the weekly counters changed the outcome);
else M-12 (`Continuity` or `Rotation`) when the rotation moved the first candidate away from the pool's first; else the pool rule as above. Losers carry the reason that is true for each:
outside the window `LostByOrdering`/T-01, more weekly use `LostByWeeklyUse`/M-13, same use but earlier in the pool order than the chosen `LostByRotation`/M-12, otherwise the pool key that separated it
(`LostByOrdering` P-07/P-08 or `LostByTieBreak` T-02, with `DecidedByKey`). The seed is never exposed: only the tie-break values it produced.

### Codes for the gates (INC-125)

`RunRejected.Codes` has one `RejectionCode(Code, Subject)` per validator error, in the order found, with the messages unchanged. Codes name the general cause
(`days-out-of-range`, `split-unsupported`, `exercise-id-duplicate`, `equipment-generic-machine`, `catalog-empty`...); messages that differ only in wording for one cause share the code.
`PoolEntry.DetailCode` gives, when the generator knows it, the first required equipment token the profile lacks (`MissingEquipment`) or the level the exercise asks for
(`ExperienceTooHigh`); `NotReviewed`, `Excluded` and `GoalMismatch` have no finer cause and stay null. Both additions are optional `init` properties: the shape of every F5.1 event is unchanged.

### Guarantees (executed by the tests)

Fidelity against hand-built squat pools and one-input counterfactuals (rotation index, previous block, weekly use, window edge, equipment, level); event invariants over a grid of real runs
(consecutive `Seq`, one open and one end per gap, conservation across steps, `Losers` plus the selected equal `Considered`, selected in the plan, rules allowed for each disposition);
plan, errors, catalog and request identical with and without an observer; concurrent and reentrant runs keep their own gaps. Twenty-one mutants (gap omitted/duplicated, candidate invented/omitted,
wrong discard reason/rule, wrong ordering values/key, wrong decisive criterion/rule, wrong choice, wrong error codes, missing/wrong `DetailCode`, events of another attempt, observer altering the result,
wrong weekly use, rotation offset, window members, loser reason) are each caught. Cost on the real catalog: unchanged without an observer (5.79 MB per request); with one about 144 events and +434 KB per request (+0.22 MB over delivery 2).

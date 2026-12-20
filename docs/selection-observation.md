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
- **Discard reasons for accessory and shortfall candidates, and in the alternative finder.** (Since F5.2 deliveries 5-7 they are reported; see those sections.) Their filters are single boolean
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
were defined and tested for shape and serialisation in this delivery **without being emitted**; deliveries 4 to 7 emit them, as their sections say. A type existing says nothing about what the trace observes.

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

### Still not covered at the end of delivery 2 (every item below was taken up by the delivery named)

Caller-side declaration of inherited constraints (delivery 3); the main slot's gaps, candidates, orderings, window, rotation, weekly use, losers and decisive criterion (delivery 4,
below); the accessory slots (delivery 5, below); the shortfall step (delivery 6, below); the alternative finder (delivery 7, below); weekly variety and the projection to the shadow comparison (delivery 8, below). The F5.1 limitations listed above stand.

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
- Accessories, shortfalls and alternatives (observed by deliveries 5-7, below).

### Decisive criterion (from the real logic of the slot)

A leading slot takes the first of its list: the rule that put it first (P-07 if the scores of the first two differ, T-02 if only their tie-break does, else P-08; `NotApplicable` with one candidate).
A declared lift taken for a second exposure: M-09 / `LiftSpecificity`; the others of its pool and every candidate of the slot's list that never entered that pool are `ExcludedByReduction`/M-09 losers (until the integrated audit the second group was missing from the trace). Otherwise the least-used choice: M-13 / `WeeklyVariety` (`Rotation` in traces written before delivery 8) when it picked someone other than the first of the window (the weekly counters changed the outcome);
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

## F5.2 delivery 5: the accessory slots

Passive, like delivery 4: without an observer no trace object exists and each filter step is the plain `Where` it always was. Code: `AddOptionalAccessoryExercises` in
`TrainingProgramGenerator.cs` and `TrainingSelectionAccessories.cs` (`AccessoryTrace`, the `Stage` step). Tests: `SelectionAccessoryFidelityTests.cs`.

### The real flow, and what is observed at each point

A session builds a list of slot kinds from its duration and goal (`Regular` x1-4, then `Emphasis`, `Arms`, `Lateral`, `Rear` when they apply). Each slot is one gap
(`a{attempt}/u0/s{session}/acc{place}`, `Place` = index in that list) and runs this path; every accessory follows it (there is no second route):

| Step | What the generator does | Event |
|---|---|---|
| Pool | the exercises of the accessory pattern (plus glute hip extensions in an emphasis slot): A-F01 | `GapOpened` (`Kind=Accessory`, `SlotKind`, `Origin=AccessoryPool`, `PoolSize`, `Reason` = why the slot exists: `SlotsByDuration`, `EmphasizedMuscle`, `ArmSlot`, `LateralSlot`, `RearSlot`) |
| Filters | the old single conjunction, now one step per condition, same order: A-F02 core, A-F03 admission, A-F04 band lats, A-F05 bodyweight curl in a short/dense session, A-F06 session muscle scope, A-F07 two curls a week, A-F08 repeated in the session, A-F09 own slot (lateral/rear), A-F10 lateral raise twice a week, A-F11 primary muscle already covered, A-F12 emphasis, A-F13 arms, A-F14 no deficit/need | `CandidatesEvaluated` per step that removed someone; `RemovedCandidate` with the rule's disposition |
| Chain | fifteen keys (`ORD.ACC`); each key is a named function used both by the sort and by the trace | `OrderingApplied` with the 15 values per row and `SeparatedBy` (empty chains are not reported) |
| Reorderings | A-R01 shoulder part not yet trained, A-R02 lateral raise before a second curl, A-R03 curl before a raise when the week has none | `Reordered` (A-R01: every exercise that moved; A-R02/A-R03: only the one that jumped to the front) |
| Choice | the first ranked candidate whose session still fits the time limit (A-C01); it is added to the session being built | `GapResolved` |

A-F03 groups five admission causes. The first one that fails (in the order the generator tests them: not reviewed, goal, level, equipment, exclusion) is the `DetailCode` of the `RemovedCandidate`
(`NotReviewed`, `GoalMismatch`, `ExperienceTooHigh`, `MissingEquipment`, `Excluded`) and, when the generator knows it, the new optional `Qualifier` (the level asked for; the first equipment token the profile lacks).
The other rules have a single cause and no detail. A slot of the `Regular` kind that comes after the regular slots were exhausted is opened with `PoolSize = 0` and ends
`Skipped` with `RegularSlotsExhausted`: nothing was evaluated, and no stage or ordering is reported for it.

### Selection and incorporation

`GapResolved.Via = "AddedToSession"` says the accessory was added to the session being built at that moment. Whether it is in the returned plan is a later fact (the allocator and balancer may change the
session); it is read from `BuildFinished.ExerciseIds` of the same attempt, not from the slot event. Slots with no choice end `NoneAvailable` with `NoCandidate` (empty list) or `NoCandidateFitsTheSessionTime`
(`Via` is null and every candidate is a `DidNotFit`/A-C01 loser).

### Decisive criterion

The chosen accessory is compared with the next candidate of the final list: the reordering that put it ahead (rule `A-R0x`, `MuscleCoverage`) or, otherwise, the first key of the chain that separates them
(keys 1-9 `A-O01..A-O04` `MuscleCoverage`; key 10 `A-O05`: `IntrinsicPriority`, or `Rotation` when either of the two was used by the previous block; keys 11 and 13 `Equipment`; key 12 scope `MuscleCoverage`;
key 14 the seed tie-break `T-02` `TieBreak`; key 15 the id, `A-O06` `TieBreak`). With one candidate (or the last of the list) there is no criterion. Candidates ahead of the chosen one lost as
`DidNotFit` (A-C01); the ones behind lost by the reordering or the key that separated them (`DecidedByKey` = the key index, `LostByTieBreak`/T-02 for the seed). `DetailCode = FirstThatFitsTheSessionTime`
when the choice was not the first of the list. The seed is never exposed, only its tie-break values.
Deviation from the design table: key 10 (renewal) is `Rotation`, not `Continuity`, because the renewal lowers what the previous block used, and plain priority when nobody was used.

### Not covered

`ScoreParts`, `ORD.ROTATION` keys, M-10, `PlanLeadsDeclared` warnings and a G-03 case with a real catalog remain as after delivery 4. A-01 stays partially observed (the slot kind and its reason are recorded,
not the arithmetic of the duration). F5.1's `AccessoryRanked`/`AccessoryChosen` are unchanged. No real catalog reaches the path "a candidate does not fit and a later one does"; it is tested directly on the trace.

### Guarantees (executed by the tests)

Hand-built accessory pools with literal expectations, counterfactuals checked against the returned plan (exclusion, previous block, seed, equipment), catalog-fact oracles for the discard causes, invariants over a grid
of 24 real runs (consecutive `Seq`, one open and one end per gap, conservation between steps, the chain orders exactly the survivors, `SeparatedBy` recomputed from the values, losers plus selected = considered, selected in the plan),
parity of plan, errors, catalog and request with and without an observer, an observer that throws, concurrent runs. Twenty-two mutants (opportunity omitted/duplicated, candidate invented/omitted, wrong evaluation, wrong discard
reason/qualifier/rule, wrong ordering values and sort, wrong separating key, wrong decisive criterion/rule, wrong choice, wrong incorporation attribution, not-fitting candidates, another attempt, observer altering the result,
observer introducing a filter, wrong reordering rule, wrong skip reason, renewal not recognised) are each caught. Cost on the real catalog: unchanged without an observer (5.78 MB per request);
with one about 200 events and +961 KB per request (+0.53 MB over delivery 4).

## F5.2 delivery 6: the shortfall step

Passive, like deliveries 4 and 5: without an observer no trace object exists and the code path is the one it always was. Code: `FillShortfalls` in `TrainingProgramGenerator.NeedSlots.cs` and
`TrainingSelectionShortfall.cs` (`ShortfallTrace`). Tests: `SelectionDeficitFidelityTests.cs`.

### The real flow

`FillShortfalls` runs only for a hypertrophy request with no role/volume-before-rules switch and no density. After the weekly sets are allocated it loops: it computes every muscle whose
**shortfall** (`target - tolerance - effective weekly sets`) is at least 2 (`ShortfallThatJustifiesAnotherExercise`) and that it has not given up on, takes **one** (asked-for muscles first, then the largest
shortfall, then the muscle), tries to add **one** accessory for it, and starts again. A muscle is given up on (`exhausted`) the first time nothing could be placed; a muscle that got an exercise may come back if it is
still short. No deficit means no event: a request the step does not apply to, or a week with every muscle inside its range, emits nothing.

| Step of one attempt | What the generator does | Event |
|---|---|---|
| Detection | the muscles at or over the threshold, in the order the step takes them | `ShortfallsDetected` (new): every muscle with `Target`, `Tolerance`, `Volume`, `Shortfall`, `Prioritized`, plus the `Threshold`; the first one is the muscle of the attempt |
| Gap | the attempt, identified `a{attempt}/short:{Muscle}#{ordinal}` (ordinal = attempt number inside the build) | `GapOpened(Kind=Shortfall)`: `Muscle`, `ShortfallSets` (the magnitude), `Origin=ShortfallPool`, `PoolSize`, `Reason` (`PrioritizedMuscle` or `LargestShortfall`) |
| Pool | the usable accessories (reviewed or owned, goal-compatible, level, material, not excluded) that train the muscle as a **primary** one; the shoulder drops the front raises (presses already train the front) | `CandidatesEvaluated` (`H-02`, `NotConsideredForFunction`, no `DetailCode`: the code knows one general cause), only when someone was dropped |
| Chain | seven keys (`ORD.SHORT`): deltoid part, already in the week, `SelectionPriority` desc, load tier desc (capped at loadable), uncommon equipment, seed tie-break, id. Each key is a named function used by the sort and by the trace | `OrderingApplied(ORD.SHORT)` with the seven values per row and `SeparatedBy` (not emitted for an empty pool) |
| Placement | each candidate, in order, is tried in **every** session; the loop stops after the first candidate that fits some session; of its fitting sessions, the one with the least planning seconds wins (the first one on a tie) | `PlacementAttempted` (existing contract): per candidate and session, `Fits`, the first rejecting `Cause` (`MaxExercises`, `Scope`, `Duplicate`, `PrimaryMuscleCovered`, `WeeklyCeiling`, `SessionDose`, `Time`) or, if it fits, `Seconds` (rounded up) and the new optional `Sets` |
| Choice | the added exercise is put in the session | `GapResolved`: `Chosen`/`NoneAvailable`, `Via=AddedToSession`, decisive rule and criterion, losers |
| Effect | the shortfall is recomputed from the sessions as they now stand | `ShortfallEffect` (new): `ShortfallBefore`, `ShortfallAfter`, `Persists` (after is still at or over the threshold), `Exhausted`, `Session`, `Sets` |

`Session` in `PlacementAttempted` and `ShortfallEffect` is the position in the session list the step works on (the same index F5.1 `ShortfallRanked.ChosenSession` uses). The set-dependent causes
(`WeeklyCeiling`, `SessionDose`, `Time`) are those of the **last** set count tried for that candidate and session (the step tries the wanted sets, then fewer, down to 2).

### Selecting is not resolving

An exercise is placed with 2 or 3 sets (`ceil(shortfall x weeks)` clamped), which can leave the muscle still short: `ShortfallEffect.Persists` says so with the recomputed magnitude, and the
next attempt for the same muscle opens with that magnitude as its `ShortfallSets`. A partially covered shortfall is therefore `Session != null`, `ShortfallAfter < ShortfallBefore`, `Persists = true`;
a covered one has `Persists = false`; a given-up muscle has `Exhausted = true` and `ShortfallAfter = ShortfallBefore`. `AddedToSession` is the selection moment; presence in the returned plan is read from
`BuildFinished.ExerciseIds` (later steps, such as the balancer, can still change the session).

### Decisive criterion and losers

The chosen candidate is compared with the next one in the final list: the first key of the chain that separates them (keys 0-1 `MuscleCoverage`, key 2 `IntrinsicPriority`, keys 3-4 `Equipment`, key 5 the
seed `TieBreak` with rule `T-02`, key 6 the id `TieBreak`); the rule is `H-02` (`T-02`/`LostByTieBreak` for the seed). A candidate ahead of the chosen one was tried in every session and fitted in none:
`DidNotFit`/`H-03`. With no choice every candidate is `DidNotFit`/`H-03` and `DetailCode` is `NoCandidate` (empty pool) or `NoCandidatePlaced`; when the chosen one was not the first, `DetailCode` is
`FirstThatCanBePlaced`. The seed is never exposed, only its tie-break values.

### Contract changes (additive)

New events `ShortfallsDetected`, `ShortfallEffect`; new optional `PlacementAttempted.Sets`; `H-02` also allows `NotConsideredForFunction`; `ORD.SHORT` gains its seven keys; `H-01`..`H-03` are `Observed`.
F5.1 `ShortfallRanked` is emitted exactly as before.

### Not covered

`WeeklyCeiling` and `SessionDose` rejections are not reached by any real request (a contribution is capped at 1 per set and the ceilings sit above the targets): the two causes are in the code and the contract
and are not exercised by a test. The filters that build `usable` (review, goal, level, material, exclusion) are not listed per candidate: the pool of the gap is what survives them and trains the muscle
(`PoolSize`). A muscle with a shortfall under the threshold is not listed (the algorithm does not treat it). `ScoreParts`, `ORD.ROTATION`, M-10, `PlanLeadsDeclared` warnings, G-03 with a real catalog
(delivery 4), and the `Rotation`/`Continuity` and A-01 notes of delivery 5 are unchanged.

### Guarantees (executed by the tests)

21 cases: literal runs of the real catalog (calves, upper back, hamstrings with no candidate, biceps and chest with every rejection cause, deltoids with the front-raise step), a clone pool for the seed tie-break and
its counterfactual, an excluded-exercise counterfactual, invariants over 72 real runs (events in step order, detection order and arithmetic, ordering recomputed from the values, placements tried in every session,
chosen = first that fits in the shortest session, losers ahead = tried everywhere, effect recomputed equals the next attempt's magnitude, events under a quarter of the limit), parity of plan, errors, catalog and request with
and without an observer, a throwing observer, concurrent runs equal to solo runs, re-entrancy, and a direct test of the "earlier candidate fails, later one fits" path. Twenty-nine mutants (gap omitted/duplicated, wrong magnitude/reason,
candidate invented/omitted, wrong detection magnitude/order/omission, wrong cause, wrong ordering values/sort, wrong decisive criterion/rule, wrong choice, wrong effect, wrong exhausted flag, wrong session/sets, ahead candidates not
marked, another attempt, observer altering the result, observer adding a filter, shoulder step survivors/disposition/key) are each caught. Cost on the real catalog (40 requests x 3): without an observer 5.76 MB per request
(delivery 5: 5.78 MB, unchanged); with one 6.73 MB, 212 events per request on average (+7 KB and +12 events over delivery 5); the largest run of a 1 620-request sweep emitted 901 events (limit 5 000).

## F5.2 delivery 7: the alternative finder

`TrainingExerciseAlternativeFinder.Find` (the "exercise swap") now emits F5.2 events when an observer is passed. The finder only proposes a ranked list: it never changes a plan, so
there is no "incorporation" event. The caller (the plan service) decides what to do with the list, and that happens outside the generator, so it is outside this trace. Each request is its own run (no header, no summary),
attempt 0, gap `alt:{currentExerciseId}`, numbered from 1. The F5.1 `AlternativesRanked` event is emitted as before, in the same place, and its shape did not change.

### The real flow, and what is observed at each point

| Step | What the finder does | Event |
|---|---|---|
| Request | Takes the exercise to replace, the primary muscles (the caller's, or the exercise's own), goal, experience, equipment, exclusions and the limit (clamped to 1-10) | `AlternativesRequested` (what was asked and the limit actually applied) |
| Pool | The catalog less the exercise being replaced | `GapOpened(Alternatives, Origin "AlternativesPool")`, `PoolSize`, `Reason "CurrentExerciseNotInCatalog"` when the exercise is unknown |
| No muscles | Nothing to compare: early return | `GapResolved(NoneAvailable, DetailCode "NoPrimaryMuscles")` |
| Eligibility (X-01) | One conjunction: reviewed or owned, not excluded, experience, goal, equipment | `CandidatesEvaluated` with survivors and each removal as `ExcludedByHardFilter` with `DetailCode` `NotReviewed`, `Excluded`, `ExperienceTooHigh` (+ level), `GoalMismatch` or `MissingEquipment` (+ first missing token), the first condition in that order that fails |
| Match level (X-02) | Same movement pattern and a shared primary muscle; only if nobody matches, any exercise sharing a primary muscle (not core) | `CandidatesEvaluated` with `CannotCoverGap` for the eligible exercises that did not match; the level is the reason |
| Nobody matches | Early return | `GapResolved(NoneAvailable, DetailCode "NoMatch")` |
| Ranking (X-03) | Eight keys: overlap, thrust-for-hinge, priority at least the usual one, lost functions, less loadable on an isolation exercise, share kept, priority, id | `OrderingApplied(ORD.ALT)` with the eight values of every candidate and the key that separated each from the previous one (`SeparatedBy`) |
| Rotation pool and limit (X-04) | First three within 20 priority points of the best; the first `limit` are returned | `AlternativesRanked` (F5.1) and `AlternativesCut` (match level, pool, applied limit, returned ids, and `Details` per returned alternative: level, similarity (X-05), lost muscles, lost functions, less loadable, in rotation pool) |
| End | The first alternative is the one the finder puts forward | `GapResolved(Chosen, SelectedId = first returned, Via "FirstReturned")`; losers are the rest of the ranking: `LostByOrdering` by X-03 with `DecidedByKey` for those returned, by X-04 (no key) for those past the limit |

### Decisive criterion

It is the first key separating the first from the second in the ranking, as recomputed from the values: overlap, thrust, lost functions and share kept are `MuscleCoverage`; the usual-priority flag and the priority are
`IntrinsicPriority`; the loadability key is `Equipment`; the id is `TieBreak`. With one candidate nothing is compared and the state is `NotApplicable`.

### Contract changes (additive)

New event `AlternativesRequested`; `AlternativesCut` (defined, never emitted before) gets an optional `Details` list of `ReturnedAlternative`; the `ORD.ALT` ordering has its eight keys; X-02 and X-05 move from
not observed to observed. No existing event changed shape.

### Not covered

A "chosen" alternative is only the first of the returned list: whether the caller shows it, lets the person pick another or swaps it into a plan is not visible to the finder and is not traced here. The pre-filters of the
caller (what it passes as exclusions and equipment) are reported as received, not explained.

### Guarantees (executed by the tests)

`SelectionAlternativesFidelityTests` (21 tests): literal runs on the real catalog checked against facts of the catalog (discard causes, match level, priorities), a missing-equipment token oracle, an excluded-exercise
counterfactual, limits 0/2/25, no-match and no-muscle early returns, an unknown exercise, an invariant sweep over every catalog exercise in three contexts (conservation between steps, the F5.1 event, the returned
list, ordering recomputed from the values), a direct trace test of every key's criterion, parity of the result, inputs and errors with and without an observer, a throwing observer, concurrent runs equal to solo runs and
re-entrancy. Twenty-four mutants (gap omitted, wrong limit, pool size, reason, qualifier, survivors, rule, comparison value, ordering, criterion, alternative put forward, cut losers, level, similarity, detail codes,
another attempt, observer altering the result, observer adding a filter, missing token, excluded cause, details dropped) are each caught. Cost per request on the real catalog: without an observer 46.7 KB, identical to
before; with one 109 KB and 8 events.

## F5.2 delivery 8: weekly variety and the projection to the shadow comparison

Weekly variety is rule M-13: among the candidates of a main slot that are within 20 priority points of the best, the one used fewer times so far in the weekly unit is chosen (ties keep the pool order).
Its counters and window were already traced in delivery 4 (`WeeklyUseObserved`, `WindowApplied`); this delivery gives it a criterion of its own and projects the trace onto the shadow comparison.
The generator and the finder are untouched: nothing here changes a plan.

### M-13 is `WeeklyVariety`

`DecisiveCriterion` and `DifferenceKind` get a last member, `WeeklyVariety` (additive: no earlier value moved, `Classify` maps it to its own kind, severity `Relevant`). The main slot reports
M-13 / `WeeklyVariety` only when the counters changed the outcome, that is, when the chosen candidate is not the first of the window. When the first of the window wins because every counter is equal,
the decisive rule is the one that produced that order (priority, rotation or continuity), not M-13. `SelectionDecisiveCriteria.Names` keeps equal to the enum (a test checks it). Until this delivery the
trace reported M-13 as `Rotation`; a trace written before it keeps saying so.

### `DecisionProjector`

A pure function in `Trazo.Application` (`DecisionProjector.Project(events)`), no state, no observer, no reading beyond the events of ONE run. It returns a `ProjectedTrace` (`Gaps`, `Records`, `Complete`,
`ConfigurationId`, `EngineVersion`) and `AsDecider(ruleId)` builds the `RecordedDecisions` the existing `ShadowRunner` replays. Conventions:

| Shadow field | From the trace |
|---|---|
| `CaseName` | `RunDeclared.RunId` (`alternatives` for a finder request, which has no header) |
| `Week`, `Session`, `Place` | 1; the session of the gap; the ordinal among the gaps of the same session and pattern (so `Key` is unique) |
| `Pattern` | `main:<pattern>`, `acc:<slot kind>`, `short:<muscle>`, `alt:<exercise being replaced>` |
| `Goal`, `Level`, `Equipment`, `Seed` | the header (empty / 0 when there is none; nothing about the person is invented) |
| Configuration | `cfg:<ConfigId>:<first 16 of ManifestHash>`, or `cfg:none` when the caller declared no stamp |
| Selected | `GapResolved.SelectedId` (for an alternatives request, the first returned) |
| Decisive | `GapResolved.DecisiveCriterion` only if its state is `Observed`; otherwise `Undeclared` |
| Candidates | the ones a stage removed, as `<disposition>:<stage id>`; the ones the priority window left outside, as `RemovedByPreference:WINDOW`; the rest as eligible, positioned in the order of `Considered` |

Only the returned attempt is projected. A gap that did not apply (`NotApplicable`) is not a gap; a gap that applied and was never resolved (a truncated trace) is a gap without a record, which the comparison reports as
a technical error and never as a choice. A failed gap carries `gap-failed:<detail>` as its error. What the comparison has no place for (counters, key values, the stage that left each loser, the rest of an alternatives
ranking) stays in the trace.

### Not covered

The projection reads the traces of the generator and of the finder; it does not run them, and `ShadowRunner` is unchanged. The accessory key to criterion table is the one delivery 5 already reports
(`MuscleCoverage`, `IntrinsicPriority`, `Rotation`, `Equipment`, `TieBreak`). An alternatives request is projected by its first returned alternative.

### Guarantees (executed by the tests)

`SelectionProjectionFidelityTests` (19 tests): a hand-built squat pool whose plan says which squat each session got (session 0 the best, session 1 the unused one, so `WeeklyVariety`), a counterfactual with only one place
in the window, the end-to-end comparison (recorded trace against a decider that ignores the counters, classified as `WeeklyVariety`), literal gaps and discards, unique keys over several seeds, hand-built traces for
not-applicable, unresolved, failed, substituted, not-recorded, truncated and duplicated cases, an alternatives request, no mutation of the input and equal results under concurrency. Twenty-two mutants (criterion not
classified or still `Rotation`, wrong attempt, inapplicable gap included, unresolved gap invented, window or stage discard lost or misnamed, positions shifted, criterion from a state not observed, configuration without
hash, places not ordinal, wrong alternatives pattern, completeness inverted, failure dropped, selection from the wrong list, equipment or seed dropped, other attempts included, duplicates not collapsed, names list
without the new member, rule dropped) are each caught. Cost: the generator and the finder do not change, so the cost without an observer is the one of delivery 7; the projection runs only when a caller asks for it.

## F5.2 integrated audit (closing)

The audit ran on the integrated `main` after delivery 8, not on the branches. It added `SelectionIntegratedAuditTests`, which run the real generator over a grid of 36 requests (goal, level, days, seed, rotation)
and check what no single delivery states: the F5.1 events and the F5.2 events of the same run say the same thing (the slot choice and its considered list, the accessory choice and ranking, the shortfall ranking and choice),
every chosen exercise is in the plan of its session, every trace is numbered and every gap opens once and ends at most once, every discard and loser uses a catalog rule with a disposition that rule allows, the projection
to the shadow comparison agrees with the events it reads, and plans are identical with no observer, with a recording one and with a throwing one, also under concurrency.

What the audit found, and did not change:

- A defect found and fixed: for a declared lift taken for a second exposure, the candidates of the slot that never entered the declared pool did not appear in the F5.2 trace at all (F5.1 listed three, F5.2 one and no loser). They are now `ExcludedByReduction`/M-09 losers; the generator is unchanged.
- Differences that are by design, now written down: F5.1 `SlotChosen.Considered` is the window's members while F5.2 lists every compatible candidate and who stayed outside the window; F5.1 `AccessoryRanked` is the
  list after the reorderings while `ORD.ACC` is the chain before them (each move is a `Reordered` event); F5.1 is silent about an accessory slot that was skipped because the regular slots are exhausted, while F5.2 declares it
  as `Skipped`.
- The contract text of delivery 2 said that nothing emitted the decision events; every one of those types is emitted now (checked by search and by the sweep).
- Rules: 69 in the catalog, 55 observed, 9 partially observed, 5 not observed. Not observed: U-01 (the tolerance penalty reaches the generator already applied), S-01, S-03, S-04 and S-05 (plan structure, outside selection).
  Partially observed: U-02, G-01, G-02, T-01, S-02, M-01, M-12, M-13, A-01 (each with the part that is missing written in its delivery). Every observed rule is named by at least one selection test.
- Limitations that remain and are not defects: `ScoreParts` of the pool ordering, the keys of `ORD.ROTATION`, M-10, the warnings of `PlanLeadsDeclared`, G-03, `Rotation` against `Continuity` (delivery 5),
  A-01 partial, the pre-pool accessory filters not itemised, and the `WeeklyCeiling` and `SessionDose` causes of a shortfall that no real request reaches (INC-127).

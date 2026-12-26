# F12.19: coherent muscle volume and consumers ready for relations without a quantifiable magnitude

Status: **implemented, inert in production**. No configuration in force states the new relation state, so every stored plan, every generated plan and every statistic is read exactly as before (148 scenarios: 0 differences between the current numbers and the same numbers read with the new code). Nothing is merged, deployed, activated or migrated by this document or by the pull request that carries it.

Stacked on F12.18 (the candidate layer and the fixtures of the evaluation live there). The authorship and "supersedes" vocabulary of the Premium explanations design is **reused by name, not copied**: that design is in the separate pull request #447 (`docs/premium-decision-explanations.md`, section 5.6), which is based on `main`, contains no code, and is not part of this stack. The code contracts that already exist for authorship (`PlanAdaptation.Source`, `PrescriptionSources`, `PrescriptionChangeTrace`) are what this delivery builds on.

---

# Level A. Functional

## A1. What was wrong, in plain words

The product counts a "volume" for each muscle: the sets of every exercise, each multiplied by how much that exercise is credited to the muscle. A bench press is credited 1 to the chest and 0.5 to the triceps. That number is a **counting convention of the model**, not a measurement of what a muscle received.

The model can now say a fourth thing about a relation, besides "counts this much", "counts zero" and "nobody evaluated it": **"the muscle takes part, but nobody can say how much"**. Before this delivery the word existed only in the candidate layer; no part of the product could carry it, and the only way to say it was to remove the number, which makes a part of the product fall back to a default (1 for a primary muscle, 0.5 for a listed secondary) and so invent a number again.

## A2. The five things a muscle can be in an exercise

| State | Meaning | Counts in the volume |
|---|---|---|
| Direct work | the muscle is a primary of the exercise and the model credits it | yes (sets x credit) |
| Credited secondary | the muscle is not a primary and the model credits a fraction | yes (sets x credit) |
| Takes part, magnitude not estimated | it participates, nobody can say how much | **no** (reported apart, as sets of exposure) |
| Participation unknown | nobody evaluated the relation | no, and nothing is claimed |
| Explicitly zero | someone evaluated it and it does not count | no |

The last two were already distinguishable. Absence of evidence is never absence: "unknown" is not turned into zero, and "takes part without a number" is not turned into a default.

## A3. What the user and the app gain

* Every part of the product that reads the volume (the plan generator, the weekly targets, the adaptation from feedback, the recovery advice, the load statistics, the mapping from the catalogue and the keeper of the catalogue values) now reads the new state the same way: it counts nothing and does not invent a number. Today none of them is fed the state, so nothing changes; the change is that the day a configuration states it, no part has to be rewritten, and none can disagree with another.
* The volume of a muscle can now be shown in parts: direct sets, credited secondary volume, total equivalent, and the sets that take part with no estimable magnitude, with the exercise responsible for each.
* A change of the plan (a swap, an edit, a regeneration) can be described by what really moved, using the plan as it was recorded before and after, and by **who** made it. A user's swap is never described as the engine's choice and the substitute is never credited with what the original exercise gave: it brings its own relations.

## A4. What did not change (on purpose)

* No coefficient, no weekly target, no priority, no selection rule, no strength priority and no lift specificity changed. No plan changed (148 of 148 identical to before when the state is absent).
* The state is **not** switched on for the 51 relations (in 46 exercises) that the candidate model says have no estimable magnitude. That is the transition from the historical policy to the destination policy (T1 to T7 below); it needs an owner decision and an activation that this delivery does not make.
* The biceps and triceps credits are not changed (section A7).

## A5. Biceps and triceps (summary; the technical detail is in B8)

Most of the biceps and triceps volume of the plans is credited secondary work (65 % and 74 % over the 148 scenarios). The credit is 0.5 in every family. The evidence supports 0.5 for rows, does not allow generalising the pulldown trial to the whole pulldown family, and gives no reason to change the triceps in presses. **Decision: nothing changes**; the number stays provisional, and the plan generator now has the tools to show the part that is direct and the part that is credited.

## A6. What the user is asked to decide

See B12 (open decisions D-127 to D-132). None blocks anything that is built.

---

# Level B. Technical

## B1. Starting state and dependencies

| Item | State |
|---|---|
| `origin/main` | `6f30fdd1` (unchanged) |
| Stack | #436 to #446 open, each based on the previous; this delivery is a new pull request **on top of #446** (`feature/evidence-priority-research-11`). It needs `src/Trazo.Training/Calibration/` and the test fixtures (`ManifestFixture`, `ProposalEvaluationV10..V12`, `TransitionAssessment`) |
| #447 (Premium explanations, design) | based on `main`, docs only; **not** a dependency (no code, no contract in it); its vocabulary (author engine / user / administrator, `supersedes`) is reused by name |
| #409 | untouched |

## B2. The volume model

One definition exists and is unchanged: `TrainingStimulus` (`Of`, `Read`, `Volume`, `ByName`, `Parse`). This delivery adds one input to it and one reading on top of it.

```
muscle x exercise appearance  ->  exactly one kind
  Direct                    primary of the exercise and the model credits it    credit = coefficient
  Secondary                 not a primary and the model credits a fraction        credit = coefficient
  ParticipatesNotEstimated  listed in ParticipatingWithoutMagnitude               credit = none (never a number)
  (nothing)                 stated zero, not evaluated, or not related            not work
```

* `RelationState` gets a fourth value, `ParticipatesMagnitudeNotEstimated` (`MuscleContribution.cs`).
* `TrainingExercisePrescription` and `TrainingExerciseCandidate` get one optional, trailing, null-by-default field, `ParticipatingWithoutMagnitude` (list of muscles). It is written to the stored JSON **only when present** (`JsonIgnore(WhenWritingNull)`), so every stored prescription is byte-identical to before. It is copied wherever `MuscleContributions` is copied (generator x2, need slots, quality analyzer, user adjustments, plan service x2) and by the swap adjuster, which **removes** it from the slot and writes the replacement's own (nothing of the original travels with the slot).
* `TrainingStimulus.Of/Read/ByName` take an optional parameter with the muscles in that state: such a muscle gets **no fallback from the lists** and counts nothing; `Read` returns the new state. A number the same set states for the same muscle still wins, and a **validator rule** (`TrainingPrescriptionValidator`) rejects the contradiction ("a muscle cannot take part without an estimated magnitude and have a stated coefficient").
* The selection fingerprint hashes the field **only when it is non-empty**, so the fingerprint of every catalogue without the state is the one it always had. The engine version is **not** bumped: the stored or shown behaviour of every existing plan is unchanged and no configuration in force states the field (policy of `engine-versioning.md`: a minor bump is for a change in what is stored, shown or rewritten; the golden of the classical plans is unchanged and its test passes).

### The breakdown (`TrainingVolumeBreakdown`, `src/Trazo.Training/Engine/`)

Per muscle: `DirectSets`, `DirectCredited`, `SecondarySets`, `SecondaryCredited`, `SetsParticipatingNotEstimated`, `TotalEquivalent = DirectCredited + SecondaryCredited`, `SecondaryShare`, and a list of sources (exercise, kind, contribution, sets, credited). Rules:

* **Aggregation** is over the exercises it is given (a session, a week, a block: the caller chooses). An exercise that appears in several sessions is one source with the sum of its sets. A set is never counted twice in one category, and an appearance and a muscle have exactly one kind.
* `TotalEquivalent` equals `TrainingStimulus.Volume` for every muscle of every plan (invariant checked over all 148 scenarios x 5 variants: 0 mismatches).
* Sets that take part without a magnitude are reported **beside** the volume (`SetsParticipatingNotEstimated`) and are never added to it; no arbitrary quantity is assigned and unknown is not summed as zero.
* `DirectSets` are sets, `DirectCredited` is sets x credit (they differ when a primary has a credit below 1). `TrainingProgramVolumeAllocator.CalculatePrimaryVolume` was aligned: it leaves out a primary that takes part with no magnitude (it counted whole sets).

## B3. The eight consumers: audit (the ten questions)

Q1 information received; Q2 meaning of a positive value; Q3 zero; Q4 missing relation; Q5 unknown; Q6 direct vs secondary; Q7 admits "takes part, no magnitude"; Q8 if the provisional number is removed; Q9 historical compatibility; Q10 information kept to explain.

| # | Consumer | Q1 receives | Q2 positive | Q3 zero | Q4 missing | Q5 unknown | Q6 direct / secondary | Q7 now | Q8 remove the number | Q9 history | Q10 explains |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | `TrainingProgramGenerator` (selection, series) | candidate with primary/secondary lists, stated numbers and (new) the state | credited sets of the exercise for the muscle | stated zero: counts nothing, evaluated | falls to the list default (1 / 0.5) **unless the state says otherwise** | not stated = list default; no claim | primary vs credited secondary is the list role; both counted by one funnel | **reads it** (148 plans, same as the numberless catalogue) | with the state: nothing counted and no default; without: default **reinvents a number** (the F12.18 gap, now closed) | stored prescriptions unchanged | the prescription carries numbers and, new, the state |
| 2 | need slots | `candidate.Contributions()` | same | same | same | same | same | **reads it** | same | same | same |
| 3 | `TrainingProgramVolumeAllocator` | prescriptions | effective volume = Sigma sets x credit; primary volume = whole sets of primaries | counts nothing | not counted | not counted | primary volume vs effective volume are two readings; primary now skips the state | **reads it** | same | historical plans: volume recomputed from the stored contributions | targets and deficits by muscle |
| 4 | `TrainingMuscleFeedbackMapper` | stored JSON, read by hand | same | same | list default | list default | via `TrainingStimulus.Of` | **was not reading it (gap found and fixed here)**; now reads `participatingWithoutMagnitude` | same | old JSON has no field: as before | planned effective sets per muscle |
| 5 | `RecoveryAdvisor` | `RecoveryExercise` / `RecoveryPlannedExercise` (new optional field) | effective sets that load the muscle | counts nothing | list default | list default | via `ByName` | **reads it** (sets with no magnitude neither tire the muscle nor limit a session) | same | old records: field absent | reasons name the limiting muscle |
| 6 | `LoadMetrics` / `ProgressCalculator` | `DoseExercise` (new optional field) | dose per muscle | nothing | list default | list default | via `ByName` | **reads it** | same | old records unchanged | the dose table |
| 7 | `ExerciseCandidateMapper` | catalogue row + the configuration's `IMuscleContributionProvider` | passes the numbers | passes zeros | n/a | n/a | n/a | **carries the state** from the provider (new default interface method, empty today) | n/a | no provider in force states any | none |
| 8 | `ExerciseContributionKeeper` | stored and requested metadata | keeps the stored numbers | keeps zeros | defaults 1.0 / 0.5 for listed muscles | same | n/a | **writes no number for a muscle named as without magnitude** (optional parameter) | the default **would have reinvented it** | stored rows unchanged | none |

**Answer to "which are ready for a future C -> B":** all eight read the state in a behavioural test (section 7 of `EVALUATION-V13.txt`; this replaces the text search for the word "MagnitudeResolution" that F12.18 used and that could not tell a consumer that handles the state from one that mentions it). What is **not** ready is outside the consumers: nothing can store the state (T2, T7 below) and the statistics do not yet show it.

## B4. Authorship, traceability and before/after

* `VolumeChange.Between(before, after, author, replacedBy)` (pure, in `Trazo.Training`) gives, per muscle, the change of direct sets, credited direct, credited secondary, total equivalent, sets without magnitude, and per responsible exercise: `Added`, `Removed`, `SetsChanged`, `ContributionChanged`, `SetsAndContributionChanged`, `Replaced` (with `ReplacedExerciseId`). Selection change (an exercise appears or disappears), set change, contribution change and credited-volume change are therefore separate fields. The parts sum to the change of the muscle (proved on 146 real swaps).
* `PrescriptionVolumeChange.Of(changesJson | SessionChange[], author)` (Application) reads the **exact prescriptions the operation recorded** (`PrescriptionChangeTrace` schema 2: before/after JSON per session) with `PrescriptionJson.Read` and labels replacements through the stored `swappedFromExerciseId`. It never uses today's catalogue or configuration: each exercise carries its own relations, so a record keeps its meaning when a new configuration is activated (the F10 principle).
* The **author** is the stored `Source` of the adaptation row (`engine` / `user` / `admin`, the strings of `PrescriptionSources`; a test keeps them equal). A row without a source gives `null`, never a guess. The figures do not depend on the author (146 of 146 swaps give identical figures when labelled `user` or `engine`).
* **Cases**: an automatic swap keeps `engine`; a user swap keeps `user` and does not inherit the original exercise's explanation or state (the adjuster removes the original's state; the replacement has its own relations; 0 of 146 inherited a state); a durable adjustment re-applied is read as the same before/after of the session it rewrote; a regenerated session is a new "after" with a new author and the original trace stays immutable (`plan-customisation.md`); a created or removed session is read as having no exercises on the missing side; a change of load or progression is not a volume change (it does not enter the breakdown).
* **Not done here** (it belongs to F13.3, #447): the persisted decision record with `supersedes`, the explanation texts, and the Free/Premium gating. `VolumeChange` gives that delivery the numbers; it does not store anything.

## B5. Historical compatibility

* Old prescriptions have no field and read as before (test: serialised JSON of a plan without the state contains no `participatingWithoutMagnitude`; reading it gives the same contributions).
* A new configuration cannot change the meaning of an old record because the breakdown and the change are computed from the stored prescription, not from the active configuration.
* The mapper reads the state from the configuration of the snapshot in force; the legacy providers (`CatalogFactsProvider`) answer none.

## B6. Scenarios and results

Report: `docs/decimal-contributions/proposal/EVALUATION-V13.txt` (deterministic; the same bytes in two processes, with invariant globalization, and under culture es-ES). The 134 scenarios of the sequential battery are kept (their results stay in `EVALUATION-V12.txt`, unchanged) plus 14 new ones: multi-joint only (4), abundant arm isolation (2), uneven goals (2), limited material (2), deltoid emphasis, where the no-magnitude relations concentrate (2), mixed beginner (2).

Variants: **A** current numbers; **C** transition (A's numbers with the relations marked as fallback: A's plans by construction); **B by removal** (F12.18's way); **B by state** (this delivery: the number absent and the state present); **D** the pulldown biceps credit at the ratio of its trial (1.0), a candidate under review, not adopted.

| Result over 148 scenarios | Value |
|---|---|
| A, C: plans that differ from A | 0 / 0 |
| B by removal: plans / selections that differ, exercises added / removed | 104 / 98, 62 / 103 |
| **B by state equals B by removal** | 148 of 148 identical |
| D: plans that differ | 17 (8 selections, 3 exercises removed, none added) |
| Technical errors | 0 |
| Breakdown total different from the engine's volume | 0 in every variant |
| Sets taking part with no magnitude carried by B by state | 13,048 (summed over the plans: exposure, not volume) |
| Swaps through the real adjuster | 146 made, 0 without a valid replacement; before/after reconciles 146 of 146; replacement labelled 146 of 146; inherited state 0; arm-muscle changes 110, of which 85 move credit only (no direct set added or removed) |
| Regeneration | 148 of 148 identical on a second generation |

Reading: the 51 relations without a magnitude concentrate in deltoids (36) and upper back (8); B changes plans because it removes numbers, and **now that is the same whether it is said by removal or by state**. A lower total in B (deltoids 39.73 -> 37.69 per plan over all weeks) is not a loss and a higher one is not a gain: it is a different statement about what is counted. Arms in the new families: with multi-joint work only, 4 of 4 plans have no direct arm set and the arms receive 25.0 (biceps) and 30.5 (triceps) credited secondary volume; with abundant isolation the direct sets are 33 and 21 and the credited secondary 26 and 36.

## B7. T1 to T7 (state today, from `EVALUATION-V13.txt` section 8)

| | Criterion | State | Evidence and what is missing |
|---|---|---|---|
| T1 | every consumer admits the state | **Ready** | behavioural contract, eight of eight (F12.18: not ready, because it was measured by text search and two real gaps existed: the feedback mapper and the allocator's primary volume; both fixed here) |
| T2 | statistics distinguish observed, estimated, inherited and not estimable values | NotReady | the state is accepted and counts nothing, but the statistics screens show one number per muscle; showing the parts needs the breakdown in the API and the apps (not done) |
| T3 | the historical projection is reproducible | Ready | the adapter returns the numeric set hash |
| T4 | biceps and triceps targets recalibrated and evaluated | NotReady | evaluated (B8) and **not recalibrated**: no evidence allows it |
| T5 | compatibility with historical configurations tested | Ready | |
| T6 | complete comparison exists | Ready | `EVALUATION-V12.txt` and `EVALUATION-V13.txt` |
| T7 | reversible and traceable | NotReady | the change is additive and null by default (reversible by not stating it) and the before/after is recorded, but there is no activation mechanism: stating the state in a configuration needs a new schema for the numeric set or a companion read by the engine, which is a decision for the owner (D-129) |

Transition complete: **false**. C stays the policy and has **no expiry**: it is not removed while T2, T4 and T7 are open, and B is not forced.

## B8. Biceps and triceps: secondary credit, family by family

Sources: the registry at version 10 and the F12.18 comparison; this round did not add literature, because nothing in the existing evidence changes a decision and a decision to change a value requires data that does not exist. Evidence kinds are kept apart: **participation** (the muscle takes part: certain in all the cases below), **relative magnitude** (how much against the curl), **longitudinal hypertrophy** (the only evidence that supports a magnitude), **biomechanical** (supports participation, not magnitude), **EMG** (supports participation, not magnitude), **reasoned inference**.

| Family | Evidence | Decision |
|---|---|---|
| Horizontal rows (biceps) | one longitudinal trial: the one-arm dumbbell row grew the elbow flexors about half as much as the curl (ratio 0.47, inside 0.3-0.9, 10 untrained men, 8 weeks). 1 of 15 row relations rests on it; the rest are extrapolated | **keep 0.5, provisional**; the evidence is for the one-arm row and is extended by inheritance, which the report keeps visible |
| Vertical pulldowns (biceps) | one longitudinal trial: the wide-grip pulldown grew the elbow flexors as much as the curl (ratio about 1.05, outside the range, 29 untrained men, 10 weeks, whole-group endpoint). 1 of 9 relations rests on it | **keep 0.5, provisional; do not generalise to the family; do not lower it either**. Variant D (1.0) changes 17 plans and is a candidate for review when a second comparison exists |
| Pull-ups and chin-ups | no direct comparison; grip and elbow-flexor demand are biomechanical arguments | **keep 0.5, provisional**; no coefficient above 0.5 without a trial |
| Grips (supinated vs pronated) | biomechanical and EMG: the biceps participate more when supinated; no longitudinal comparison | **no value change**; participation is the same, magnitude unestimated by grip |
| Back work vs elbow-flexor stimulus | the credit measures the elbow flexor stimulus of a back exercise, not its back stimulus | kept as such; the breakdown keeps the two apart per muscle |
| Bench, incline, vertical press (triceps) | one trial shows the bench press grows the triceps; none compares it with an extension at matched sets | **keep as is, provisional**; no reason to change the triceps in presses |
| Dips (triceps) | no longitudinal comparison; the joint function (elbow extension against load) is a reasoned inference | **keep, provisional** |
| Joint functions and patterns | elbow flexion / extension against load as a function, not a coefficient | no change |

No value is changed to make the volume "look intuitive", no tenth is added, and no study ratio is turned into a universal coefficient. What changes is that the volume of the arms **can now be read in parts** (B2) and that **targets written for direct sets are visible when they are met with credit**: in the 148 scenarios 64.9 % (biceps) and 73.9 % (triceps) of the credited volume is secondary; 62 and 69 of the plans have no direct biceps / triceps set (V12 measured 64 % / 81 % and 127 of 268 on its own 134).

## B9. Priorities and P2-candidate-2

Unchanged. P2-candidate-2 stays a candidate (11 High relations with insufficient evidence capped to Medium; High 47 -> 36), not active. Participation, magnitude, intrinsic potential, programmatic need and selection priority are still separate fields; the 36 High relations are not turned into priorities. No reference is approved (the register `REFERENCE-APPROVALS.tsv` is still empty and needs the F12.18 protocol and an explicit owner approval). Strength priorities, lift specificity and the selection rules are not touched: the new field is not read by any of them. The selection fingerprint is the same as before for every catalogue without the state and differs when it is present (tested).

## B10. Tests

* `tests/Trazo.UnitTests/Training/VolumeSemanticsTests.cs` (16 tests): the states are different statements (not zero, not unevaluated, not an invented number); the state removes only what it names; a stated number wins and the validator reports the contradiction; direct and secondary never mixed; the total equals the engine's volume on 12 real generated plans; sets without magnitude are exposure, not volume; one source per exercise; swap, sets change, relation change and `null` author; author strings equal the stored ones; the real adjuster does not carry a state to the replacement and the recorded volume change matches; created and removed sessions; old JSON byte-identical and the state round-trips; the fingerprint; Recovery, Load and Progress; the keeper; the mapper and the legacy providers.
* `tests/Trazo.UnitTests/EngineConfig/DecimalContributions/ThirteenthRoundTests.cs` + `ProposalEvaluationV13.cs`: the report is deterministic, culture-independent and equal to the committed file; its invariants are asserted (breakdown equals volume in every variant, B by state equals B by removal, 8 of 8 consumers, T1 ready, transition not complete, swaps reconcile, no inherited state).
* Updated: `SelectionTraceContractTests` (the candidate list now has the new field; the fingerprint hashes it when present).
* Run (related suites, 965 selected tests; the two failures found were a contract test that lists the candidate fields and an index in this round's own test, both fixed and re-run green): this round's tests, `TenthRound/EleventhRound/TwelfthRound`, golden plans, selection, `PrescriptionChangeTrace`, recovery, load metrics, swap, contribution, fingerprint, calibration. The full solution builds. The complete suite runs in CI.

## B11. Limitations that remain

1. No configuration states the state; the 51 candidate relations are not switched on (T7, D-129).
2. The statistics screens do not show the parts (T2).
3. The breakdown is computed from prescriptions; the **performed** volume (from logged sets) is not broken down by kind yet.
4. `VolumeChange` is computed on demand from recorded before/after; there is no persisted decision record or `supersedes` pointer (F13.3, #447).
5. A primary with a coefficient below 1 counts its whole sets in `CalculatePrimaryVolume` (as before); only the new state is excluded. Aligning that reading with `DirectSets` would change plans and is not done.
6. The evidence for the arm families is the registry at version 10; no new study was added.

## B12. Decisions and open decisions

| Id | Decision | Reason |
|---|---|---|
| D-127 | The relation state "takes part, magnitude not estimated" is carried by the product as a separate optional list on the prescription and the candidate, never as a number, a zero or a default. Absent means as before | a number would be invented; a zero would claim an evaluation; a removal falls to the list default |
| D-128 | The breakdown has direct sets, credited secondary volume and total equivalent; the total equals `TrainingStimulus.Volume`; exposure without magnitude is reported beside, never added; no new coefficient | one definition of volume; the sum is a convention, not a measurement |
| D-129 (open) | How a configuration will state the state (a companion read by the engine, or a new schema of the numeric set). Not decided; nothing depends on it today | it decides T7 and needs the owner |
| D-130 | A change of volume is read from the prescriptions the operation recorded, with the stored author; the substitute never inherits the state or the explanation of the original | the F10 principle; a record keeps its meaning |
| D-131 | The biceps and triceps credits stay as they are (rows 0.5, pulldowns 0.5 provisional and not generalised, triceps in presses unchanged); the pulldown credit stays a candidate for review | no evidence allows a change |
| D-132 (open) | Whether the statistics should show the parts (direct, credited secondary, not estimated) and in which unit the arm targets are read | it changes what the user sees |

## B13. Next delivery recommended

(1) The owner decides D-129 and D-132. (2) Expose the breakdown in the plan and statistics responses and the apps (T2), with the Android minimum / recommended versions untouched. (3) Break down the performed volume. (4) F13.3 persists the decision record using `VolumeChange`. (5) Only then, with T1 to T7 ready and the owner's explicit decision, move from policy C to B.

# F12.20: where the "participates, magnitude not estimated" state is declared, how volume is shown, and the volume that was really performed

Status: delivered on top of F12.19, **not activated**. No configuration in force declares anything yet; the historical policy (C) is still the policy; no coefficient was changed; nothing was merged, deployed, published, sealed or activated. Decisions D-134 to D-141 (see B10).

This document has two levels. **Level A** is for anyone who needs to know what the change means. **Level B** is for the developer who has to maintain it.

---

# Level A. Functional

## A1. What was open

F12.19 taught the engine a new answer, "this muscle takes part in the exercise, but we have no reliable number for how much", and made every part of the app that adds up volume understand it. But the answer could only be given in code: no stored configuration could say it, and the statistics screens and the history of what the person really trained still knew only numbers.

## A2. D-129: where the answer is written down

A configuration now states, for each muscle of each exercise, one of these, and **only** one:

| What the configuration says | Meaning | What the app counts |
|---|---|---|
| a number (for example 1, 0.5) | the muscle was evaluated and the number is its share of a set | that number |
| the number 0 | the muscle was evaluated and does not count | nothing |
| "does not participate" | the muscle was evaluated and takes no part (written as a statement, not a number) | nothing (read as a zero) |
| "participates, magnitude not estimated" | it takes part and there is no reliable magnitude | nothing: no number is invented |
| "participation unknown" | it is not known whether it takes part | nothing: not a zero, no default |
| nothing at all | nobody said anything about it | the lists of the exercise decide, as always |

Three rules protect the meaning:

1. **The absence of a statement never becomes a statement.** A missing row is not a zero, not "participates" and not "unknown".
2. **A muscle cannot have a number and a statement at once.** The configuration is refused if it does; nothing chooses between them.
3. **What the app does not understand makes the configuration fail.** It is never ignored, repaired or replaced by something nearby.

Where it lives: the **scientific reason** for a statement lives in the companion of the configuration (the document that says, for each relation, what the muscle does and how far the magnitude is established). The **engine reads** a short list of statements stored with the numbers. The two must tell the same story, relation by relation, and the reader checks that. A configuration that makes statements must name its companion.

Valid and invalid examples:

* Valid: the plank's abdominals "participate, magnitude not estimated" and the row has no number for them.
* Invalid: the plank's abdominals have the number 1 **and** "participates, magnitude not estimated".
* Invalid: the spelling "participates" (only the three exact spellings exist).
* Invalid: a configuration without a companion that states "participation unknown".
* Valid and unchanged: a configuration with no statements at all. It is read, hashed and counted exactly as before.

## A3. D-132: how volume is shown

The volume of a muscle is shown in parts, never as one undifferentiated number:

* **Direct sets**: sets of exercises that have the muscle as their main muscle.
* **Credited secondary volume**: the fraction of a set that the model credits when the muscle helps in another exercise.
* **Total equivalent volume**: direct plus credited secondary. This is the only figure that has always been called "effective volume".
* **Participation without a magnitude** and **participation unknown**: sets in which the muscle is in play but the model cannot turn that into volume. They are shown beside the volume and are **never added** to it and never shown as zero.

**What one unit of equivalent volume means.** It is a counting unit of the training model: one set that fully counts for a muscle is one unit; a set that counts one half is half a unit. It is **not** a percentage of muscle growth and **not** a measurement of anything the body received. Two plans can be compared with it because both use the same counting rule; it says nothing about how much a person will grow.

Biceps and triceps: units and targets are exactly the historical ones. Nothing was recalibrated. A secondary credit of 0.5 is a convention that the evidence supports for rows and does not support generalising or changing; it says nothing about how much the arm really works in a given exercise. The limits of using 0.5 are listed in B7.

## A4. What the person gets

* The progress screens can now say how much of a muscle's work was direct, how much credited, and how much is exposure the model cannot count.
* A workout that was really done can be read for its own volume (what was done, not what was planned). If the person swapped an exercise, the work is credited to the exercise they did; if the log cannot tell whether a change was theirs or the plan's, it says nothing about who made it.

## A5. What did not change

Plans, volumes, priorities, coefficients and the numbers on the screens are exactly the same today. No configuration states anything, so every new field is empty and the responses look as they did.

## A6. What is still open

* The Android app does not show the parts yet (it was not touched: its minimum and recommended versions are unchanged).
* The performed volume is available as a calculation, not yet as a screen or an endpoint.
* The leaving of the historical policy (C) needs the owner's decision; see B8 and B9.

---

# Level B. Technical

## B1. Starting point

`origin/main` 6f30fdd1 (unchanged). Stacked on #448 (`feature/evidence-priority-research-12`, e413703), which holds the state and the prescription breakdown. #447 (documentation, based on `main`) is not a code dependency and was not touched. Branch of this delivery: `feature/evidence-priority-research-13`.

## B2. The declaration (D-129)

**Where.** `ContributionSetContent` (`src/Trazo.Application/EngineConfig/EngineCanonical.cs`) gains an optional `States`: exercise to muscle to `ContributionDeclaration` (`NotParticipating`, `ParticipatesMagnitudeNotEstimated`, `ParticipationUnknown`). It is the one component the engine reads, so it is where the engine-visible declaration has to be. The companion (`RelationEstimateSet`) stays the scientific source; `Trazo.Training/Calibration` stays inert (no file outside it references it): the two vocabularies are kept equal by a test (`DeclaredStates` against `ContributionDeclarations`) because the layers may not reference each other.

**The five answers and the absence of one** are distinguished as in A2. For the engine: a number or an explicit zero is `StatedPositive` / `StatedZero`; "does not participate" is returned by `SealedContributionProvider.Contributions` as an explicit zero (it is an evaluated absence, and no consumer needs another channel for it); "participates, magnitude not estimated" and "participation unknown" are never in `Contributions` and are answered by `ParticipatingWithoutMagnitude(id)` and `ParticipationUnknown(id)` of `IMuscleContributionProvider`. They travel on the candidate and the stored prescription (`ParticipatingWithoutMagnitude`, `ParticipationUnknown`, both null and not written when empty), through `TrainingStimulus.Of/Read/ByName`, which give them no list default and count nothing. `RelationState` gains `ParticipationUnknown`.

**Canonical text, hash.** The `states` section is written only when at least one muscle is declared, with keys in ordinal order and the exact spellings `notParticipating`, `participatesMagnitudeNotEstimated`, `participationUnknown`. A set without declarations has the text and the hash it always had (pinned by a test with a literal expected text). Declarations are part of the identity: changing one changes the hash; reordering keys does not.

**Versioning and compatibility.** No schema number changes: the manifest schemas stay 1 and 2. The compatibility rule is carried by the reader: a set that declares may only be named by a manifest that names a companion (code M17). A manifest of schema 1, or of schema 2 without a companion, reads exactly as before when the set declares nothing.

**Validation (set).** `EngineConfigValidator.ContributionSet`: V-C18 content the reader does not know (unknown section, spelling outside the vocabulary, a non-text declaration; the validation stops there, it does not continue with half a set); V-C19 a muscle with a number and a declaration; V-C02/V-C03 unknown exercise or group in the declarations; V-C13 an active exercise needs a row or a declaration; V-C16 a numeric row of the parent may become a declaration but not just disappear; V-C21 a declaration of the parent may become a number but not just disappear.

**Validation (integrated reading).** `IntegratedConfigReader`: M17 (above); M18 spelling; M19 number plus declaration; M14 (extended) the declaration must be the one the companion's relation projects to (`DeclaredStates.For`: a relation with no magnitude projects to `notParticipating` if the muscle is not involved, `participationUnknown` if participation is unknown, `participatesMagnitudeNotEstimated` if the resolution is participation-only; a relation with a magnitude projects to none) and every declaration must have a relation in the companion; **M20 (warning)**: a relation the companion cannot give a number has neither a number nor a declaration in the numeric set, so an engine that reads only the set would apply the defaults of the lists. M20 is a warning on purpose (policy C keeps the number as an explicit fallback); zero of them is a condition to leave C. The reader fails closed (a failed reading exposes no component).

**Readiness.** `EngineReadiness` counts an exercise that has only declarations as known (it used to compare only the numeric keys).

## B3. The volume contract (D-132)

One representation, three places:

| Place | Type | Parts |
|---|---|---|
| prescribed (plan, session) | `MuscleVolume` (F12.19), now with `SetsParticipationUnknown` | direct sets and credited, secondary sets and credited, sets participating not estimated, sets participation unknown, total equivalent, sources |
| statistics (weekly) | `MuscleVolumeView` | `SetsByWeek` (total equivalent), `DirectSetsByWeek` (direct credited), **new** `NotEstimatedSetsByWeek`, `UnknownSetsByWeek`; secondary credited = total minus direct, as before |
| dose / next session | `MuscleDoseView` | `Sets`, `DirectSets`, `IndirectSets`, **new** `NotEstimatedSets`, `UnknownSets` |
| performed (one workout) | `PerformedMuscleVolume` | same parts with decimal sets (effective sets) |

Rules: the participation parts are **not** in the total; they are exposure in sets. A source (`VolumeSource` / `PerformedVolumeSource`) has exactly one kind for one exercise and one muscle (Direct, Secondary, ParticipatesNotEstimated, ParticipationUnknown), so nothing is counted twice. A muscle that only has uncounted exposure is listed with zero counted sets (it was worked in a way the model cannot count; hiding it would read as "not worked").

**Absence and null policy for new fields.** The new response fields are nullable: `null` (or an absent array) means "none", never "zero". A muscle with nothing of the kind has `notEstimatedSetsByWeek: null`, not an array of zeros. A record without declarations serialises with the new fields null, so a client that ignores unknown properties reads it as before. This was checked against the real serialisation (web defaults).

## B4. The road of the data (T2)

Stored configuration (`states`) -> `ContributionSetContent.Parse` (closed) -> `EngineConfigValidator` -> `SealedContributionProvider` (`Contributions` / `ParticipatingWithoutMagnitude` / `ParticipationUnknown`) -> `ExerciseCandidateMapper` (candidate) -> generator and `TrainingExercisePrescription` (`PrescriptionJson`, stored) -> consumers -> `ProgressCalculator` / `LoadMetrics` -> response. Each hop has a test (`PerformedVolumeTests.ADeclarationTravelsFromTheStoredSetToTheResponse...`), which ends by serialising the real `ProgressView`.

Consumers (the eight of F12.19, plus the ones found this time):

| Consumer | State on input | What was missing and is now done |
|---|---|---|
| generator selection / series, need slots, quality analyser | candidate carries both lists | the second list (`ParticipationUnknown`) added to every copy site; fingerprint hashes both only when present |
| volume allocator | `CalculatePrimaryVolume` skips both | extended to unknown |
| feedback mapper | reads the stored JSON by hand | reads `participationUnknown` too |
| recovery (`RecoveryAdvisor`) | takes the exclusion list | **the callers in `TrainingPlanService` never passed it** (planned and performed exposure, both): now passed (both states, they only exclude) |
| statistics / progress (`ProgressCalculator`, block summaries) | info per workout resolved by the workout's own configuration | **the callers never passed the state**: now passed from the provider of the record, and the response carries the parts |
| rolling dose (`RollingLoadAsync`), offline functional check | catalogue-based | state passed from the provider / candidate |
| prescription adjuster (swap) | removes the original's state | also removes and rewrites `participationUnknown` from the replacement |
| contribution keeper | writes catalogue numbers | unchanged (unknown muscles are not numbers); it keeps the explicit list for the state of F12.19 |

The two caller gaps (recovery and statistics) are the reason T2 is not "DTOs added": with a configuration that declared the state, those consumers would have applied the default of the lists silently. They could not be seen from the consumer's own code.

Not changed: Android (no contract the app breaks, since the fields are additive and nullable; displaying them is app work), the endpoints (the response types are the same types).

## B5. The volume that was performed (T4)

`PerformedVolume.Of(sets, prescribed, facts, swapAuthors)` (`src/Trazo.Application/Planning/PerformedVolume.cs`) is pure and read-only.

**What the persistence holds** (`WorkoutLog`, `WorkoutSetLog`): the exercise id of each set **as it was performed** (a swap or an addition shows as the exercise that was done), set number, segment index, completed, skipped reason; the stamp of the configuration of the block (`EngineConfigId`) and the time of the workout, which resolve the facts of the exercise per record (F10); the planned session with its prescription JSON (prescribed sets, `swappedFromExerciseId`); the plan adaptations with `Source` and the before/after trace (who changed the prescription before the workout).

**What can be computed with guarantees now:**

* sets done per exercise with the counting rule of the application (`LoggedSets.EffectiveCount`: a completed main set is 1, a completed segment adds a fixed fraction);
* the volume per muscle in the parts of B3, credited to the exercise actually done, with the facts of the configuration of the record;
* prescribed against completed per exercise (`AsPrescribed`, `Partial`, `NotPerformed`, `NotInPrescription`), including sets not completed and added;
* the replaced exercise, when the stored prescription says it (`swappedFromExerciseId`), and its author only when the caller reads it from the stored trace (`PlanAdaptation.Source`); it is `null` otherwise, never "engine" by default;
* exercises the configuration of the record does not know: reported as uncovered with their sets and credited to nothing (unknown, never zero);
* determinism: the same report whatever the order of the input and the case of the identifiers (a test serialises both).

**What cannot be known, and is shown as uncertainty:**

* **Which slot a set belongs to** when the prescription holds the same exercise twice: the log has no slot id and the counting rule groups by (exercise, set number), so the second slot's sets can merge into the first's. The row is flagged (`AmbiguousSetNumbers`) and the figure is the application's own, not corrected.
* **Who chose a swap made while logging**: an exercise performed and not prescribed is `NotInPrescription`; the log does not say whether it replaced something.
* **Partially completed sets** are exactly the ones the log marks not completed; there is no fraction of a set.
* **Old records without a stamp and without a configuration valid at that time** resolve to no facts: everything in them is uncovered.

**Minimum change that would remove the first two limits** (not made, no migration was created): a slot identifier on the set row (`PlannedExerciseSlot`) and the id of the exercise the set replaced when it is swapped while logging. Both are additive and nullable. They belong with the F13.3 record of decisions and authorship, which this delivery does not duplicate.

**Exposure.** The service is a calculation: the endpoint and the screen are product decisions (where to show it, for which window) and need the Android work above; they are not part of this delivery.

## B6. Prescribed and performed volume compatibility

Same vocabulary (`VolumeWorkKind`), same counting (`TrainingStimulus` through `Read`/`Of`), same exclusion of the participation parts from the total, same biceps and triceps units. The only difference is that performed sets are decimal (effective sets). A test checks that, for the same sets, every muscle's total, direct credited and not-estimated exposure equal the figures of `LoadMetrics` (the figures the statistics screens already give).

## B7. Biceps and triceps: units and the limits of 0.5

Units and targets are the historical ones; nothing is reinterpreted retroactively; no secondary credit is turned into direct. Limits of a credit of 0.5 that a later study would have to settle (none is decided here):

1. it is one value for every secondary exercise of the muscle (rows, pulldowns, presses, dips), while the evidence about relative magnitude is not the same in each family;
2. it is a **share of a set**, a counting convention, not an activation or a growth estimate;
3. the same 0.5 serves the weekly total and the sets-per-muscle ceiling the planner applies, so changing it changes plans, not only the display;
4. it cannot be compared across muscles as a measure of stimulus: it is a convention, the same one for all;
5. the arm targets were set against numbers that already include it, so recalibrating the credit without recalibrating the targets would silently change what a target asks.

Decisions that would need a study first: whether pulldowns deserve a family-specific credit (one trial, not generalised), whether the credit should depend on the grip, and whether the arm targets should be expressed in direct sets plus credited volume separately. None is made.

## B8. T1 to T7 and the conditions of the transition

The seven criteria of `ReferenceProtocol` keep their definition. **The numbering of the F12.20 request does not match it:** in the protocol T2 is "statistics distinguish observed, estimated, inherited and not estimable values", T4 is "biceps and triceps targets recalibrated and evaluated" and T7 is "reversible and traceable". The performed volume is therefore not a protocol criterion by itself; it is a condition of the transition (C4 below) and part of what T2 needs to be complete.

| | Criterion | State | Guarantees | Evidence | Consumers | Not covered | Test that would close it |
|---|---|---|---|---|---|---|---|
| T1 | every consumer admits the state | **Met with evidence** | no consumer reads a missing number as zero or as a default | `PerformedVolumeTests` (the whole road), F12.19 contract, caller gaps closed | generator, slots, quality, allocator, feedback, recovery, statistics, dose, adjuster, keeper | the Android app's own displays (not touched) | an app-side contract test when the app shows the parts |
| T2 | statistics distinguish value kinds | **Partially met** | the response separates direct, credited secondary, not estimable and unknown; null policy defined | serialised `ProgressView` test | statistics, dose | **inherited** values (which numbers are historical fallback) are not marked; the apps do not show the parts | a marker per muscle of how much of its volume rests on a fallback number, plus the app showing the parts |
| T3 | historical projection reproducible | **Met with evidence** | the adapter returns the numeric set hash; a set without declarations has its old text and hash | literal-text hash test, F12.18 | n/a | none | n/a |
| T4 | biceps and triceps targets recalibrated and evaluated | **Pending, blocked by a decision** | evaluated, not recalibrated | B7, F12.19 B8 | n/a | no evidence allows recalibration | a study that supports a change, then the recalibration, then the evaluation |
| T5 | compatibility with historical configurations tested | **Met with evidence** | schema 1 and 2 read as before; legacy reads valid | `DeclarationContractTests` | reader | records with unreadable old configurations resolve to "unknown" (by design) | n/a |
| T6 | complete comparison exists | **Met with evidence** | V12 and V13 reports unchanged by this delivery (byte-equal) | `ThirteenthRoundTests` | n/a | a comparison under declarations in a running configuration (none exists) | a shadow run once a configuration declares |
| T7 | reversible and traceable | **Partially met** | the declaration is additive and absent by default (reversible by not declaring); the set hash and the manifest identify it; the reader fails closed | tests of B2 | reader, validator | no activation mechanism and no persisted decision record or `supersedes` (F13.3) | the activation procedure with rollback, and the F13.3 record |

Conditions beyond T1 to T7 that the transition from C to B also requires:

| | Condition | State |
|---|---|---|
| C1 | every relevant consumer supports the state | Met with evidence (T1) |
| C2 | history can be read without ambiguity | Partially met: a record that does not know its configuration is "unknown", never zero; slot ambiguity in the log is flagged, not resolved (B5) |
| C3 | statistics and targets keep one semantics | Partially met: parts are separated; the targets are untouched; the arm targets' units are historical (T4 pending) |
| C4 | prescribed and performed volume have a compatible representation | Met by calculation (B6); not yet exposed to the person |
| C5 | regression and reproducibility tests are sufficient | Met for this delivery: byte-equal reports, determinism tests; a run under a real declaring configuration is missing |
| C6 | the transition can be reversed without losing information | Partially met: reversible by removing the declarations (the numbers are removed in B, so the historical numbers must be kept in the previous set, which is immutable); the procedure is not written |
| C7 | zero silent relations (M20) in the configuration to be activated | Not yet measurable on a real configuration; measurable on the candidate: zero (test) |

**The transition from C to B is not proposed.** Policy C stays; there is no expiry on the historical fallback.

## B9. Open decisions for the owner

* **D-129 / D-134** (declaration location): proposed and implemented here (numeric set `states` backed by the companion). Needs the owner's confirmation before any configuration declares.
* **D-132 / D-137** (presentation): parts and null policy proposed; the screens and the Android work are not done.
* Whether the performed-volume endpoint and screen are wanted, and over which window (D-138).
* Whether to add the two nullable log columns of B5 (with F13.3).

## B10. Decisions of this delivery

* D-134: the declaration lives in the numeric contribution set (`states`), backed by the companion; the engine never reads the companion.
* D-135: three exact spellings; a closed reader (V-C18, M18); the absence of a declaration is never a declaration.
* D-136: a muscle has a number or a declaration, never both (V-C19, M19); a number may become a declaration and the reverse, a row may not vanish (V-C16, V-C21).
* D-137: the volume parts are never added to the total; response fields are nullable and absent means none; one equivalent-volume unit is a counting unit of the model.
* D-138: the performed volume is a pure service over the persisted log; no migration; the author of a swap is never inferred.
* D-139: the protocol's T1 to T7 are not renumbered; the performed volume is condition C4.
* D-140: no coefficient, target or unit changed; the limits of 0.5 are documented, not resolved.
* D-141: policy C stays, no expiry; no activation, no configuration declares.

## B11. Tests

`DeclarationContractTests` (18): the five answers, canonical text and hash, closed reading, validator, reader, the whole companion projected as declarations. `PerformedVolumeTests` (14): the performed volume and the road of the data to the serialised response. Related suites and the full unit suite: see the PR description. PostgreSQL-dependent suites run only in CI (no database was used locally).

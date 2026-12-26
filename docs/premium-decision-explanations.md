# Premium explanations of exercise selection and volume changes (F13, design)

Status: **research and design only.** Nothing in this document is implemented. No engine, generation, adaptation, schema, endpoint, subscription, permission, Android, coefficient, priority or configuration change is made or implied by it. The recommendation (section 1) is to take the feature into the roadmap as **F13**, with a reduced first scope.

Everything below was checked against `main` at `6f30fdd1` (engine `0.42.0`, `TrainingProgramGenerator.EngineVersion`) and against a real run of the generator on that code. Where the document says "measured", the numbers come from that run (section 4.4).

Related documents: [selection-observation.md](selection-observation.md) (the trace this design builds on), [engine-shadow-comparison.md](engine-shadow-comparison.md), [engine-configuration.md](engine-configuration.md), [f10-history-stability.md](f10-history-stability.md), [subscriptions.md](subscriptions.md), [planning-engine.md](planning-engine.md), [engine-versioning.md](engine-versioning.md), [exercise-muscle-contributions.md](exercise-muscle-contributions.md), [f12-evidence-roadmap.md](f12-evidence-roadmap.md).

---

## 1. Decision and value

**Recommendation: incorporate, with a reduced first scope.**

* **What is worth building first (F13.1 to F13.5):** a structured *decision record* written once, at the moment the engine decides, for (a) why each exercise of a generated block is there, (b) why a prescription change was made, and (c) the weekly volume of a muscle with its direct and secondary parts. Premium users see it in short form by default and can expand it. The text is built from the record, never the other way round.
* **What is deferred:** explanations of decisions the trace cannot demonstrate today (why a set count is what it is after allocation, why a weekly target has its value, tolerance as a cause), and any explanation based on the future decimal contribution set. They are listed in section 6 with what each needs.
* **Why it is worth it.** TRAZO's Premium promise is *automation with accountability*: the system decides, adapts and progresses for you. A decision the user cannot understand is a decision they cannot trust or correct, and the cheapest correction (a swap, a refusal) is where the user's information is best. The engine already produces most of the material (section 4); the missing piece is to keep it. This is an engineering judgement, not a market result: **no user, retention or revenue data exists for this feature and none is claimed.** The metrics that would test it are in section 9.
* **What it must not become.** A layer of plausible sentences written after the fact. Section 5 sets the rule: an explanation is a function of a recorded decision, and a decision that was not recorded is shown as "not recorded", not reconstructed.

## 2. State of the project this was written against

| Item | Verified state |
|---|---|
| `origin/main` | `6f30fdd1` (merge of #435). Engine `0.42.0`. |
| F12.18 (#446) and its chain | Open, **not merged**: #436 (base `main`) and #437 to #446 stacked on each other, each one on the previous branch. #409 open, untouched. The chain adds research documents and an inert candidate layer (`src/Trazo.Training/Calibration/`, referenced by nothing in `src`); it changes no coefficient, priority, engine version or configuration. **This design does not depend on it.** The one point of contact is section 8 (decimal contributions). |
| Active configuration | Configuration 1 (the legacy capture); every generated block stores `EngineConfigId`. F9 (objective priorities) and F10 (history read under the configuration of the record) are integrated; no second configuration is active. |
| Selection trace | `selection-trace/2`, 69 catalogued rules; in the integrated audit 55 observed, 9 partial, 5 not observed. Used by the offline shadow tooling and, in production, only as the carrier of the F9 objective-steering observer (`TrainingPlanService` passes one observer to `MesocycleGenerator.Generate`). **Nothing persists it and no user-facing path reads it.** |
| Subscription | Backend is the source of truth. Generated plans are Premium; a generated plan without Premium is read-only (`locked`); manual plans are free; adaptation is Premium. |

Decisions already approved that this design respects: manual plans are free and receive no automatic adaptation; generated plans, adaptation and progression are Premium; the backend, not the app, decides access; history is read under the configuration it was made under (F10); the stored text of the engine is Spanish and translated by `Localizer` using the source text as the key.

Decisions still open that this design does **not** take: whether the decimal contribution set is ever activated (F12), the final shape of F9 activation, the professional validation of Phase 8.

## 3. What an explanation is (vocabulary)

The requirement is to keep apart things the product tends to blur. The design uses these terms and keeps them in separate fields:

| Term | Meaning | Where it comes from |
|---|---|---|
| **Role** | What the exercise does in the program: main lift of a pattern, accessory for a muscle, shortfall filler, extra added by the user. | The slot kind of the gap (`Main`, `Accessory`, `Shortfall`). |
| **Need** | What the program lacked when the exercise was chosen: a pattern slot, a muscle under its weekly range, a declared lift. | The gap and its `Origin`, `Muscle` and `ShortfallSets`. |
| **Constraint** | What removed alternatives: equipment, level, user exclusion, limitation, tolerance, session time. | `Removed` candidates with a rule id and disposition; `InheritedConstraintDeclared`. |
| **Decision basis** | The criterion that decided between the eligible candidates: intrinsic priority, muscle coverage, lift specificity, continuity, rotation, equipment, weekly variety, tie-break. | `GapResolved.DecisiveCriterion`, only when its state is `Observed`. |
| **Contribution** | What a set counts for each muscle, as a number: 1.0 direct, 0.5 secondary today. | The contribution set of the configuration stamped on the block. |
| **Credited volume** | Weekly sets multiplied by contribution, per muscle. A *model* quantity, not a measurement of stimulus. | `TrainingStimulus.Volume`. |
| **Direct sets** | Sets of exercises that have the muscle as primary (`CalculatePrimaryVolume`). | The prescription. |
| **Secondary credit** | Credited volume minus direct sets. | Same. |
| **Confidence of the explanation** | How completely the engine can demonstrate the reason: `Demonstrated`, `Partial`, `NotRecorded`. About the *explanation*, never about the physiology. | The state of the record (section 5). |
| **Strength of the basis** | How well supported the underlying model value is (evidence of the contribution, intrinsic priority tier). Only displayed where it exists and is reviewed. | Future, F12-dependent (section 8). |

Two sentences the product must never say: that a credited number *is* the stimulus the user received, and that two exercises are "equivalent" because they share a muscle.

## 4. Inventory: what the engine already provides

### 4.1 Selection (generation)

| Need | Source in `main` | State |
|---|---|---|
| Candidates considered per slot | `GapOpened.PoolSize`, `CandidatesEvaluated` (survivors and removed, per stage), `GapResolved.Considered` | **Exists** (only when an observer is attached). |
| Chosen exercise | `GapResolved.SelectedId`, `Via` (`LeadsSession`, `DeclaredLiftSecondExposure`, `LeastUsedThisWeekWithinWindow`, `AddedToSession`) | **Exists.** |
| Discarded and why | `Losers` (`LostByOrdering`, `LostByTieBreak`, ...) with rule id; `Removed` with disposition and rule (`ExcludedByHardFilter`: equipment, level, exclusion; `ExcludedByReduction`) | **Exists**, with the gaps listed in 4.3. |
| Decisive criterion | `GapResolved.DecisiveCriterion` with `DecisiveState` | **Exists**, but see "TieBreak" below. |
| Constraints applied before the generator | `InheritedConstraintDeclared` (user exclusion, limitation, tolerance, `AlreadyApplied = true`) | **Exists** for exclusions and limitations; tolerance is not observed (rule U-01). |
| Role / slot | `GapOpened.Kind`, `SlotKind` (`Regular`, `Arms`, `Lateral`, `Rear`), `Pattern`, `Origin` | **Exists.** |
| Muscle need that opened an accessory or shortfall | `ShortfallsDetected`, `ShortfallEntry` (target, tolerance, volume, shortfall, prioritised), `ShortfallEffect` | **Exists for shortfalls**; for ordinary accessories the need is the *deficit score* ordering, whose parts (`ScoreParts`) are not carried. |
| Declared lift specificity | `LiftSpecificity` criterion, `PlanLeadsDeclared` | **Exists.** |
| Continuity and novelty | `RotationApplied` (mode, previous used, offset), `WeeklyUseObserved` | **Exists**; `Rotation` versus `Continuity` is not separated for accessories (delivery 5 limitation). |
| Alternatives for a swap | `AlternativesCut` with `ReturnedAlternative` (match level, `Similarity` same / similar / different, `LostMuscles`, `LostFunctions`, `LessLoadable`) and the finder's own result | **Exists, and already reaches Android** (`AlternativeView`; Android shows the comparison headline and the lost muscles). |
| Engine version, configuration, catalogue | `RunDeclared` (engine, goal, experience, seed, equipment, catalogue versions, input fingerprint, configuration stamp); `TrainingMesocycle.EngineVersion`, `EngineConfigId`; the block snapshot (`MesocycleGenerationTrace`, schema 6) | **Exists and is persisted per block** — but it stores the *inputs*, not the decisions. |

Tie-break is not a reason. In the measured runs (4.4) four of the eight main-slot decisions (two in each of the two runs) and several accessory decisions were decided by `TieBreak` (the seeded final key): the candidates were equal under every criterion the engine uses. The honest explanation is "several equivalent options; this one was picked, and it will rotate", **not** a virtue of the chosen exercise. The record must keep that distinction, and the text must never praise the winner of a tie.

### 4.2 Volume and adaptation

| Need | Source | State |
|---|---|---|
| Direct and credited volume of a plan | `TrainingProgramVolumeAllocator.CalculatePrimaryVolume`, `CalculateEffectiveVolume`; the prescription stores `PrimaryMuscleGroups`, `EffectiveSecondaryMuscleGroups` and the contribution snapshot the exercise had when prescribed | **Exists**, recomputable from the stored prescription **without the current catalogue**. |
| Weekly planned and completed sets | `GET /plans/current/load` (`plannedSets`, `completedSets`), read-only also for a lapsed Premium | **Exists**, totals only (not per muscle, not direct/secondary). |
| What an adaptation changed | `PlanAdaptation`: `Kind`, `ExerciseIds`, `SessionsChanged`, `Explanation` (Spanish free text), `Source`, `EngineVersion`, `EvidenceAt`, `ChangesJson` (`PrescriptionChangeTrace`: for every session the **exact prescription before and after**) | **Exists, persisted.** Before/after volumes per muscle can be computed exactly from it. |
| Why an adaptation happened | The `Explanation` string and `Kind` | **Partial**: a sentence, not a structured reason; the rule id, the thresholds and the evidence (which logs, which RIR) are not stored in a machine-readable form. |
| Between blocks | `learning` in the block snapshot: `applied`, `policyVersion`, `learnedTargets` per muscle; `shadowCarry` (computed, never applied) | **Exists** for learned targets; the *original* target they replaced is not stored. |
| Weekly targets and tolerance | `TrainingProgramVolumeAllocator.GetWeeklyTargets` / `DefaultTargetTolerance`, pure functions of goal, experience, days, minutes | **Recomputable at the same engine version only**; not stored. |
| Allocation steps (which set was added or removed where, and why) | Allocator internals | **Not observed.** Only the final sets exist. |

### 4.3 Known holes in today's observability (reused from the closed audits, not re-audited)

* No decision for the **number of sets** of an exercise is recorded; only the final prescription exists. The same holds for ordering inside the session after selection.
* U-01 (tolerance penalty reaches the generator already applied), S-01, S-03, S-04, S-05 (plan structure) are not observed.
* Partially observed: U-02, G-01, G-02, T-01, S-02, M-01, M-12, M-13, A-01.
* `ScoreParts` of the pool ordering, the keys of `ORD.ROTATION`, M-10 and G-03 are not carried.
* A decisive criterion exists only for the slot types delivered; a reordering rule that moves an exercise after the chain is an event (`Reordered`) but not a criterion.
* `SelectionRationale`, the text stored in every prescription today, is generic ("Patrón Squat; metadatos revisados; compatible con objetivo, experiencia, material y exclusiones…" plus, for allocated sets, a sentence that still quotes engine 0.10.0). It says the same for every main lift and **must not** be used as an explanation or reused as a source.

### 4.4 What a real run looks like

A generation with the production request shape (hypertrophy and strength, intermediate, three days, 60 minutes, barbell, rack, bench, dumbbells, cable, pull-up bar, leg-press machine; seed 1; first week) on engine `0.42.0`:

* 257 events (hypertrophy) and 184 events (strength) per run, `selection-trace/2`. `selection-observation.md` quotes a 162-event maximum measured at F5.2 delivery 2; the events of the later deliveries add to that, so the storage figure in section 6 is designed for **a compact record, not the raw trace**.
* Session 1 of the hypertrophy run chose leg press, incline bench press, seated cable row, Romanian deadlift (the four main slots) and four accessories. Per main slot the trace gives pool size, branch, decisive criterion and named losers with their rules, for instance for the squat pattern: pool 6, chosen by `IntrinsicPriority` through `LeastUsedThisWeekWithinWindow`; `squat`, `front-squat` lost by ordering (rule P-07); `horizontal-leg-press` lost by tie-break (T-02). For the hinge pattern: pool 2, decided by `TieBreak` — the two were equal for every criterion.
* An accessory slot (`Lateral`) ended `NoneAvailable`; the shortfall step recorded nothing because no muscle was below its range. A faithful explanation must be able to say "this slot found nothing" as well as "this was chosen".
* Week-1 effective versus direct sets per muscle (legacy contributions 1.0 and 0.5), hypertrophy: biceps 9.5 effective / 4 direct, triceps 10.0 / 4, upper back 9.0 / 8, adductors 3.0 / 0; strength: biceps 4.5 / 0, triceps 5.0 / 0, erector spinae 3.5 / 0, adductors 3.5 / 0. A muscle can be fully "covered" by secondary credit alone, which the user must be able to see.

## 5. Architecture: a decision record, independent of text

### 5.1 Principles

1. **Record once, at the decision, in structured form.** A *decision record* is produced from the same events the engine already emits; it is stored with the block or the adaptation it belongs to. The sentence a user reads is rendered from the record at display time.
2. **Never re-derive.** An old record is displayed with the renderer version that matches its schema, under the engine version and configuration it carries. Rules that changed later do not rewrite it (the F10 principle applied to explanations).
3. **Do not duplicate selection logic.** The recorder is an `ISelectionObserver` (it already exists and is passive); it reads events, never computes a ranking. Where an event is missing, the engine gets a new *event*, not a new copy of the rule.
4. **Unknown is a state, not an absence.** The record carries `ObservationState` (the trace already distinguishes *not applicable* from *not recorded*) and the UI shows "the reason was not recorded" instead of inventing one.
5. **Backend-owned.** The record and its access control live in the backend; Android renders what it is given.

### 5.2 Contract (proposal, schema `decision-record/1`)

Not final; the field names are for review. All identifiers are stable codes; none is user-facing text.

```
DecisionRecord
  schema, recordId, kind (selection | volume | adaptation | swap), subject (block / session / exercise / muscle ids)
  engineVersion, engineConfigId, catalogFingerprint, traceSchema
  basis: Demonstrated | Partial | NotRecorded            # confidence of the explanation (section 7)
  author: engine | user | administrator                  # who made the decision this record describes (section 5.6)
  supersedes: recordId?                                  # the engine record a user change replaced, kept, never edited
  facts: [ Fact ]                                         # each fact is one demonstrated statement

Fact (examples of `code`)
  ROLE.MAIN_PATTERN          pattern, branch(LeadsSession|...|AddedToSession)
  ROLE.ACCESSORY_FOR_MUSCLE  muscle, slotKind
  NEED.MUSCLE_BELOW_RANGE    muscle, target, volumeBefore, shortfall
  NEED.DECLARED_LIFT         family
  CONSTRAINT.EQUIPMENT       missingToken, countRemoved
  CONSTRAINT.EXCLUSION       origin(user|limitation|tolerance), countRemoved
  DECISION.CRITERION         criterion(IntrinsicPriority|MuscleCoverage|LiftSpecificity|Rotation|WeeklyVariety|TieBreak|...), state
  DECISION.TIE               tiedCount
  ALTERNATIVE.LOST           exerciseId, ruleId, disposition                   # only candidates the engine evaluated
  CONTRIBUTION.SNAPSHOT      muscle, value, role(primary|secondary)           # as stamped, not as of today
  VOLUME.CHANGE              muscle, before, after, direct{before,after}, secondary{before,after}, causes[]
  VOLUME.CAUSE               cause(SESSION_TRIMMED|EXERCISE_ADDED|EXERCISE_REMOVED|SWAP|ADAPTATION_RULE|LEARNED_TARGET|MODEL_REVISION|CONSTRAINT), exerciseId?, ruleId?
  AUTHOR.USER_SWAP           fromExerciseId, toExerciseId, scope(session|block), similarity, lostMuscles, lostFunctions, lessLoadable
  AUTHOR.USER_EDIT           operation(added|removed|reordered|sets|reps|rir|rest|technique), scope(session|plan)
  AUTHOR.DURABLE_ADJUSTMENT  sessionTitle, appliedToBlock                   # a lasting user change re-applied to a later block
```

Rules: a fact exists only if an event or a persisted before/after supports it; a record whose events were truncated or whose observer faulted is `Partial`, never silently complete; text is not stored in the record (a free-text `Explanation` stays for existing adaptations and is shown only as a legacy sentence).

### 5.3 Where it is produced and stored

* **Selection.** A `DecisionRecorder : ISelectionObserver` composed with the existing objective-steering observer (a composite; the generator accepts one observer). It keeps only the facts above, per placed exercise of the returned attempt, and writes them next to the block snapshot. The raw trace is not stored (257 events per run per block is too heavy to keep per user and block, and it contains every discarded candidate). Storage estimate to be measured in F13.2, not assumed.
* **Volume.** Computed from the **stored before/after prescriptions** (`ChangesJson`) and the contribution snapshot inside each prescription — exact, no engine rerun. The *cause* of a change is added where the engine knows it: adaptation `Kind` and rule id (to add), learned target (exists), a swap (user), an exercise removed for a limitation (declared constraint).
* **Adaptation.** `PlanAdaptation` gains a structured reason (rule id, thresholds, the evidence summary: which sessions, which RIR/pain/completion) next to the existing `Explanation`. A new column or JSON field is needed; **no migration is made by this document** (F13.3).
* **Swap.** The finder already returns `Similarity`, `LostMuscles`, `LostFunctions`, `LessLoadable`; the record keeps them for the swap actually made (so "why this replacement" is answerable later).

### 5.4 Rendering and languages

* One **catalogue of reason codes** (F13.1), each with: stable id, short template, long template, required facts, the confidence rule, and the sentences it must never produce. Templates are filled from facts; they never receive a free string from the engine.
* Translation: templates are keyed by code and language, **not** by Spanish source text (the existing `Localizer` keys on the source sentence; that works for fixed notes but not for sentences with numbers, muscle names and plurals). Muscle and exercise names are rendered from the catalogue by id, in the user's language.
* Short and detailed forms are two templates of the same code, so they cannot disagree. The renderer version is stored with the display decision, not the record.

### 5.5 Historical compatibility

* A record is immutable. The renderer for `decision-record/1` is kept for as long as such records exist; a later schema adds a renderer, never reinterprets.
* Blocks and adaptations created before F13 have **no record**. They show "this block was generated before explanations existed", with only what is demonstrable from stored data: the exercise list, the volumes from the stored prescription, and for adaptations the stored `Explanation` text and before/after. They never receive a reconstructed rationale.
* If the engine version later changes a rule, the old record still names the old version and configuration; the UI may say "generated with an earlier version of the engine". It never re-runs the old inputs under new rules to explain them.

### 5.6 When the user changes an exercise (swaps inside an equivalence set, edits, durable adjustments)

A generated plan is not only what the engine chose. The user can swap an exercise for one of the alternatives the finder proposes (or add, remove, reorder, change sets, repetitions, RIR, rest, technique), for the session only or for the rest of the block, and can make a change **durable** so that it is applied to every block generated afterwards (`plan-customisation.md`; precedence: safety > user decision > automatic adaptation > engine proposal). The explanation system has to respect that **authorship changes**:

1. **A user change ends the engine's reason for that slot.** After a swap, the reason the engine recorded for the original exercise must not be shown for the replacement, and the replacement must not receive a reason the engine never evaluated. The slot reads «Lo elegiste tú» (author `user`) and, in the expanded form, the facts of the swap that **are** demonstrable: the exercise it replaced, the scope, and what the finder said about the pair (`Similarity`, `LostMuscles`, `LostFunctions`, `LessLoadable`). The original engine record is kept (`supersedes`), so the user can still ask "what had TRAZO chosen, and why?".
2. **"Equivalence" is the finder's statement, not ours.** The alternatives of a swap are the exercises the finder judged eligible with a match level and a similarity (same / similar / different). The explanation reports that comparison; it never upgrades a `similar` to "equivalent", and a `different` stays visible as such. Choosing from the rotation pool and choosing outside it are both recorded as the user's choice.
3. **Volume after a swap is recomputed from the stored before/after.** `PlanAdaptation.ChangesJson` already holds the exact prescription before and after with the swap's scope (`session` or `block`). A swap of a row for a pulldown changes the credited volume of several muscles (direct and secondary); `VOLUME.CAUSE = SWAP` with `author = user` says so, with the same direct/secondary split. The text must not describe a user swap as an adaptation of the system.
4. **Durable adjustments are a different reason from engine selection.** In a later block, an exercise that is there because a lasting user change was re-applied is explained as «mantienes este cambio» (`AUTHOR.DURABLE_ADJUSTMENT`), not as something the engine picked. If the change no longer fits (the preview of a day change already names those that lose their place), the record says it was not applied and why, instead of silently disappearing.
5. **Regeneration.** Changing the training days regenerates pending sessions and drops ad-hoc edits (durable ones are re-applied by session title). The old records stay in the history, a new engine record exists for the regenerated sessions, and the explanation of the new plan never inherits the reasons of the discarded sessions.
6. **Automatic adaptations that swap an exercise** (the adjuster can swap) are `author = engine` with their own structured reason; user swaps and engine swaps are told apart by `PrescriptionSources` (`user`, `engine`, `admin`), which the adaptation row already stores.
7. **Learning and continuity.** After a swap the load starts without a target of its own and the volume adaptation follows the muscle, not the exercise (`SwapContinuity`); the explanation may say the load restarts, not that the new exercise is "as good".
8. **What the system may and may not claim about a user's choice.** It may report facts (it covers these muscles, it lacks these, it is less loadable); it must not judge the choice, praise it, or claim it is better or worse for the goal unless a recorded fact says so.

Consequence for the plan: the record has an `author` and a `supersedes` link (section 5.2); F13.2 records engine decisions and F13.3 records the user's swaps and edits from the data that already exists, so no behaviour changes; F13.5 shows authorship on every card; the F13.7 scenario set includes swap, scope, durable adjustment and regeneration cases. Premium access follows the swap itself: swaps and edits of a generated plan are already Premium, so a Free user (manual plan) has no engine record to supersede.

## 6. What is missing, and the cost of each item

| # | Missing | Needed for | Size | Risk |
|---|---|---|---|---|
| M1 | A recorder and a **record store** (JSON on the block, no new table needed if kept in the block snapshot; a decision for the first deliverable) | Every selection explanation | Medium | Parity with generation (the F5.1 non-interference tests already show the pattern). |
| M2 | Rule id and structured evidence for adaptations | Why an adaptation happened | Medium: one place per adaptation rule | Touches adaptation code; needs an engine version policy decision (an additive field is "stored or shown", a minor bump per `engine-versioning.md`). |
| M3 | The weekly target and tolerance used, stored per block and muscle | "The goal for this muscle was X" | Small | None for behaviour; it is recording. |
| M4 | Allocation events (set added or removed where, why) | "Why 4 sets here and not 3" | Large (allocator internals) | **Deferred**: until then volume explanations say what changed and which exercise caused it, not why the allocator preferred it. |
| M5 | Tolerance as an observed cause (rule U-01) | "Replaced because you tolerate it poorly" | Medium | The tolerance penalty is applied before the generator; needs a declared constraint with origin `tolerance` (the constraint type exists). |
| M6 | `ScoreParts` of the pool ordering | "Higher intrinsic priority" with the value | Small to medium | The *value* of priority is provisional (F12); show the criterion, not the number. |
| M7 | A contribution and priority *strength-of-basis* per relation | A prudent wording where support is indirect | Depends on F12 (section 8) | Do not block F13 on it. |
| M8 | An Android surface | Section 9 | Medium | Hidden behind Premium and a server flag. |

Nothing above is done by this change.

## 7. Uncertainty and scientific limits

### 7.1 Two different confidences

1. **Confidence of the explanation** (what the engine can demonstrate): `Demonstrated`, `Partial`, `NotRecorded`. It is a property of the record, drives the wording, and is the only confidence F13 can honestly show in its first scope.
2. **Strength of the basis** (how well the model value is supported): not shown in F13.1 to F13.5. It would come from the F12 evidence registry and is provisional; showing it prematurely would make a research label look like a product claim.

### 7.2 Rules the wording must obey

| Rule | Consequence in text |
|---|---|
| A contribution is not a hypertrophy measure | Say "counts as 0.5 of a set for the biceps in TRAZO's model", never "gives your biceps half the growth". |
| A secondary relation is not a full set | Always show direct and secondary apart; never add them into one number without the split. |
| Intrinsic priority is not programme need | "Chosen because your plan needed more work for X" (need) and "this exercise ranks high for X" (priority) are different sentences and different fields. |
| Absence of evidence is not absence of participation | Never say a muscle "does not work" in an exercise because the model has no value; say "not counted in the model". |
| A functional alternative is not an equivalent stimulus | Alternatives show `Similarity` and `LostMuscles`/`LostFunctions` from the finder; the word "equivalent" is not used. |
| Equal muscles are not equal exercises | Rows, pulldowns, presses and dips are never grouped as interchangeable. |
| A volume change does not prove an improvement | "Changed from 10 to 12 credited sets"; never "improved". |
| EMG is not hypertrophy | No explanation cites EMG as a reason. |
| A model estimate is not an individual measurement | "TRAZO estimates", "in the model", "credited", not "your muscle received". |
| A tie is not a merit | `DECISION.TIE` has its own wording. |
| A change may be the model's, not the body's | `VOLUME.CAUSE = MODEL_REVISION` is distinguishable from `LEARNED_TARGET` and `ADAPTATION_RULE`; the UI says which (section 8). |

### 7.3 Wording by confidence

* `Demonstrated`: states the fact, names the criterion, says what was kept apart.
* `Partial`: states what is known and adds one line, "TRAZO did not keep the complete reason for this choice".
* `NotRecorded`: "The reason for this choice was not recorded." No filler.

## 8. Interaction with the decimal contribution work (F12)

* **No dependency on activation.** F13 reads contributions through the configuration stamped on the block, so it works unchanged under configuration 1 and under any later one.
* **A model revision is a cause of its own.** If a future configuration changes a coefficient, the credited volume of an unchanged plan changes with no change in the user. The record's `VOLUME.CAUSE = MODEL_REVISION` exists for exactly this and must never be reported as an adaptation to the user. F10 already prevents history from being recalculated silently; F13 makes the *difference between configurations* explainable if both are on record.
* **Provisional values.** While the candidate layer is research (#436 to #446), the numbers it studies are not displayed or used by F13. The 11 relations with no estimable magnitude, the arm secondary credit (0.5 in every family) and the references that are not established are exactly where F13 must say "estimate", not "fact".
* **No explanation depends on a coefficient being right.** The record shows what the model did; it does not endorse the model.

## 9. Product experience (Android design)

Principles: short by default, one tap for more, never the same sentence twice in a screen, nothing that promises a result, uncertainty visible only where it changes the reading. Texts below are **illustrative Spanish drafts** (the product language). E1, E2 (partly), E3, E4 and E11 use the pool sizes, branches, criteria and contributions of the real runs in 4.4 or the finder's real fields; the figures in E6 to E9 are **invented for illustration** (the engine has not recorded such changes yet) and only show the shape of the rendering. Every example names the fields it would be rendered from.

### 9.1 Contexts

| Context | Where | Short | Expanded |
|---|---|---|---|
| A. Programme | Block view, per exercise | one line: role and need | pool size, constraints, decision basis, alternatives the engine evaluated |
| B. Session | Session header | how the session is organised (leads with which pattern; accessories cover which muscles) | per exercise facts |
| C. Adaptation received | After logging / in the adaptation list | what changed, why, what was kept | rule, evidence, before/after table |
| D. Volume | Plan load / muscle view | before, after, direct vs credited, the exercise responsible | per-exercise contribution and cause list |
| E. Substitution | Swap sheet (exists) | what function is preserved, what differs | `LostMuscles`, `LostFunctions`, `LessLoadable` (already shown) plus why this one was proposed |

### 9.2 Example texts (and their evaluation)

Evaluation columns: **C**omprehensible, **S**pecific to the real decision, **P**rudent, **U**seful, **N**ot redundant. All ✓ means the text passes by inspection; this is a *design review*, not a user result.

**E1. Main hypertrophy exercise** (record: `ROLE.MAIN_PATTERN` Squat, `DECISION.CRITERION IntrinsicPriority`, pool 6)
Short: «Prensa de piernas: tu plan necesitaba un movimiento principal de sentadilla. Entre 6 opciones con tu material, esta fue la mejor valorada por TRAZO para ese patrón.»
Expanded: «Descartadas por orden de prioridad: sentadilla, sentadilla frontal. Cuenta como 1 serie para cuádriceps y glúteos y 0,5 para aductores en el modelo de TRAZO.» C✓ S✓ P✓ U✓ N✓

**E2. Accessory** (`ROLE.ACCESSORY_FOR_MUSCLE` biceps, `NEED.MUSCLE_BELOW_RANGE`)
Short: «Curl con mancuernas: añade series directas de bíceps; sin él, el bíceps quedaba por debajo de tu rango semanal.» (Only if the shortfall event exists; otherwise the line is «Accesorio de bíceps» and no need is claimed.) C✓ S✓ P✓ U✓ N✓

**E3. Strength specificity** (`NEED.DECLARED_LIFT` squat, branch `LeadsSession`)
Short: «Sentadilla con barra: abre la sesión porque has elegido mejorar la sentadilla.» Expanded: «Se repite en la semana siguiente como segunda exposición del levantamiento.» C✓ S✓ P✓ U✓ N✓. It does not claim transfer to other lifts unless a recorded fact says so.

**E4. Alternative because of equipment** (`CONSTRAINT.EQUIPMENT` missing token; `ALTERNATIVE.LOST` only for candidates evaluated)
Short: «Remo con mancuerna en lugar de remo con barra: no tienes barra. Mantiene dorsal y espalda alta; es menos cargable.» (`LessLoadable` and `LostMuscles` from the finder.) C✓ S✓ P✓ U✓ N✓

**E5. Discarded for redundancy** — *not producible today.* The `SelectionDisposition` values are `ExcludedByHardFilter`, `ExcludedByReduction`, `RemovedByPreference`, `NotConsideredForFunction`, `CannotCoverGap`, `DidNotFit`, `LostByOrdering`, `LostByWeeklyUse`, `LostByRotation` and `LostByTieBreak`; none means "redundant with an exercise already in the programme". The closest facts are `LostByWeeklyUse` ("another candidate had less use this week", a *variety* reason) and `LostByRotation`. Design decision: **do not write "descartado por redundancia"**. With a recorded `LostByWeeklyUse` the text may say «No elegido esta vez: ya se usa más esta semana que otras opciones»; with `LostByOrdering` only «otra opción quedó por delante en la ordenación»; with nothing recorded, nothing. A genuine redundancy reason needs an engine event for it (not planned; it would be a new observation delivery with its own rule id). This is the principal limit the brief anticipated.

**E6. Volume increase** (`VOLUME.CHANGE` triceps 8.0 → 10.0, direct 4 → 4, secondary 4.0 → 6.0, cause `EXERCISE_ADDED` incline press)
«Tríceps: de 8,0 a 10,0 series acreditadas (+2,0; +25 %). Series directas: 4 → 4. Series secundarias acreditadas: 4,0 → 6,0, por el press inclinado añadido. Es una estimación del modelo, no una medida de estímulo.» C✓ S✓ P✓ U✓ N✓

**E7. Volume reduction** (cause `SESSION_TRIMMED` by time or adaptation rule `reduction_sets`)
«Dorsales: de 13 a 11 series. Motivo: reducción de series tras dos sesiones por debajo del RIR objetivo. Se mantiene el ejercicio principal.» (the rule id and the sessions come from M2; without them the text says «Cambio automático; no se conservó el detalle del motivo».) C✓ S✓ P✓ U✓ N✓

**E8. Change due to secondary work of other exercises** (`VOLUME.CAUSE` for biceps with `EXERCISE_ADDED` seated row, secondary)
«Bíceps: +1,0 serie acreditada, procedente del remo sentado (secundaria, 0,5 por serie). No añade series directas de bíceps.» C✓ S✓ P✓ U✓ N✓ — this is where the direct/secondary split earns its place.

**E9. Adaptation from history** (`PlanAdaptation.Kind = raise_reserve`, `EvidenceAt`, structured reason)
«Hemos subido la reserva de 2 a 3 repeticiones en el press: en tus dos últimas sesiones con este ejercicio registraste una reserva por debajo del objetivo.» (illustrative; the actual sentence depends on the stored rule and evidence) The wording is conditioned on the stored reason; in the current data only the generic `Explanation` exists, so today this is shown verbatim as the stored sentence. C✓ S✓ P✓ U✓ N✓ (once M2 exists).

**E10. Undeterminable reason** (`basis = NotRecorded`)
«El motivo de esta elección no se conservó. El ejercicio forma parte de tu programa generado el 16 de noviembre.» C✓ S✓ P✓ U (low by design) N✓. This is the correct behaviour, not a failure.

**E11. Tie** (`DECISION.TIE`, hinge pattern: 2 equal options)
«Peso muerto rumano: había dos opciones equivalentes para tu plan; TRAZO alterna entre ellas. No es la «mejor», solo la elegida esta vez.» C✓ S✓ P✓ U✓ N✓

### 9.3 Things the screens must not do

Long scientific justification by default; repeat the same sentence per exercise ("elegido por tu objetivo"); present a hypothesis as a fact; promise growth or strength; hide an `ObservationState` of not recorded; offer an explanation that the record cannot support just to fill the slot.

### 9.4 Metrics (future, to be defined before release; no result exists)

Comprehension (a short in-context question after the first view: "do you know why this exercise is here?"); trust and satisfaction (a one-tap rating on the explanation); usage (opens of the expanded form per active Premium user per week); acceptance of proposed substitutions with and without the explanation visible (needs a holdout, which is a product decision); effect on Premium retention (cohort comparison, only after the exposure is stable). Each requires a consent and analytics decision that this document does not take.

## 10. Free and Premium

Principle: **explanations accompany automated decisions; they are not an automated decision.** A Free user must not receive an adaptation through the explanation.

| User | Sees | Does not see |
|---|---|---|
| **Premium** | Explanations for the blocks, adaptations, swaps and volume changes that the system decided; the expanded form; historical explanations of those decisions. | — |
| **Free** (manual plans) | Nothing decision-related: the engine did not decide anything. The existing, factual catalogue information (which muscles an exercise works) is not an explanation and is unchanged. | Reasons, recommendations or "TRAZO would suggest…" (that is the Premium adaptation by another name). |
| **Free preview of a Premium program** (the pre-purchase sheet) | The existing weekly sets per muscle and a sample session. Optionally one **sample** explanation, clearly labelled as an example, with no user data. | Per-user records. |
| **Lapsed Premium** (generated plan, read-only) | The records and explanations **already created** for that plan remain visible, read-only, as is the plan's volume view today. They are a record of what was decided while the user had access, not a new service. | New explanations, new adaptations, expansions that require running the engine. |

Why history stays: removing it would make an expired user's own plan less understandable without any server cost, and the subscription rules already keep the plan readable. This is a proposal for the owner; the opposite choice (hide explanations once lapsed) is a legitimate product decision and changes only the access rule, not the design.

**Access control** (proposal for F13.4, not implemented): the explanation endpoint is a generated-plan route and uses the existing subscription filter (`402 premium_required`, `locked` for read-only plans); administrators follow the existing rule. The record never leaves the backend for a user without access, so a modified Android client cannot show what the server did not send. Android may *hide* the entry point for UX, but it is not the barrier. The server flag for the feature is separate from the subscription (a kill switch). No change to `subscriptions` or permissions is made here.

## 11. Implementation plan

Each delivery is independent, additive, behind a server flag and does not change what the generator emits. Deliveries 2 and 3 touch recording only; by `engine-versioning.md` a stored-field addition that does not change the generated plan is "none" or "minor" depending on whether it changes "what is stored or shown about a session"; **F13.2 and F13.3 must state their version decision in their PR**, and the golden and trace parity tests decide it.

| Delivery | Content | Depends on | Acceptance |
|---|---|---|---|
| **F13.1 Contract and reason catalogue** | `decision-record/1`, reason codes, templates in Spanish and the base languages, the "never say" list, the confidence rules; pure code and tests, no storage. | F5.2 trace (done) | Each code has required facts, short and long templates, tests that a missing fact yields `Partial`/`NotRecorded` and never a sentence; a golden of rendered texts. |
| **F13.2 Selection recorder** | `DecisionRecorder` composed with the existing observer; the record stored with the block snapshot; storage size measured. | F13.1, F9 observer composition | Plans byte-identical with and without the recorder (extends the F5.1 parity tests); record equals the trace facts of the returned attempt; tie, `NoneAvailable` and truncated runs produce the right state; size per block measured and bounded. |
| **F13.3 Volume and adaptation facts** | Structured reason (rule id and evidence) for adaptation; weekly target and tolerance recorded; `VOLUME.CHANGE` computed from stored before/after prescriptions with direct/secondary split and causes; authorship and `supersedes` for user swaps, edits and durable adjustments (5.6). | F13.1; M2, M3 | Volume figures equal `TrainingStimulus` on the stored prescription; cause attribution tested per `Kind`; history records show only stored data. |
| **F13.4 API and Premium access** | Read endpoint(s) per block, session, adaptation, muscle; the subscription filter; a server flag; rate limit; no data without access. | F13.2, F13.3; `subscriptions.md` | `402` for Free generated plans, read-only for lapsed, admin bypass as today; a test that the response contains no record for a user without access. |
| **F13.5 Android surface** | Programme, session, adaptation, volume and swap views; short/expanded; strings by code; accessibility; the lapsed state. | F13.4 | No text outside the catalogue; offline behaviour defined; translations present for the supported languages or the code falls back to the base language, never to a Spanish source string. |
| **F13.6 History and versions** | Renderer compatibility across schema versions; "before explanations existed" state; a configuration difference shown as `MODEL_REVISION`. | F13.2 to F13.5; F10 | An old record renders identically after a renderer change; no record is re-derived. |
| **F13.7 Validation** | A reviewed set of real scenarios (the 134 scenarios, plus adaptation histories) rendered and read by the owner and a professional; the quality criteria of 9.2 applied; the metrics of 9.4 instrumented. | All | Written review; no explanation judged "generic"; list of decisions that remain `NotRecorded`. |

Not in this plan, on purpose: allocator explanations (M4), tolerance as cause (M5) before U-01 is observed, strength-of-basis display (M7), any explanation of the decimal contribution values, Free-tier explanations.

### Dependencies

* **F5 (observation and shadow):** the whole of F13.2 stands on it. The F5.2 parity and fidelity tests are the pattern to extend; the composite observer is the integration point.
* **F9 (objective priorities):** the production observer slot is occupied by the objective-steering observer; the recorder composes with it. Activation state of F9 does not matter for F13.
* **F10 (stable history):** the rule "read each record under its own configuration" is reused as is for contributions in volume explanations.
* **F12 (evidence and decimal contributions):** no dependency for the first scope (section 8); a later enhancement for the strength-of-basis. F12.18's candidate layer is not read.
* **Subscriptions:** F13.4 reuses the existing filter; any change to entitlements is out of scope.

### Risks

| Risk | Mitigation |
|---|---|
| Explanations that sound right but the record cannot prove | The generation of text from facts only; `NotRecorded` is a first-class state; fidelity tests that fail when a fact is altered. |
| Recorder changes the plan | Passive observer; parity tests with and without it, concurrently, under a throwing observer (already exist for the trace). |
| Storage and cost | Compact facts, not the raw trace; measure in F13.2; a cap per block. |
| Version drift (rule changes make old records misleading) | Records carry engine version and configuration; renderers per schema; no re-derivation. |
| Users read credited volume as a real dose | Always show direct and secondary apart; the "model estimate" line; no growth promise. |
| Explanations become indirect adaptation for Free | Section 10; nothing is shown for manual plans; samples are labelled and contain no user data. |
| A user swap explained with the engine's old reason | `author` and `supersedes` in the record; a test that a replaced slot never renders the superseded record's reason |
| Scope creep to allocator and tolerance | Deferred list; each needs its own observation delivery first. |
| i18n of sentences with numbers and plurals | Templates keyed by code and language, rendered from facts; no source-text keys. |
| Coupling to the F12 candidate | None in the first scope; only a stamped configuration is read. |

## 12. Roadmap entry (summary; the master roadmap carries the full version)

**F13 — Explanations of decisions (Premium).** Objective: let a Premium user understand why TRAZO selected an exercise and why it changed a volume, from recorded engine decisions. Scope: F13.1 to F13.7 above. Required (must): decision record contract, selection recorder, volume and adaptation facts, server-side Premium access, honest `NotRecorded`. Later (could): strength-of-basis display after F12 review, allocator explanations, tolerance as cause, user-visible comparison between configurations. Acceptance: section 11 per delivery plus a reviewed scenario set (F13.7). Status: **proposed, not started**; nothing is implemented.

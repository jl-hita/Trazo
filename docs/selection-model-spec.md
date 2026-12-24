# Selection model by goal: functional specification and decisions (F5.10)

Status: **specification of the candidate model, not active.** Nothing in this document is read by the engine. The candidate priority set and its rule
(`priority-candidate-f5.7-1`, rule `f5.7-candidate-1`) stay inert, evaluated only in shadow; activating them needs a separate, explicit authorisation. The engine
stays at 0.42.0.

The document has two parts: a functional one (what the model does and why) and a technical one (components, contracts, data, tests, versioning). It records the
decisions D-24 to D-29 and what is still open.

## Part 1. Functional specification

### 1.1 What is separated, and why

The model keeps these dimensions apart and never adds them into one score:

| Dimension | What it answers | Where it lives |
|---|---|---|
| Intrinsic priority | How useful is this exercise for this muscle group (hypertrophy) or this lift (strength), whatever the plan? | The candidate set (cells per exercise and axis) |
| Hard eligibility | May this exercise be used at all (material, exclusions, limitations, level)? | The generator, before any ranking |
| Tolerance | Has this person tolerated this exercise badly? | A preference of first order inside a tier; never an exclusion |
| Continuity | Should the slot keep what the previous block used? | A preference inside a tier, for principal slots |
| Renewal | Should the slot change what the previous block used? | A preference inside a tier, for accessories |
| Weekly variety | Has the exercise already been used this week? | A preference inside a tier |
| Redundancy | Do two exercises give nearly the same stimulus? | A description used to evaluate diversity; it never selects |
| Muscle contribution | How much does the exercise load each muscle? | The muscle-contribution provider; not touched by selection |

Changing one never changes another: renewal does not change the intrinsic priority, the selection does not change the muscle model, and redundancy does not
change either.

### 1.2 Hypertrophy

1. **Hole.** The generator opens a hole (a main slot, an accessory slot or a shortfall) and gives the model the exercises that are eligible for it.
2. **Axis.** For hypertrophy the axis is a muscle group: for a main slot, the primary group most common among the eligible exercises; for an accessory, the
   primary group of the exercise the generator ranks first that the set can classify; for a shortfall, the muscle it asks for. A hole whose group the set has no
   cells for is **not evaluated**: the generator keeps its own choice and the hole is reported as such.
3. **Tier.** Each eligible exercise has a cell for the group: High, Medium or Low (a cell that could not be justified is Not evaluated, which is neutral and
   declared, never a reward and never a penalty). The best tier that has an eligible exercise is the **equivalence set**.
4. **Tolerance.** If every member of the best tier is discouraged and a worse acceptable tier has a preferred exercise, that tier is used (Low is never reached
   this way). Otherwise tolerance only orders inside the tier.
5. **Order inside the tier**, a fixed sequence of keys, each part of one total order: tolerance (preferred first); continuity for a principal slot (what the
   previous block used first) or renewal for an accessory (what it did **not** use first); fewer uses this week; a deterministic hash of the seed and the id;
   the id.
6. **No alternative.** A tier with one member selects it. Repeating it is justified: it is the best classified exercise and nothing of equal standing exists.
7. **Redundancy** is used only to evaluate diversity, and only where the catalog states enough to compare (see 1.5).

### 1.3 Strength

1. The axis is a **lift** (squat, deadlift, bench, overhead press), reached through the movement pattern of the main slot. Accessories and patterns without lift
   cells are not evaluated and stay with the generator.
2. Each exercise has a **role** for the lift, derived from its specificity and transfer: competition, specific variant, complementary, accessory, general
   preparation, no relevant transfer. The roles are ordered; the order is not a score.
3. A **leader** slot needs high load aptitude when anyone eligible has it.
4. The same preferences apply inside the best role (tolerance, continuity for the principal slot, weekly variety, deterministic tie-break). Declared target lifts
   keep their lead: a preference never displaces a declared lift, and a discouraged exercise that a declared lift needs stays.
5. Nothing learned about hypertrophy is applied to strength.

### 1.4 Common behaviour

* **Deterministic.** The same inputs give the same order. The seed enters only through the tie-break.
* **Hard constraints first.** Material, exclusions, limitations and level are applied by the generator before the model sees a hole; the model never widens
  them.
* **History.** The model receives the previous block's exercises (continuity and renewal) and the tolerance state (already computed from the last 40 sessions
  inside 84 days; see 1.6). It reads no history itself.
* **Unknown and not evaluated.** A cell without grounds is Not evaluated and neutral. A hole the model cannot rank is left to the generator and reported as not
  comparable. The rule never invents a classification and never falls back silently to the legacy integer.
* **Traceability.** Every decision carries the equivalence set, the order, the decisive criterion and a trace string; the rule version and the set hash identify
  what decided.
* **Compatibility.** The rule in force is untouched. The candidate reaches the generator only through the neutral steering seam, and only in evaluation.

### 1.5 Material (D-29, implemented)

The equipment list of a profile keeps being a list of strings, and four answers are now told apart without a migration:

| Answer | List | What the generator does |
|---|---|---|
| Nobody said anything | `[]` (or missing) | No filter, as always |
| Everything can be used | `["any"]` | No filter; the profile says it was a statement |
| Nothing available | `["none"]` | Only exercises that need no material |
| These items | `["dumbbell", "bench"]` | Exactly those items |

`any` and `none` give way to a list of named items, and both together are refused. "Not evaluated" is not an answer of the person: it describes an evaluation that
did not apply the material filter, and belongs to the observation. Old plans and clients keep their behaviour: an empty list never meant "has nothing".

### 1.6 History and tolerance (INC-134)

The tolerance memory is documented as 84 days, six exposures and two complaints. The plan service reads only the **last 40 logged sessions** before applying
the window, so the effective horizon is the smaller of the two: 84 days for up to three sessions a week, 70 days at four, 56 at five and about 47 at six. The
cap is named for the load references that share the query (an inference: no document states it as a tolerance decision). Changing it changes what the plan discourages in production, so it is a
proposal (D-32), not part of this delivery. Continuity and renewal read only the previous block; they have no relation to the 40/84 window.

### 1.7 Redundancy and diversity

Seven relations are told apart: same exercise; very close variant; mechanically different variant (nearly the same muscles with a stated difference in pattern,
mechanic, emphasis or function); partial overlap; complementary; distinct; not evaluable. Two exercises are never called equivalent because they share a pattern, a
name or a muscle group. The catalog cannot read the resistance profile, the range of motion or the muscle length at peak tension, so a pair that differs only
there is called a very close variant: "a different variant of the same job" cannot be told from "a close variant" with the data that exists. Adding those fields
is a data decision (D-33), not a modelling one.

### 1.8 Decisions

| Id | Decision | Status |
|---|---|---|
| D-24 | The candidate is an input to shadow evaluation, not to activation. | Accepted |
| D-25 | Curation of the classification: **replaced** by D-31 (priority by measured yield). | Replaced |
| D-26 | Rule parameters as a separate versioned manifest. | Rejected: after D-27 the rule has no free parameter; the version and the set hash identify it |
| D-27 | The strict hierarchy may yield to accessory renewal from the contiguous tier. | **Rejected for this version** (see 1.9) |
| D-28 | The rule inside the generator's flow only after D-27. | Accepted as done: the evaluation runs inside the flow through the seam (D-30); a productive use needs its own authorisation |
| D-29 | Own representation for unknown material. | Accepted and implemented (1.5) |
| D-30 | The neutral steering seam. | Accepted (F5.9) |
| D-31 | Curate first the tiers that decide most accessory holes with a single member. | **Resolved in F5.11 (see `catalog-curation-d31.md`)**: the biceps cells re-grounded without moving tiers (incline curl High, preacher curl Medium, provisional), no exercise added, the remaining single-member tiers documented as real scarcity |
| D-32 | Read the tolerance memory by date (84 days) instead of through the 40-session cap. | Pending a real dependency: it changes production behaviour and needs its own authorisation |
| D-33 | Do not add resistance-profile, range-of-motion or muscle-length fields to the catalog now. | Accepted: no validated source; evaluation keeps declaring the limit |
| D-39 | F9 readiness (see `f9-activation-readiness.md`): the candidate is not ready to activate. Blockers: no production consumer, no storage of the candidate in the sealed priority model, no publication/activation/rollback operation. Owner decisions pending: productive use (D-28) and acceptance of the strict hierarchy. | Proposed |
| D-40 | F9.1–F9.4 implemented (see `f9-implementation.md`): the candidate is storable (objective section of the priority model, rule `f5.7-candidate-1`, no migration), consumed in production code through the neutral steering seam only when the configuration in force names it, and publishable, activatable and revertible by the console command `--engine-config`, hash-bound and **only on a database proven to be a disposable rehearsal one**: the command line cannot authenticate a role or an actor (declared roles were removed on 2026-12-24), so real operations stay blocked until an authenticated path exists. Not activated. D-28 and D-39b remain the owner's. | Implemented, not activated |

### 1.9 Why D-27 is rejected

* 68 % of the accessory holes of hypertrophy have a best tier with one member; those holes repeat in 99 % of the cases, and the rest repeat much less. Inside a
  tier the renewal works: no accessory repeated while an unused peer of the same tier existed.
* Taking the contiguous (Medium) tier lowers the repetition (80.7 % to 62.8 % with a bound of two blocks), but the exercises it brings change **which portion of
  the muscle is trained**: the lateral deltoid is trained directly in 75 % of the blocks instead of 87 %. Asking the replacement to keep the stated function of what
  it replaces leaves **no valid alternative** with this catalog.
* The gain in distinct stimulus families is about 10 %, and it is not shown to be a gain in stimulus; the groups and functions covered do not change.
* The cause is the granularity of the classification, not the rule. Reopening needs either wider curated tiers (D-31) or catalog data that tells a different
  variant from a close one (D-33). The hypothesis, with a bound of two consecutive blocks, the contiguous Medium tier only, no discouraged exercise and no close
  variant, is kept in the test project as the evidence.

## Part 2. Technical specification

### 2.1 Components

| Component | Project | Role |
|---|---|---|
| `PriorityCandidateSet`, cells, roles | `Trazo.Application/EngineConfig` | Candidate data; immutable, versioned, hashed |
| `PriorityCandidateSelector` | `Trazo.Application/EngineConfig` | The pure hierarchical rule; no engine code calls it |
| `ISelectionSteering`, `SteeringPoint` | `Trazo.Training` | Neutral seam: which eligible exercise a hole should take (D-30) |
| `EquipmentAvailability`, `EquipmentState` | `Trazo.Application/Planning` | Meaning of the equipment list (D-29) |
| Sequential evaluation, study, redundancy judgement | `Trazo.UnitTests/EngineConfig/Sequential` | Two independent four-block walks of the real generator; the D-27 study |

### 2.2 Contracts

* `PriorityCandidateSelector.Decide(set, gap, facts)` returns a `PriorityDecision` (selected id, decisive criterion, equivalence set, order, provisional flag,
  trace). It reads no clock, random source or database; every comparison ends in a total order.
* `ISelectionSteering.Prefer(point)` returns an eligible id or null. The answer is honoured only if it is eligible and the generator still applies time and
  ceilings; a null, ineligible or throwing answer changes nothing.
* The equipment list is persisted unchanged (`AvailableEquipment`, a JSON array). The only new reserved entry is `any`; `none` already existed.
  `HasRequiredEquipment` treats `any` as everything, so a list with `any` filters nothing.

### 2.3 Versioning and compatibility

The candidate keeps `f5.7-candidate-1` and its set id; the engine stays 0.42.0. No migration, seed, catalog or coefficient changes. A client that never sends
`any` is unaffected.

### 2.4 Evaluation and tests

The evaluation reuses the F5.9 walks: walk A is the rule in force, walk B the same generator with the rule deciding each hole through the seam, and a control
runs the rule in force from B's state. The D-27 study varies only continuity, renewal and the tier next to the best one. Reports are deterministic (same SHA-256
in independent processes). Tests pin: the four material answers, the parser, no change without steering, no avoidable repetition inside a tier, the reasons for
rejecting D-27, deltoid-portion coverage, the leg-curl classification, the tolerance horizon by training frequency, and that no production file knows the
candidate, the study or the hypotheses.

### 2.5 Limits

Every classification is a proposal without professional validation; histories are synthetic and say nothing about how real people train; the redundancy
judgement cannot read resistance profile, range of motion or muscle length. No result here shows that the model improves hypertrophy or strength.

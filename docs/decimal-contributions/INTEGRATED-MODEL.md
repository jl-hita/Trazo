# Integrated model: participation, magnitude, resolution and hypertrophic potential (F12.16)

Status: **candidate layer, inert**. Nothing in this document is read by the engine, by a selector, by the statistics or by any configuration. No coefficient moved, no set was published, sealed or activated, and the active priority rule (F5.7) is untouched. Registry version 10 and proposal edition 8 are unchanged.

Two levels of reading: part A is functional (no code needed), part B is technical (types, validators, flows, contracts, dependencies). Generated evidence: [proposal/INTEGRATED-MODEL.txt](proposal/INTEGRATED-MODEL.txt) and [proposal/EVALUATION-V10.txt](proposal/EVALUATION-V10.txt); decisions D-97 to D-104 in [research/RESEARCH-V10.md](research/RESEARCH-V10.md).

---

# Part A. Functional level

## A1. The definitive conceptual model

Until now one number per exercise and muscle tried to say five different things. They are now separate:

| Concept | Question it answers | Where it lives |
|---|---|---|
| **Participation** | Does the muscle take part in the exercise, and how? | role: principal, relevant synergist, marginal, not involved, unknown |
| **Magnitude** | How much does one set count for that muscle, relative to a reference? | the equivalent-set weight, when it can be justified |
| **Resolution** | How well is that magnitude known? | quantified, reasoned estimate, provisional low-confidence, participation shown but magnitude not estimable, not evaluated |
| **Evidence** | What supports the statement? | the registry (sources, links, inferences) |
| **Hypertrophic potential** | How valuable is a hard set of this exercise for this muscle, in itself? | High, Medium, Low, NotEvaluated; independent of what a programme needs |

The programme priority (what a plan needs: redundancy, fatigue, time, equipment, continuity) and the functional role of an exercise are other dimensions again and are not part of this model.

## A2. What the percentage means

The percentage is an **equivalent-set weight**. 100 % means one set of the exercise counts as one set of the reference exercise for that muscle (or portion); 50 % means it counts as half a reference set. It is a counting convention. It is not a percentage of muscle growth, not an exact physiological prediction and not an additive model of hypertrophy. A 50 % of the biceps is not comparable with a 50 % of the chest, because each muscle has its own reference.

## A3. The five states of a relation that must never be mixed

1. **Does not participate**, on stated grounds (reasoned; no number).
2. **Participates, magnitude not estimated**: there is a reason to say the muscle works and none to say how much. No number is invented.
3. **Participation unknown**: nobody knows. This is not a "no" and not a zero.
4. **No relation declared**: the catalogue says nothing about that pair. Not a "no" either.
5. **An explicit zero**: only with a stated meaning (no relevant participation). Never the way to say "unknown".

Today the catalogue has 273 positive relations and 42 marginal participations with no number; 132 pairs have nothing evaluated.

## A4. References: what "100 %" means for each muscle

Fifteen reference families are defined, one per muscle or portion ([table](proposal/INTEGRATED-MODEL.txt)). **None is established**: no growth trial compares equivalent sets of two exercises for any muscle. Eight are provisional conventions with low confidence (for example, the horizontal press for the chest, the pull-up or pulldown for the lats, the lateral raise for the lateral deltoid only). Seven are not established, and for those no relation can be called reasoned or quantified: upper back (trapezius upper, middle, lower and rhomboids are not interchangeable), deltoids as a group, calves as a group, abdominals, obliques, adductors and forearms. A reference that is not established names no exercise; naming one would be a guess.

## A5. How well each number is known

Of the 262 relations that carry a number: **78 are reasoned estimates** (per group in [the report](proposal/INTEGRATED-MODEL.txt); only chest, biceps, triceps, quadriceps, hamstrings and glutes can have them, because only they have a usable reference) and **184 are provisional low-confidence**, which are the inherited working values. **None is quantified**, because quantifying needs an established reference and a data interval no wider than 0.4. Eleven relations carry no number because their magnitude is not estimable.

A range is only ever called what it is. All ranges today are **judgement ranges** derived from the rule that classifies each relation (the class sets a band); none is a statistical interval. The scale of tenths stays as a storage format; it says nothing about precision, which is carried by the resolution.

## A6. The 14 inherited values above their range

Each inherited 100 % that the evidence puts above its range was reviewed one by one ([table](proposal/INTEGRATED-MODEL.txt)). None is reduced and none is kept automatically; the proposal is a state in the candidate layer and the numeric set does not change.

| Relations | Proposal | What would resolve it |
|---|---|---|
| plank, side-plank, dead-bug, hanging-knee-raise, hanging-leg-raise, lying-leg-raise, captains-chair-knee-raise (abdominals); cable-pallof-press (abdominals and obliques) | participation kept, magnitude **not estimable**: the trunk has no reference family, so "100 %" has no meaning for it | growth evidence for trunk work and a trunk reference; for side-plank and pallof/abdominals, evidence of participation first |
| face-pull and band-pull-apart (deltoids) | participation kept, magnitude **not estimable** at group level | a posterior-deltoid portion reference and a measurement against it |
| seated-calf-raise and seated-dumbbell-calf-raise (calves) | **keep 1.0, flagged provisional**, by the owner decision of F12.14 | subdividing calves into gastrocnemius and soleus and a growth trial per portion |
| sumo-deadlift (adductors) | **keep the inherited value, flagged provisional** | a direct measurement of the adductors in sumo against conventional deadlift with a growth outcome |

## A7. Hypertrophic potential

The candidate rule grades the potential of an exercise for **a muscle** and never reads a magnitude (the input has no field that could carry one). It fixes the problems of the active rule:

* Isolation is not penalised: seven isolation exercises with direct growth evidence for the muscle move from Medium to **High** (lateral raise in four variants, cable curl, dumbbell fly, leg-press calf raise).
* A High that rested only on low-confidence reasoning is capped at **Medium**: ten cells (overhead presses and chest-supported rows for the deltoids and upper back). Low confidence is not High by default. This removes the inversion in which the overhead press was Priority and the lateral raise only Alternative for the lateral deltoid.
* **NotEvaluated stays NotEvaluated**, never Low; nobody falls to Low.
* Synergists with demonstrated participation are eligible: fourteen with direct growth evidence are graded Medium at most (adductors in squats and leg presses, triceps in the bench press, biceps in pull-downs and rows); a synergist is never High; the rest stay not evaluated.
* A compound is not rewarded for involving more muscles; the input has no count of muscles.

Final counts over the 204 target cells: High 47, Medium 104 (94 kept and 10 capped), Low 24, NotEvaluated 29 (the active rule has 50 High and 101 Medium).

## A8. What changes for a user today

**Nothing.** The candidate layer is not connected. The evaluation of the 134 scenarios shows what would happen if it were (part B).

---

# Part B. Technical level

## B1. Types, namespace and contracts

Namespace `Trazo.Training.Calibration` (project `Trazo.Training`, folder `Calibration/`). No other namespace refers to it (a test scans every source file) and it does not reference the application or infrastructure layers.

| Type | Role |
|---|---|
| `MuscleParticipation` | NotInvolved, Principal, RelevantSynergist, Marginal, Unknown |
| `MagnitudeResolution` | Quantified, ReasonedEstimate, ProvisionalLowConfidence, ParticipationOnlyMagnitudeNotEstimable, NotEvaluated |
| `IntervalKind`, `EstimateProvenance`, `ZeroMeaning`, `ReferenceStatus` | the kind of range, the origin of a value, the meaning of an explicit zero, the status of a reference |
| `StimulusReference` | a reference family: muscle, optional portion, status, definition, reference exercises, evidence ids, confidence, limitations, version |
| `StimulusMagnitude` | value on the scale of tenths, optional low, high and kind, reference id, provenance, method, zero meaning |
| `RelationEstimate` | exercise, muscle, portion, participation, optional magnitude, resolution, basis, evidence ids, note |
| `RelationEstimateValidator`, `StimulusReferenceValidator` | the invariants below; report every problem, repair nothing |
| `EquivalentSetWeight`, `WeightPolicy`, `WeightReading` | how a consumer reads a relation: the value or none, plus the flag "participation without a number" |
| `LossyLegacyProjection`, `LegacyContributionAdapter` | the only place where a relation becomes a single number again, and the reading of legacy values into the vocabulary |
| `RelationEstimateSet` | the companion set: canonical text, SHA-256 hash, projection to the numeric set |
| `HypertrophicPotentialRules`, `PotentialInput`, `PotentialDecision` | the candidate potential rule `P2-candidate-1` |

### Invariants enforced by the validator (each refusal has a test)

* A numeric zero exists only for a **NotInvolved** muscle with a stated zero meaning; an unknown participation never carries a zero; a value above zero never carries a zero meaning.
* A muscle that is NotInvolved needs the ground on which it is stated, carries no value above zero and cannot be participation-only.
* **Participation-only** and **NotEvaluated** relations carry no magnitude; participation-only needs a participation that is shown.
* A range is complete (low, high and kind) or absent, and contains the value inside 0 to 1; a statistical interval says how it was computed.
* **ReasonedEstimate** needs evidence, a value that was checked (not merely inherited), a reference of the **same muscle and portion** and that is not NotEstablished; its range is judgement or extrapolation, never statistical; it cannot rest on an unknown participation.
* **Quantified** needs an **Established** reference and an observed or statistical interval no wider than 0.4.
* **ProvisionalLowConfidence** carries its value, is never a measured ratio and, with an unknown participation, only an inherited value may stay.
* A reference that is not established names no exercise; an established one needs evidence and cannot have low confidence; limitations and a version are required.

## B2. Reference architecture: recommendation

Three options were analysed.

| Option | Verdict |
|---|---|
| Put participation, resolution and reference inside the immutable contribution set | **Rejected.** The set is `exercise → muscle → decimal`, its canonical text and hash feed the configuration manifest, the validators (V-C04 scale), the providers, the history stamps and the shadow comparison. Changing its content changes what a hash means. |
| Keep references as a versioned manifest only | Insufficient: a reference is a definition tied to the relations that use it and must be sealed with them. |
| **A companion set**, immutable like a contribution set, holding relations and references, with its own canonical text and hash, bound to the hash of the numeric set it projects to | **Recommended.** The numeric set and its hash do not change; a configuration with no companion reads exactly what it read; the lossy projection is explicit and checkable. |

Implemented: `RelationEstimateSet` (schema id `relation-estimates/1`), its canonical text, hash, projection, validation. **Not implemented** (needs authorization): a manifest field that points to a companion (manifest schema 2), storage, publication, sealing and activation of companions, and any consumer.

## B3. Scale, intervals and resolution

* Tenths stay as the storage format (eleven values, 0.0 to 1.0, `MuscleContribution.OnScale`). They are a format, not a claim of precision.
* Precision is carried by **resolution** and by the **kind of range**, so an engine can tell a reasoned estimate from an inherited working value even when both read 0.5.
* The F12.15 illustration (standard error of a ratio of about 0.08 to 0.13 for n of 10 to 30) rested on: a paired design, independent and roughly normal differences, an individual-difference SD of 2.5 points, a reference gain of 6 %, a delta-method approximation and a single reference exercise. It counts sampling error only, understates it at n of 10 (the error of the reference gain is not negligible there) and omits measurement error, between-study heterogeneity and the assumption that sets are equivalent. It is therefore an **illustrative lower bound on sampling error, not a statistical law**, and the model never stores a statistical interval that was not computed from data.

## B4. Audit of the use of coefficients

`TrainingStimulus.Of` is documented in the code as the **only** definition of effective volume; generation, balancing, adaptation, recovery, learning and statistics all read it. Consumers found:

| Consumer | How it reads the coefficient | Risk if semantics change |
|---|---|---|
| Weekly effective volume (`TrainingStimulus.Volume`, allocator `CalculateEffectiveVolume`) | sets × coefficient, summed per muscle | a new unit silently changes every total |
| Weekly targets (`BuildTargets`: 10 sets for beginners and the midpoints of the planning ranges 8–12, 10–16, 12–20; ceilings of 20; emphasis ceiling 18; learned increase of 2; maintenance at half) | compared with the effective volume | targets are expressed in the unit of the legacy 1.0 and 0.5 convention (the code cites fractional counting); a set that changes totals changes what a target demands |
| Selection (`TrainingExerciseSelection`, multi-muscle score `min(4, 2 × (count of contributions above zero − 1))`) | **counts** contributions above zero | giving any value, even 0.1, to a relation without one changes the score: this is why F12.15 saw 118 to 120 of 134 plans change |
| Alternatives, adaptation, recovery, load metrics, statistics, progress | the same function | same as volume |
| Primary-muscle role (`PrimaryMuscleRole`) | the catalogue's primary list, **never** the coefficient | none: role and size are already decoupled |
| Configurable muscles for targets | ten muscles; the core and the small stabilisers are excluded | the nine core relations and the two deltoid relations among the 14: the abdominals and obliques have **no weekly target**, so marking them not estimable cannot change a target |

**Direct, equivalent, per-portion and aggregate volumes.** Today the only quantity is the equivalent volume per muscle group (an aggregate over portions). Direct sets are those of the exercises that list the muscle as primary. Portion-level volume does not exist because the catalogue has no portions.

**Transition strategy** (not applied): (1) any consumer of the candidate layer reads through `EquivalentSetWeight` with an explicit policy; the default stays `IncludeProvisional`, which reproduces today's number; (2) a relation without a number is never added as a number and, as the evaluation shows, never as a "participation" either in the multi-muscle score; (3) before any numeric set that moves a value is activated, the weekly targets must be recalibrated in the new unit and the change shown per muscle; (4) a set is always read with the configuration that stamped it, so history is never recomputed; (5) the double-counting guard is a test: the volume of a plan read with the projection equals the volume read with the numeric set.

## B5. Historical compatibility and migration

* Active configuration 1, engine 0.42.0 and every sealed set are not read or changed. The adapter reads a legacy set into the vocabulary and projects it back **identically**: its hash stays `1f18485ab8a3b807` (test and evaluation).
* A legacy zero is read as "participation unknown, not evaluated", because a legacy set does not say whether a zero was evaluated. A pair the legacy set does not state is "not declared".
* **Decision: compatible evolution**, not a new numeric schema. The companion set adds information beside the numeric set; the numeric set keeps its schema, scale validation and hash. A manifest schema version 2 will be needed only when a consumer reads a companion.
* Serialization: the companion has a canonical text (invariant culture, escaped separators, sorted rows) and a hash that changes with any field; tests cover order independence and sensitivity. Persistence, API, admin panel and Android were **not** touched; no external contract changes.
* Not run: PostgreSQL, publication, activation and rollback, because nothing was added to them.

## B6. Evaluation of the 134 scenarios

Real generator, 134 scenarios (65 hypertrophy, 69 strength), five variants, reproduced in two independent processes ([EVALUATION-V10.txt](proposal/EVALUATION-V10.txt)).

| Variant | Plans that differ | Selection differs | Effective sets per week | Unexplained | Failures |
|---|---|---|---|---|---|
| A legacy | 0 | 0 | 105.52 | 0 | 0 |
| C1 adapter round trip | **0** | 0 | 105.52 | 0 | 0 |
| C2 plus 42 participation-only relations | **0** | 0 | 105.52 | 0 | 0 |
| C3 the 11 not-estimable relations carry no number | 94 | 89 | 104.74 | 0 | 0 |
| C4 only reasoned estimates count (stress test) | 134 | 134 | 58.82 | 0 | 0 |

What it shows, and what it does not:

* C1 and C2 satisfy the invariants: the historical set reproduces the original results exactly, and a participation without a number does not change a plan (unknown is not a number; an absent relation is not no participation).
* C3 is the **cost of honouring the new state** if a consumer were connected: 94 plans change, mainly because the face pull, with no deltoid number, enters 94 plans instead of 42 and the incline y-raise leaves 85; the deltoids lose 0.51 effective sets per week on average and the upper back 0.28. All 94 contain an exercise the variant touches (no unexplained change).
* C4 is a stress test that shows why a "reasoned only" policy cannot be the default: it removes every inherited value, 134 plans change and volume falls 44 %.
* The priority change is **not** a contribution change: the candidate potential alters 17 target tiers and grades 14 synergists, is read by no selector and so leaves every plan above identical; the set hashes are those of the numbers alone.
* A difference, or its absence, is a statement about the generator over these scenarios. It says nothing about the validity of any value.

## B7. What is implemented, prepared and not connected

| Item | State |
|---|---|
| Domain types, validators, adapter, projection, companion set, potential rule | **Implemented**, tested, inert |
| Reference families, relation companion for the 462 relations, tier changes, 14 proposals | **Generated** as documents and tests |
| Evaluation V10 and integrated model reports | **Committed**, reproducible |
| Manifest schema 2, storage, publication, sealing, activation of companions | **Prepared as a design**, not implemented |
| Connecting the potential to the selection (F5/F9) | **Not connected**; the active rule is unchanged |
| Recalibrating volume targets | **Not done**; prerequisite of any numeric set that moves values |
| Android, API, admin panel, PostgreSQL | **Untouched** |

## B8. Owner decisions pending

1. Approve the companion-set architecture (B2) as the target for the next phase, including the manifest schema 2.
2. Authorize connecting the candidate potential to the selection in shadow mode (it would change the selection when active).
3. Decide, in a future numeric set, the 11 relations whose magnitude is not estimable (keep the inherited value as a flagged working value, or remove it) after the trunk and posterior-deltoid references exist.
4. Decide the criterion under which a reference may become Established (for example, a growth trial that compares equivalent sets).
5. Authorize recalibrating the weekly targets before any decimal numeric set moves a value.

# Shadow evaluator of the integrated model (F12.17)

Status: **implemented and inert**. The shadow evaluator reads the legacy numeric set and the candidate layer of F12.16 side by side and reports what the new model would say and what would change. It writes nothing, is read by no generator, selector, statistic or configuration, and changes no coefficient, priority, volume target or schema. Registry version 10 and proposal edition 8 are unchanged.

Generated evidence (all reproducible, hashes below): [proposal/SHADOW-CATALOG.tsv](proposal/SHADOW-CATALOG.tsv) (one line per exercise-muscle relation of the active catalogue), [proposal/SHADOW-REPORT.txt](proposal/SHADOW-REPORT.txt), [proposal/EVALUATION-V11.txt](proposal/EVALUATION-V11.txt). Decisions D-105 to D-112 are in [research/RESEARCH-V11.md](research/RESEARCH-V11.md). The model itself is described in [INTEGRATED-MODEL.md](INTEGRATED-MODEL.md).

| Fingerprint | Value |
|---|---|
| Numeric set (legacy, active configuration 1) | `1f18485ab8a3b807` |
| Companion set (462 relations, 15 references) | `dc7bf0e593591209` |
| Shadow table (462 rows) | `08b39c3c0df11366` |
| Numeric set without the 11 non-estimable relations (policy B) | `6fb80ade64d88a10` |
| Evaluation V11 (134 scenarios) | `926c8304b7661c40` |

---

# Part A. Functional level

## A1. What the tool answers

For every exercise-muscle relation of the 153 active exercises it states: which muscles the exercise works and how (participation); how much equivalent stimulus can be estimated, if it can; how well that is known (resolution); what evidence stands behind it (and of what kind); which reference family is used; the intrinsic hypertrophic potential; what the legacy model said and why the new reading differs. When a figure cannot be estimated it says so; it never fills the gap.

## A2. What the catalogue looks like today (462 relations)

* **Participation:** principal 96, relevant synergist 59, marginal 42, not involved 15, unknown 250.
* **Knowledge:** 262 carry a number; 51 participate with the magnitude not estimated; 134 have an unknown participation and no number; 15 are reasoned as not participating.
* **Resolution:** 78 reasoned estimates, 184 provisional low-confidence (inherited working values), 51 participation-only, 149 not evaluated. None is quantified.
* **Evidence behind the relations:** direct hypertrophy 62, biomechanical 71, EMG or another non-hypertrophy dimension 19, anatomical inference 32, provisional judgement 63, insufficient 215. The absence of a study is recorded as insufficient evidence; it is never read as no participation.
* The number of every valued relation is the legacy number, unchanged (262 of 262). The only differences against the legacy reading are the 11 relations that carry no number.

## A3. Quality of evidence is not the same for every group

| Group | Relations with a number | With direct hypertrophy evidence | With a reasoned magnitude |
|---|---|---|---|
| Adductors | 14 | 78.6 % | 0 % (no reference) |
| Glutes | 34 | 47.1 % | 52.9 % |
| Hamstrings | 13 | 38.5 % | 38.5 % |
| Calves | 8 | 37.5 % | 0 % (no reference) |
| Deltoids | 23 | 21.7 % | 0 % (no reference for the group) |
| Chest | 18 | 16.7 % | 66.7 % |
| Biceps | 31 | 12.9 % | 64.5 % |
| Lats | 26 | 0 % | 0 % |
| Abdominals, obliques, forearms, upper back | few | 0 % | 0 % |

Direct evidence and a usable reference are different things: the adductors have the most direct evidence and no reference family, so none of their relations can be reasoned.

## A4. Hypertrophic potential

P2-candidate-1 grades 47 targets High, 104 Medium, 24 Low and leaves 29 not evaluated; 14 synergists are graded Medium. Reviewed cases: lateral raise (all variants), cable curl and dumbbell fly are High because they have direct growth evidence for the muscle; the overhead presses and the chest-supported rows are Medium because their High rested only on reasoning of low confidence; no compound is raised for involving many muscles; nothing falls from NotEvaluated to Low.

**A finding the evaluation exposes.** Of the 47 High cells, 11 rest on a relation whose registry evidence is insufficient (all have an inherited value of unknown participation). Their High comes from the active rule's reasoning (the stretch-loaded pulls of the lats), which the registry neither supports nor contradicts. The tool shows the confidence and the resolution next to every grade so this is visible; a stricter rule (cap at Medium when the registry evidence is insufficient) is proposed in D-112 and **not applied**.

**Synergist ceiling.** The ceiling of Medium for synergists is a conservative rule, not a physiological law. The alternative (a synergist may be High with direct growth evidence, a Solid or Reasonable foundation and a reasoned magnitude) differs from P2 in exactly three relations: triceps in the bench press, biceps in the lat pulldown and biceps in the single-arm dumbbell row. The ceiling is therefore not what keeps well-founded synergists from High in most cases; the remaining 11 graded synergists lack a reasoned magnitude or a sufficient foundation. P2 stays as the candidate rule.

## A5. Intrinsic priority and programmatic priority

They are two fields and nothing combines them. The intrinsic dimension is the potential (with its confidence and resolution); it can be not evaluated. The programmatic dimension is read from the plan: how much of the weekly target of the muscle is missing without the exercise (High from half, Medium for some, Low when the target is met without it); the number of other exercises for the muscle is reported apart as redundancy.

Over the 3,208 exercise-primary-muscle cells of the 134 plans: High potential with Low need 467; Medium potential with High need 215; High potential with High need 145. Examples of the first kind: squat for the glutes, pull-ups and pulldowns for the lats, when four or five other exercises already load the muscle. This is precisely the information a single score would hide.

## A6. The 11 relations without a magnitude: three policies

| | A: historical number for old consumers only | B: excluded from all volume | C: historical number kept as a marked fallback |
|---|---|---|---|
| Plans that change | 0 | **94 of 134** | 0 |
| Effective sets per week | 104.81 (new model reports none) | 104.74 | 105.52 (0.72 of them marked fallback) |
| Muscle-plans below target | 92 (+2) | 90 | 90 |
| Deltoids, effective sets per week | 8.99 | 9.19 | 9.70 |
| Upper back | 9.83 | 9.54 | 9.83 |
| Statistics and history | two truths: the generator and the report disagree | stamped sets would carry no number for the 11 | the number and its status are both stored |
| Selection and recommendations | unchanged | 94 plans change (56 exercises added, 95 removed over the battery) | unchanged |

**Decision (D-106).** C as the transition, B as the destination. C reproduces every plan and every historical result and makes the missing magnitude visible (0.72 marked sets per week out of 105.5). A is rejected as a final state because it keeps two accounts of the same sets. B is the scientifically honest end state, but it changes 94 plans, mostly because a no-number face pull stops competing with the deltoid exercises that carry one; it should be adopted only together with the recalibration of the deltoid and core targets and the portion references. The fallback must carry an expiry condition: it ends when the portion reference of the posterior deltoid and a trunk reference exist, or by owner decision.

## A7. The 14 inherited values

The semantic state of each is unchanged and the infrastructure holds, at the same time, the scientific participation, the unknown magnitude, the historical number and the trace of the decision (shadow report, section "14 inherited values"). The two seated calf raises keep 1.0 as a provisional working value by the owner decision of F12.14; their state (provisional low confidence, no reference family, equivalence not stated) says it is not a claim of demonstrated hypertrophic equivalence. Sumo deadlift for the adductors keeps its inherited value, flagged.

## A8. References: criteria to move up

Ten verifiable criteria; none asks for a number of trials. A reference is **provisional** when the unit, the defining exercises and the limitations are stated; **established** when, in addition, the longitudinal evidence, its quality and consistency, the comparability of protocols, the estimation of uncertainty and the applicability to the catalogue are all met (homogeneity and reproducibility may stay partial: a group may be established with a stated heterogeneity). The status does not depend on how many relations can be quantified.

Audit of the 15 families (declared status and status supported by the criteria coincide):

* **Eight provisional** (chest, lats, lateral deltoid, biceps, triceps, quadriceps, hamstrings, glutes): all lack the same things to be established: longitudinal evidence that compares the reference with another exercise in equivalent sets, consistency and comparability across protocols, an uncertainty computed from data and demonstrated catalogue applicability. The lats additionally have no direct hypertrophy evidence at all.
* **Seven not established:** upper back, deltoids as a group, calves, adductors and forearms lack an anatomical definition of a single family and reference exercises; abdominals and obliques have a partial definition and no reference exercise.

## A9. Volume and weekly targets

The weekly targets are expressed in the legacy unit (1.0 primary, 0.5 secondary). The matrix below does not change them; it says which groups can keep them provisionally and which cannot be recalibrated yet.

| Group | Reference | Reasoned magnitude | Secondary share of sets | Double-count exposure | Recalibration | Recommendation |
|---|---|---|---|---|---|---|
| Chest | provisional | 67 % | 0 % | Low | low priority | keep provisionally |
| Lats | provisional | 0 % | 0 % | Low | low priority | keep provisionally; the magnitudes are inherited |
| Upper back | not established | 0 % | 3 % | Low | not yet decidable | keep in the legacy unit |
| Deltoids | not established | 0 % | 0 % | Low | not yet decidable | keep in the legacy unit; needs portion references |
| Biceps | provisional | 65 % | 66 % | **High** | yes, once established | report equivalent volume beside the target |
| Triceps | provisional | 38 % | 75 % | **High** | yes, once established | keep provisionally; mostly credit from presses |
| Quadriceps | provisional | 55 % | 0 % | Low | low priority | keep provisionally |
| Hamstrings | provisional | 38 % | 14 % | Low | low priority | keep provisionally |
| Glutes | provisional | 53 % | 0 % | Low | low priority | keep provisionally |
| Calves | not established | 0 % | 0 % | Low | not yet decidable | keep in the legacy unit |

Biceps and triceps are the exposed groups: three quarters of the triceps volume and two thirds of the biceps volume are credited from exercises where they are not primary, and the credit is a 0.5 inherited from a role. Changing the unit of those two without recalibrating the targets would silently change what a target demands.

---

# Part B. Technical level

## B1. Architecture and data flow

The shadow evaluator lives in the authorised candidate layer, `src/Trazo.Training/Calibration/`, and nowhere else. It is a pure function:

```
ShadowInput  (catalogue id and entries, numeric set + its hash, companion set + expected schema,
              evidence per relation, potential inputs per relation)
   |  ShadowEvaluator.Validate    -> findings S01..S08
   |  ShadowEvaluator.Evaluate    -> rows (one per relation of an active exercise) + trace + fingerprint
   v
ShadowReport (rows, findings, SHA-256 fingerprint of the canonical table)  ->  TSV / text writers (tests)
```

| Type | Role |
|---|---|
| `ShadowInput`, `ShadowCatalogEntry`, `ShadowEvidence`, `EvidenceKind` | the neutral input: nothing in it refers to a database, a configuration or the generator |
| `ShadowEvaluator` | validates and evaluates; sorts everything ordinally; writes nothing |
| `ShadowRow` | participation, knowledge, magnitude, range and its kind, resolution, evidence kind, foundation, confidence, evaluation state, reference and its status, active potential, P2 and alternative potential, intrinsic priority label, legacy and candidate values, the difference, and four trace fields: data used, rule applied, what is unknown, what could not be decided, and the reason for the difference |
| `HypertrophicPotentialAlternative` | the synergist alternative, for comparison only |
| `ProgrammaticPriority`, `ProgrammaticContext`, `ExerciseAssessment` | the programmatic need and the two-field assessment; there is no combined score |
| `NonEstimablePolicy`, `VolumeAccounting`, `AccountedWeight`, `VolumeBucket` | the three policies and the buckets (equivalent, inherited, fallback, unquantified) |
| `ReferenceCriteria`, `CriterionAssessment` | the ten criteria and the status they support |

The numeric inputs of the fixture are built from the existing generators: the legacy set (hash `1f18485ab8a3b807`), the catalogue seed (155 exercises, 153 active), the calibration audit (evidence kind, foundation, confidence, state A to E) and the F5.7 candidate cells.

**Validation findings.** S01 hash correspondence of companion and numeric set (an unbound companion is a warning, a different hash an error); S02 schema; S03 companion validators; S04 catalogue compatibility (unknown exercise is an error, inactive exercise a warning); S05 coherence with the numeric set (a different number is an error, an undeclared numeric relation a warning); S06 unknown states, reported and never read as zero; S07 a relation measured against a reference that is not established; S08 potential rules. The real input is valid with only the informational finding S06.

**What was not built, on purpose:** a database reader, a manifest field that points to the companion (schema 2), storage of the companion, publication, sealing, activation, any change to the generator. A source scan in the tests refuses I/O, environment, database, application or infrastructure references inside the candidate layer, and refuses any reference to it from the rest of the product.

## B2. Comparison of models (134 scenarios, 11 variants)

Reproduced byte for byte in two independent processes. The generator only ever sees set A (legacy) or set B (without the 11 numbers); the other variants differ in accounting and grading, and the evaluation checks that their plans are A's.

| Variant | Set | Plans differ | Selection differs | Added | Removed | Effective sets per week | Unquantified sets per week |
|---|---|---|---|---|---|---|---|
| A legacy | A | 0 | 0 | 0 | 0 | 105.52 | 0.00 |
| B round trip | A | 0 | 0 | 0 | 0 | 105.52 | 0.00 |
| C new model, no change | A | 0 | 0 | 0 | 0 | 105.52 | 21.36 |
| D P2 in shadow | A | 0 | 0 | 0 | 0 | 105.52 | 21.36 |
| E synergist alternative | A | 0 | 0 | 0 | 0 | 105.52 | 21.36 |
| F priority separated | A | 0 | 0 | 0 | 0 | 105.52 | 21.36 |
| G policy A | A | 0 | 0 | 0 | 0 | 104.81 | 22.08 |
| H policy B | B | 94 | 89 | 56 | 95 | 104.74 | 21.82 |
| I policy C | A | 0 | 0 | 0 | 0 | 105.52 | 21.36 |
| J1 B with alternative and separated priority | B | 94 | 89 | 56 | 95 | 104.74 | 21.82 |
| J2 C with alternative and separated priority | A | 0 | 0 | 0 | 0 | 105.52 | 21.36 |

* No variant has a failure and none has an unexplained difference; the 94 plans of B all contain an exercise whose number changed.
* The 21 sets per week with participation and no number are the 42 marginal relations and the 11 non-estimable ones: this is the size of the unresolved gap that a quantified model would have to close.
* Direct sets per plan: 87.62 (A) and 89.07 (B). Coverage (muscles with at least one effective set) is 10.52 in every variant. Accessory repetition is read in V10; V11 reports the variation in selected exercises (added and removed).
* The potential and the programmatic need do not change a plan: no selector reads them. High-potential sets are 41.5 % of the sets of the plans (41.8 % with B).
* A difference between plans is not evidence of scientific improvement, and the absence of one does not validate any value.

## B3. Historical compatibility

* The adapter reads the legacy set into the vocabulary and projects it back with hash `1f18485ab8a3b807`; the old evaluations (V1 to V10) and their hashes are untouched.
* Binding: the companion is bound to the numeric set by hash (S01). Policy C is exactly the numeric set plus the marks of the companion; policy B is a different numeric set (`6fb80ade64d88a10`) and would be a new sealed set, never an in-place change.
* Sets stamped on plans keep being read with the configuration that stamped them; nothing here recomputes a history.

## B4. What a future activation would require (none of it is done)

1. Owner approval of the architecture and of the transition policy.
2. A manifest schema 2 with an optional companion pointer, a store for companions and their validation on publication (V-X protections and the F9 authentication controls untouched).
3. A reader of the companion in the engine providers behind the same shadow comparison that exists for the contribution set, run on the real configuration in shadow mode.
4. A decision on the 11 relations (keep the fallback with an expiry, or exclude) with the targets of the deltoids and core recalibrated first.
5. A decision on the synergist ceiling and on the cap of High for insufficient evidence.
6. Recalibrated weekly targets for biceps and triceps before any numeric set that moves a value.
7. A test environment run (PostgreSQL, publication, sealing, activation, rollback) on a verified disposable database.

## B5. Scientific limitations

* Evidence types are not interchangeable: EMG is not growth, a biomechanical argument is not a trial, and a judgement range is not a confidence interval.
* No reference family is established; "quantified" is unreachable today. The equivalent-set weight is a counting convention.
* The need levels (half and some of the target) and the double-count thresholds (15 % and 35 %) are indicative thresholds of the tool, not physiological values.
* The 134 scenarios are a battery of the generator, not a population of users.

## B6. Owner decisions pending

1. Adopt the transition C with B as destination, and the expiry condition of the fallback (D-106).
2. Authorise a shadow run of the evaluator on the real configuration (read-only), once the manifest schema 2 is designed.
3. Decide whether the synergist alternative replaces the P2 ceiling for the three relations it lifts (D-111).
4. Decide whether High potential with insufficient registry evidence is capped at Medium (D-112).
5. Authorise the recalibration work for biceps and triceps targets (D-110).
6. Decide who and how may declare a reference established (D-107).

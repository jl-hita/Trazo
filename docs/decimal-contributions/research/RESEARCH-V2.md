# Research of 2026-12-25: better evidence for the relations that move the generator most

Registry version 4 and the decimal proposal, edition 2. Everything here is a proposal for review: **no real coefficient, set or configuration was changed, nothing was published, sealed, activated or deployed, and the priority model was not touched.**

Base: `main` at `6f30fdd1`, after the integration of #428 to #435 by merge commits (Backend CI green after each). Edition 1 of every report is kept as it was (`proposal/COEFFICIENTS-V1.*`, `EVALUATION-ABCDE.txt`, `SENSITIVITY.txt`, `candidate/EXPERIMENTAL-SET-V1.json`; the registry of version 3 and its generated reports are under `docs/muscle-evidence-registry/history/registry-v3/`).

## What was done

1. **Inventory** of the 35 relations whose one-tenth variation moves more than 20 of the 134 plans, with the 16 whose foundation was below the owner's threshold marked: [PRIORITY-INVENTORY.md](PRIORITY-INVENTORY.md) and its JSON, tied to the sensitivity report and to both registries by `PriorityInventoryTests`.
2. **Retrieval and reading** of the 13 sources that back direct hypertrophy links and were known only by abstract, and of further open sources: [SOURCES-REVIEW.md](SOURCES-REVIEW.md).
3. **Search** for studies the registry did not have, by relation: five sources added, none of them replacing an existing one.
4. **Registry version 4** (`docs/muscle-evidence-registry`): sources, evidence links and inferences revised, with the earlier state of every revised inference kept in its `previous` field.
5. **Sheets** for 43 relations (the 35 and eight more whose evidence changed): [RELATION-SHEETS.md](RELATION-SHEETS.md).
6. **Proposal edition 2** built by the same rule on the new registry (`proposal/COEFFICIENTS-V2.*`), and its evaluation with the real generator (`proposal/EVALUATION-V2.txt`).

## What the new evidence changed

| | Version 3 | Version 4 |
|---|---|---|
| Sources | 93 | 98 (RX-0004 to RX-0008 added) |
| Sources read beyond the abstract | 15 | 25 (eight read from an open copy: REF-0001 and REF-0039 as preprints, REF-0006, REF-0017, REF-0024, REF-0026, REF-0036, REF-0037; and two new sources, RX-0007 and RX-0008, read partly) |
| Sources known only by abstract | 75 | 70 |
| Evidence links | 366 | 380 (14 added) |
| Inferences revised | - | 25 |
| Foundation Solid / Reasonable / Weak / Insufficient | 9 / 115 / 104 / 251 | 9 / 115 / 105 / 250 |
| Evidence state Direct / Indirect / Inferred / NotEvaluated / Absent | 143 / 20 / 73 / 51 / 192 | 145 / 31 / 65 / 47 / 191 |

Revised inferences, by what changed:

* **Evidence state improved (15 relations).** Absent to Direct: bulgarian-split-squat / Quadriceps (Wang 2026; class Unknown to Principal, foundation Insufficient to Weak). Inferred to Direct: cable-overhead-tricep-extension / Triceps (Maeo 2023) and lat-pulldown / Biceps (Gentil 2013). Not evaluated to Direct: db-fly / Chest (Dell'Avanzi 2026). Inferred to Indirect: chin-ups, pull-up and v-bar-lat-pulldown / Biceps (Gentil 2013), overhead-tricep-extension and tricep-pushdown / Triceps (Maeo 2023) and seated-dumbbell-calf-raise / Calves (Kinoshita 2023, already in the registry). Not evaluated to Indirect: cable-fly, machine-chest-fly and pec-deck / Chest (Dell'Avanzi 2026).
* **An earlier link corrected (2 relations).** hip-adduction and side-lying-hip-adduction / Adductors had two trials linked as Direct evidence; both trained the Copenhagen adduction exercise, not these. The links are Indirect now and the two trials disagree (+17.8 % in 45 men; no effect beyond usual training in 12 players). The foundation Reasonable is kept (the principal role of the adductors in an adduction exercise is anatomical) and the conflict is written in the inference. No value moves.
* **Limits written down (9 relations).** Seven without evidence now say what was searched (the upper-back rows, the Y raise, the Bulgarian split squat and the deadlift for the glutes); the two Romanian deadlift relations say that the hypertrophy trial trained the stiff-leg deadlift.

No relation moved from an insufficient to a sufficient foundation: **124 of 479 relations have a sufficient foundation in both versions; 355 stay provisional.** The one relation that left Insufficient (Bulgarian split squat / Quadriceps) went to Weak, which still does not allow a change.

## The decimal proposal, edition 2 against edition 1

Same rule (owner's F12.3-1): a foundation of Solid or Reasonable is the minimum, a value moves only if the legacy value is outside the plausible range of its class and the evidence is traceable to a source graded Moderate or High.

| | Edition 1 | Edition 2 |
|---|---|---|
| Relations | 479 | 479 |
| Inherited with support / provisional / pending evidence / not evaluable / proposed change | 121 / 217 / 133 / 7 / 1 | 121 / 217 / 132 / 7 / 2 |
| Confidence High / Medium / Low / Very low | 9 / 115 / 104 / 251 | 9 / 115 / 105 / 250 |
| Values the rule moves | 1 (seated-calf-raise / Calves 1.0 to 0.7) | 2 (adds seated-dumbbell-calf-raise / Calves 1.0 to 0.7) |

**The one new proposed change** comes from linking Kinoshita 2023 (full text, a 14-participant within-participant trial of the seated machine calf raise: gastrocnemius +1.7 % lateral and +0.6 % medial, soleus +2.9 %, against +12.4 %, +9.2 % and +2.1 % standing) to the seated dumbbell calf raise as an **Indirect** link. It makes the relation traceable, and the rule then proposes the reference value 0.7 that the proposal of 2026-12-20 already held. What the extrapolation rests on: the same knee position (the gastrocnemius shortened); what it leaves open: the loading device, and a 0.7 that mixes a nearly absent gastrocnemius with a soleus that grows as much as standing. It is a judgement of this review, flagged as such, not an approval.

**What did not change.** No Weak or Insufficient relation changed a value: where the new evidence is indirect or extrapolated (the pull-ups, the cable fly) the foundation stays where it was and the legacy value stays provisional or retained inside its range.

## Evaluation with the real generator (134 scenarios)

Variants: A the legacy set (provisional values kept), P1 the experimental values of edition 1 (the prior proposal), P2 the edition 2 values where the foundation is sufficient, P3 the rule's own proposal of edition 2 (the conservative one).

| Variant | Relations changed | Plans that differ from A | of which only in the selection | Effective sets per week | Muscles with work | Hinge exercises | Accessories | Plans unexplained | V-X effect |
|---|---|---|---|---|---|---|---|---|---|
| A legacy | 0 | 0 | 0 | 105.52 | 10.52 | 8.00 | 40.78 | 0 | 0 |
| P1 prior | 7 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0 | 0 |
| P2 updated | 8 | 61 | 8 | 105.24 | 10.52 | 8.00 | 40.90 | 0 | 0 |
| P3 conservative | 2 | 37 | 4 | 105.46 | 10.52 | 8.00 | 40.78 | 0 | 0 |

* Coverage and hinges do not move in any variant; superset pairs stay 0 in the scenarios. The 8 changes of P2 are the 7 of P1 plus the seated dumbbell calf raise; P2 and P1 differ in 37 plans, all explained by that relation.
* The effect is volume, not quality: re-reading the plans of A with P2 lowers effective sets per week by 1.14 (the statistics, if P2 were in force for old workouts, which it would not be: each workout keeps its own configuration).
* No plan differs for a reason outside the relations a variant changes (0 unexplained in all), and the V-X effect is 0 because every changed value is of a relation the lists already name: the coefficient effect is separate from V-X by construction and by measurement.
* More coverage is not claimed as more hypertrophy; no value was chosen to make plans look better.

Sensitivity is the one of edition 1 (the legacy set moved by a tenth) and does not depend on the registry; what changed is the foundation column of one relation, and the inventory carries both versions.

## High-sensitivity relations that still lack sufficient foundation

Sixteen relations moved more than 20 plans with a foundation below the threshold in version 3. **All sixteen are still below the threshold** (the 35 are in [PRIORITY-INVENTORY.md](PRIORITY-INVENTORY.md)). What exists for them:

* **Upper back** (seated cable row 62 plans, incline Y raise 52, barbell row 46, single-arm row 35, face pull 22): no trial located; the meta-regression has no direct trapezius exercise and the review of muscle length lists the trapezius and the latissimus as not studied. Priority 1 for the next research round: they have the largest effect with the least support, and the answer may be a smaller value or a split of the group, which the evidence cannot yet say.
* **Deltoid presses** (dumbbell shoulder press 56, overhead press 33, face pull 25): surface EMG and anatomy only; there are anterior deltoid thickness trials of the barbell shoulder press inside the meta-regression, which should be identified and read.
* **Biceps in pulling** (chin-ups 53, pull-up 42): one untrained trial of the lat pulldown, now linked as Indirect evidence; the class in the registry (Principal for chin-ups) and the legacy 0.5 disagree and the evidence cannot say which is right.
* **Triceps in the presses** (dumbbell shoulder press 50, overhead press 31): a counting convention of the meta-regression, nothing per exercise.
* **Deadlift** (hamstrings 41, glutes 28) and **Bulgarian split squat / Glutes** (32): force models and EMG; no trial that isolates the exercise for that muscle. **Hammer curl / Biceps** (28): none.

Where the evidence cannot resolve a tenth (sixteen sufficiently founded relations with a plausible range of 0.3 or more that still move plans, for example the triceps and biceps synergist values at 0.5), more studies of the same kind will not help: the question is what a synergist set is worth, which the meta-regression answers only as a convention (half a set beat none and a whole set).

## Decisions that need the owner

1. Whether to keep the one new proposed change (seated dumbbell calf raise, 1.0 to 0.7) or to require a trial of that exact variant first. Nothing is approved either way.
2. Whether the registry class Principal for chin-ups / Biceps against a legacy 0.5 should be reviewed as a contradiction before any value is considered.
3. Whether to read by hand the five legally open sources that could not be retrieved automatically (REF-0012, REF-0043, REF-0030, REF-0011, REF-0023) and the three closed ones (REF-0004, REF-0009, REF-0022).
4. Whether the activation route for a coefficient set (the F9 policy admits only `legacy` and `priorities`) should be extended, still pending from the previous delivery.
5. Whether to snapshot the exercise lists with each prescription (D-52).

## Limits

Eight sources were read partly and from open copies, three of them preprints or accepted versions: what was read is stated in each source. Abstract-level additions (RX-0004 to RX-0006) were not read beyond the abstract. The search covered Europe PMC, OpenAlex and Semantic Scholar; publishers' own searches and Google Scholar were not usable. The simulation is of the selector on synthetic scenarios. A source graded Moderate is a single trial or a review of one; duration and sample size are not in the normalised fields of the registry and are stated in the notes where known.

## Reproduction

`dotnet test --filter "FullyQualifiedName~EvidenceRegistry|FullyQualifiedName~DecimalContributions"` compares every generated file with a fresh run; `TRAZO_DECIMALPROPOSAL2_WRITE=1`, `TRAZO_PROPOSALEVAL2_WRITE=1`, `TRAZO_F122_WRITE_REPORT=1`, `TRAZO_F123_WRITE=1` and `TRAZO_F126_WRITE=1` regenerate them. The edition 2 evaluation was identical in two processes.

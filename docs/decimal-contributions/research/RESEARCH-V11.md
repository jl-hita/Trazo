# Research round 10 (F12.17): shadow evaluator, comparison of models, calibration of the catalogue

Registry version 10 and proposal edition 8 are unchanged. Nothing is connected, approved, published, sealed or activated. The functional and technical description is in [SHADOW-EVALUATOR.md](../SHADOW-EVALUATOR.md); the generated evidence is in `proposal/SHADOW-CATALOG.tsv`, `proposal/SHADOW-REPORT.txt` and `proposal/EVALUATION-V11.txt`.

## 1. What was done

* A shadow evaluator in the inert candidate layer that validates and reads the numeric set and the companion set side by side and reports, for each of the 462 relations of the 153 active exercises, participation, magnitude, resolution, evidence kind, reference, potential, the legacy number and the reason for any difference.
* The synergist alternative, the programmatic need as a separate dimension, three accounting policies for the relations without a magnitude, ten verifiable criteria for a reference, and the evaluation of 134 scenarios in eleven variants.
* Reports are deterministic and were compared byte for byte between two independent processes.

## 2. Decisions

| Id | Decision | Reason |
|---|---|---|
| D-105 | The shadow evaluator is a pure function of a neutral input inside the candidate layer; a fixture in the tests feeds it from existing data; there is no reader of the database, no writer and no reference from any productive namespace | proves the model can be read in parallel without any route to production; a source scan enforces it |
| D-106 | Policy C (historical number kept as an explicit, marked fallback) is the transition for the 11 relations without a magnitude; policy B (exclusion from volume) is the destination, to be adopted only with the recalibration of the deltoid and core targets and an expiry condition for the fallback; policy A is rejected as a final state | C reproduces all 134 plans and exposes the gap (0.72 sets per week marked out of 105.5); B changes 94 plans; A keeps two accounts of the same sets |
| D-107 | A reference is provisional with a stated unit, defining exercises and limitations; it is established only with longitudinal evidence, quality and consistency, protocol comparability, a data-derived uncertainty and demonstrated catalogue applicability; homogeneity and reproducibility may stay partial; no number of trials is required | the status depends on verifiable criteria, not on how many relations can be quantified |
| D-108 | None of the 15 families is established: eight stay provisional and seven not established; every family lacks the estimation of uncertainty, and the seven lack a definition or reference exercises | declared statuses coincide with those the criteria support |
| D-109 | Intrinsic potential and programmatic need are two fields with no combined score; need is read from the plan (what is missing without the exercise); redundancy is reported apart | 467 cells combine High potential with Low need and 215 Medium potential with High need: a single score would hide both |
| D-110 | No target changes; biceps and triceps are the groups most exposed to double counting (66 % and 75 % of their effective sets are credited as secondary); their targets must be recalibrated before any numeric set that moves a value is considered | the credit is an inherited 0.5; a unit change without recalibration alters what a target demands |
| D-111 | The synergist ceiling of P2 stays as the candidate rule; the alternative differs in exactly three relations (triceps in the bench press, biceps in the lat pulldown and in the single-arm dumbbell row) and is proposed for the owner to decide | the ceiling is conservative and revisable, not a physiological fact |
| D-112 | Proposal, not applied: cap a High potential at Medium when the registry evidence of the relation is insufficient (11 of the 47 High cells) | the active rule's reasoning is neither supported nor contradicted by the registry; the confidence and resolution are shown beside every grade |

## 3. Findings that need the owner

* The 94 plans that change under policy B are a visible cost of honouring the unknown; whether to accept it is the owner's call.
* Eleven High potentials rest on relations with insufficient registry evidence.
* Biceps and triceps targets depend on a credit that is inherited, not measured.

## 4. Not done, by design

No change to the active configuration, a coefficient, a priority, a volume target, the manifest schema, storage, Android, the API or the admin panel; no PostgreSQL, publication, sealing, activation or deployment; no merge.

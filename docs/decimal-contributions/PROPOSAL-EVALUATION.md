# Evaluation of the decimal coefficient proposal

Measured with the real generator on the 134 scenarios of the study, against the legacy set. Everything is experimental: nothing is approved, published, sealed or activated, the real catalog coefficients are unchanged, and the variants are not candidates for activation. Reports: `proposal/EVALUATION-ABCDE.txt`, `proposal/SENSITIVITY.txt`, `proposal/candidate/EXPERIMENTAL-SET-V1.json` (each reproduced byte for byte in two independent processes).

## 1. The proposal

See `proposal/COEFFICIENTS-V1.md`. 479 relations of the evidence registry (463 with a legacy value, 16 the catalog does not have). Under the owner's rule (foundation Solid or Reasonable is the minimum, and the legacy value moves only when it lies outside the plausible range) the evidence moves **one** value: `seated-calf-raise` / Calves 1.0 to 0.7. 121 relations keep their legacy value with the evidence supporting its neighbourhood, 217 keep it only because nothing sufficient says otherwise, 133 have a different value on the table that the foundation does not allow, 7 are outside the model. Distribution: 9 Solid (High confidence), 115 Reasonable (Medium), 104 Weak (Low), 251 Insufficient (Very low). 192 relations have no evidence located (absence is not zero).

Of the 93 sources, 15 are known by full or partial text and 75 by abstract only; 13 of those 75 back direct hypertrophy links and are the first to obtain in full (REF-0004 Kubo 2019 backs 32 links, REF-0009 Lanza 2024 backs 22).

## 2. The five variants

| Variant | Definition | Relations that differ from A |
|---|---|---|
| A legacy | set 1 | 0 |
| B conservative | the rule's own proposal | 1 |
| C complete | every reference value of 2026-12-20, including those the foundation does not allow and the new relations | 136 |
| D sufficient only | the reference value only where the foundation is Solid or Reasonable, the rule kept the legacy value and the class is kept | 7 |
| E D with provenance | the values of D (same set hash), with every inherited relation marked provisional | 7 |

E is D plus provenance: the engine reads only values, so the two give the same plans; they differ in what is recorded about each relation. The experimental set is built from D/E.

## 3. Results (134 scenarios)

| Variant | Plans that change | Selection changes | Effective sets/week | Muscles with work | Hamstring-primary exercises/plan | Accessory exercises/plan |
|---|---|---|---|---|---|---|
| A | 0 | 0 | 105.52 | 10.52 | 10.57 | 40.78 |
| B | 0 | 0 | 105.52 | 10.52 | 10.57 | 40.78 |
| C | 128 | 118 | 110.76 | 12.08 | 10.96 | 39.67 |
| D / E | 53 | 4 | 105.30 | 10.52 | 10.69 | 40.90 |

* **B moves nothing because `seated-calf-raise` is in none of the 134 plans.** It is a correct change that this battery cannot see; it is not evidence that the change is irrelevant.
* **D** changes 53 plans (five hamstring curls go from 1.0 to 0.8, the triceps pushdown to 0.9, the seated calf raise to 0.7) and the selection in 4. Re-reading the plans of A with D's coefficients gives 0.57 fewer effective sets per week: this is what a recalculation would say, never what a stored record says.
* **C** changes 128 plans. Of those, 126 depend on V-X: the same values with every relation no list names dropped (what the code before V-X reads) change 109. C starts 79 relations counting (67 from zero to small, 12 new) and stops none; cover rises from 10.52 to 12.08 muscles. That more muscle is covered is a property of the values, not demonstrated hypertrophy. C also changes the number of counted muscles per exercise from 1.80 to 2.32.
* **Hinges and hamstrings:** hinge exercises per plan stay at 8.00 in every variant; the candidates with a full hamstring hinge (3) and those with at least half (6) do not change; the number of superset pairs the selector could use stays at 1432. The 134 scenarios generate no superset pairs, so the effect on supersets is measured at the level of candidates only.
* **Statistics and history:** a recorded workout is read with the configuration it was made under and a block keeps the coefficients it was planned with, so no variant changes a recorded workout or a stored prescription.
* **Unexplained differences: 0.** Differences are attributed to the coefficients (a variant against A with the code of this chain), to V-X (the same variant with and without the relations no list names) and to nothing else.

## 4. Sensitivity to one tenth

273 relations with a positive legacy value, each moved down and up by 0.1 (scale of eleven values kept):

| Effect of a tenth (worst direction) | Sufficient foundation | Below the threshold |
|---|---|---|
| 0 plans | 59 | 90 |
| 1 to 5 | 9 | 33 |
| 6 to 20 | 23 | 24 |
| more than 20 | 19 | 16 |

* **A decimal that matters a great deal:** the most sensitive relations move 40 to 62 plans of 134 (`seated-cable-row`/UpperBack, `dumbbell-shoulder-press`/Deltoids, `chin-ups`/Biceps, `seated-dumbbell-lateral-raise`/Deltoids, `dumbbell-romanian-deadlift`/Hamstrings).
* **Disproportionate:** 16 relations move more than 20 plans of 134 for one tenth although their foundation is below the threshold (for example `seated-cable-row`/UpperBack 1.0, Insufficient, 62 plans). The engine depends on values that have no evidence behind them; this is where better information is worth most.
* **A decimal the evidence cannot resolve:** 16 sufficiently founded relations have a plausible range of 0.3 or wider and their tenth still moves plans.
* **Barely matters:** 149 of 273 relations move no plan in either direction, 129 because no plan of the 134 contains the exercise and 20 although plans contain it.
* By muscle: a tenth on all the relations of a muscle moves from 0 to 108 plans (UpperBack 108, Glutes 104, Triceps up 102, Biceps down 102); abdominals, abductors, adductors, erector spinae, forearms, hip flexors, obliques, rotator cuff and tibialis move none in this battery.
* **No need for a finer scale was found:** no relation requires a value between two tenths. The scale stays at eleven values.

## 5. The experimental set

`proposal/candidate/EXPERIMENTAL-SET-V1.json`: variant D over the catalog, marked **NOT APPROVED** (`approved: false`, `activatable: false`, `sealedInDatabase: false`), parent set 1, 153 exercises, 463 relations, 7 changed relations with their provenance (foundation, evidence type, references, plausible range, reason), the inherited relations counted, the provisional ones listed, the canonical content and its hash (`46e37219…`). Full set validation passes (no V-C issue, no V-C16 disappearance, no role error, every value a tenth, no relation only the set states). No production code knows the file (a test pins it).

It is an experiment for review, not a candidate for activation: it needs the owner's explicit approval of every changed value (an entry in `proposal`'s `approvals.json` bound to the proposal hash), and activating a coefficients change needs the steps of [SHADOW-AND-ROLLBACK.md](SHADOW-AND-ROLLBACK.md).

## 6. What needs the owner

See the list at the end of SHADOW-AND-ROLLBACK.md.

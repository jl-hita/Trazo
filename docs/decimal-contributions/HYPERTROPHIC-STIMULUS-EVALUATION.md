# Evaluation of the stimulus estimates (sixth round)

Status: research, nothing approved. The numbers come from the report [proposal/EVALUATION-V7.txt](proposal/EVALUATION-V7.txt) (report hash `sha256=4557fb57c74500dc8fd551f9db0d4f301db3a20c7e84f09cf3bfcebc1623b2da`), produced by the real plan generator on the 134 scenarios of the battery with experimental sets of values. Reading rules: the generator moves when a value moves, and a change in the plans is **not** by itself an improvement or a worsening; the question each section answers is whether a value is well founded, not whether the plans look different. No variant is approved, published or activated.

## 1. Variants compared

| Variant | Meaning |
|---|---|
| A legacy | The values of the catalogue seed (set hash `1f18485ab8a3b807`) |
| P6 edition 6 | The reference variant of edition 6 (registry version 8) |
| P7 edition 7 | The reference variant of edition 7 (registry version 9): the reviewed proposal of 2026-12-20 applied only where the relation is sufficiently founded |
| P8 conservative | Edition 7's own proposal: no value changes (the evidence cannot tell the legacy value from the reference one) |
| W1 to W3 | What-if: the 16 elbow-flexor relations of the rows at 0.4, 0.6, 0.7 |
| W4, W5 | What-if: the sliding leg curl at 0.8, 0.9 |
| W6, W7 | What-if: the two Romanian deadlifts for the glutes at 0.8, 0.6 |
| W8, W9 | What-if: the six knee-extended calf raises at 0.9, 0.8 |
| W10, W11 | What-if: lat pulldown and V-bar pulldown for the elbow flexors at 0.6, 0.7 |

## 2. Result

| Variant | Relations changed | Plans different (of 134) | Of them only in the selection | Mean effective sets per week | Unexplained plans | Technical failures |
|---|---:|---:|---:|---:|---:|---:|
| A legacy | 0 | 0 | 0 | 105.52 | 0 | 0 |
| P6 edition 6 | 6 | 53 | 4 | 105.30 | 0 | 0 |
| P7 edition 7 | 4 | 12 | 11 | 105.58 | 0 | 0 |
| P8 conservative | 0 | 0 | 0 | 105.52 | 0 | 0 |
| W1 rows 0.4 | 16 | 100 | 58 | 105.99 | 0 | 0 |
| W2 rows 0.6 | 16 | 54 | 40 | 105.84 | 0 | 0 |
| W3 rows 0.7 | 16 | 71 | 48 | 106.03 | 0 | 0 |
| W4 sliding 0.8 | 1 | 53 | 4 | 105.30 | 0 | 0 |
| W5 sliding 0.9 | 1 | 16 | 4 | 105.34 | 0 | 0 |
| W6 RDL glutes 0.8 | 2 | 59 | 5 | 105.53 | 0 | 0 |
| W7 RDL glutes 0.6 | 2 | 61 | 5 | 105.53 | 0 | 0 |
| W8 calves 0.9 | 6 | 12 | 0 | 105.48 | 0 | 0 |
| W9 calves 0.8 | 6 | 14 | 0 | 105.46 | 0 | 0 |
| W10 pulldown 0.6 | 2 | 12 | 11 | 105.58 | 0 | 0 |
| W11 pulldown 0.7 | 2 | 12 | 11 | 105.66 | 0 | 0 |

"Unexplained" counts plans that differ from A although neither contains an exercise the variant touches; it is zero everywhere, and so is the number of scenarios where the relations no catalogue lists change the result. There are no technical errors. The proposal itself (P8) is byte-identical to the legacy set: **edition 7 proposes no change of value.**

## 3. Where the 53 plans of edition 6 came from

The 53 plans that differed in edition 6 are explained by **one relation**: `sliding-leg-curl` for the hamstrings, 1.0 to 0.8 (W4 alone changes the same 53 plans, 4 of them in the selection of exercises). The other five relations edition 6 moved (ball, banded and TRX curls, leg-curl, tricep-pushdown) add no plan difference of their own. The effect on the muscle is small: hamstrings -0.24 effective sets per week per plan in the generator's own plans, -0.57 when the same workouts are re-read, and glutes +0.10, quadriceps -0.08, adductors -0.04 through the plans that change.

What supports the 0.8? Nothing measured: the 0.8 is the value of the reviewed proposal of 2026-12-20, not a number derived from evidence. The only machine-curl trial (Maeo 2021) compared a seated and a prone curl, which differ in hip angle and in the muscle length at which the hamstrings are loaded, and neither is a sliding curl. In edition 7 the relation's link is relabelled Indirect and its foundation falls to Weak, so the relation is no longer sufficiently founded and the reference variant does **not** apply 0.8 to it (P7 moves 12 plans, not 53; the four relations it still moves are leg-curl, tricep-pushdown, lat-pulldown, v-bar-lat-pulldown). The change in P7 is a consequence of the foundation rule, not a new finding about the sliding curl.

## 4. Decomposition by family

| Family | Variants | Plans that change | What it says |
|---|---|---|---|
| Elbow flexors in the 16 rows | W1 0.4, W2 0.6, W3 0.7 | 100, 54, 71 | Moving the row contribution moves the plan in both directions: biceps +0.38 / +0.41 / +0.77 effective sets per plan (in the plans), -0.68 / +0.68 / +1.37 when the workouts of A are re-read. The generator drops or adds curls (hammer-curl 38 to 57 at 0.4; 38 to 35 at 0.7). That 0.5 is at the centre of the plausible interval is why the proposal does not move it. |
| Sliding curl for the hamstrings | W4 0.8, W5 0.9 | 53, 16 | Explained above. |
| Romanian deadlift for the glutes | W6 0.8, W7 0.6 | 59, 61 | Glutes -0.37 and -0.77 effective sets per plan; re-read -0.70 and -1.40. A change of this relation moves the glute and hamstring volume of many plans because it is a staple, and that is a reason to keep it **provisional**, not to approve a change: nothing measures the magnitude. |
| Knee-extended calf raises | W8 0.9, W9 0.8 | 12, 14 | Calves -0.03 and -0.06 per plan, -0.09 and -0.17 re-read. No selection changes. The calf is a small share of plans. |
| Lat pulldown and V-bar pulldown | W10 0.6, W11 0.7 | 12, 12 | Biceps +0.02 and +0.09 per plan; the only exercise that changes is hammer-curl (38 to 37). The pulldown is the family whose upward revision the data most invite; a revision is still not justified (two trials, untrained). |

## 5. Does the change improve the representation of the stimulus or only move the output?

* **Neither the rows nor the sliding curl were changed**, so edition 7 does not alter the representation. What the round changed is the **traceability**: 18 relations moved their foundation (14 up: twelve rows and two pulldowns; 4 down: the closed-chain curls, by relabelling the link; listed in the registry), and the reference variant now moves 4 relations instead of 6.
* The what-ifs show the **sensitivity** of the generator, not what is true. The plans of the rows what-if at 0.4 hold more curls, at 0.7 fewer: that a plan changes when a contribution changes says that the number is used, not that it is right.
* The count of different exercises per plan is nearly constant (17.65 to 17.99). A larger number is not offered as an improvement.
* A plan is not evidence. More cover or volume is not demonstrated hypertrophy.

## 6. Limits

A simulation of the selector and of the counting on synthetic scenarios; the aggregate numbers say how much the generator moves, not whether a variant is better; the evidence is mostly in untrained people over 8 to 12 weeks. History: a workout is read with the configuration it was made under and a block keeps the coefficients it was planned with, so none of these variants changes a recorded workout. Reproducibility: the report is produced twice in independent processes and compared byte for byte (see the test `TheSeventhEditionEvaluationIsDeterministic…`), and the set hashes are in the last lines of the report; the legacy hash is the same in the editions 5, 6 and 7 reports.

# Evaluation of the estimates, seventh round

Status: research, nothing approved. Numbers from [proposal/EVALUATION-V8.txt](proposal/EVALUATION-V8.txt) (`sha256=8ac71b92a2dd05b131d193180423a44930cbecd2ddb3494445ad7ae58eeda70a`; set hash of the legacy set `1f18485ab8a3b807`) and [proposal/SENSITIVITY-V1.txt](proposal/SENSITIVITY-V1.txt), produced by the real generator on the 134 scenarios. The evaluation of the sixth round ([HYPERTROPHIC-STIMULUS-EVALUATION.md](HYPERTROPHIC-STIMULUS-EVALUATION.md)) is kept. A change in the plans is not an improvement in itself.

## 1. Variants

A legacy; P7 and P8 the reference-sufficient variants of editions 7 and 8; P9 the conservative alternative (the rule's own proposal of edition 8). W1 and W2 pulldowns at 0.6 and 0.7; W3 the eight vertical pulls at 0.6; W4 the 16 rows and the two pulldowns at 0.6; W5 the rows and the eight vertical pulls at 0.6; W6 the rows at 0.4; W7 and W8 the 11 adductor relations of squats and leg presses at 0.7 and 1.0. The W variants are experiments, never candidates.

| Variant | Relations changed | Plans different (of 134) | Only in the selection | Effective sets/week | Unexplained | Failures |
|---|---:|---:|---:|---:|---:|---:|
| A legacy | 0 | 0 | 0 | 105.52 | 0 | 0 |
| P7 edition 7 | 4 | 12 | 11 | 105.58 | 0 | 0 |
| P8 edition 8 | 4 | 12 | 11 | 105.58 | 0 | 0 |
| P9 conservative | 0 | 0 | 0 | 105.52 | 0 | 0 |
| W1 pulldown 0.6 | 2 | 12 | 11 | 105.58 | 0 | 0 |
| W2 pulldown 0.7 | 2 | 12 | 11 | 105.66 | 0 | 0 |
| W3 vertical 0.6 | 8 | 34 | 30 | 105.69 | 0 | 0 |
| W4 pulls 0.6 | 18 | 54 | 40 | 105.90 | 0 | 0 |
| W5 all pulls 0.6 | 24 | 54 | 40 | 106.08 | 0 | 0 |
| W6 rows 0.4 | 16 | 100 | 58 | 105.99 | 0 | 0 |
| W7 adductors 0.7 | 11 | 0 | 0 | 107.02 | 0 | 0 |
| W8 adductors 1.0 | 11 | 1 | 0 | 109.25 | 0 | 0 |

"Only in the selection" counts plans that differ in the choice of exercises and not only in sets. Edition 8 is identical to edition 7 (no relation's record changed, no plan differs between P7 and P8); the conservative alternative equals the legacy set (same hash).

## 2. What each family does

* **Pulldowns (W1, W2).** 12 plans differ at either value; the only exercise that changes is `hammer-curl` (38 to 37 plans); the biceps move +0.02 and +0.09 effective sets per week per plan. The values 0.6 and 0.7 give nearly the same plans: the generator cannot tell them apart, which matches the evidence's inability to tell them apart.
* **Vertical pulls (W3).** 34 plans, 30 of them only in sets; biceps +0.16. Extending the pulldown value to pull-ups changes about three times as many plans as the pulldowns alone and rests on no trial.
* **Rows and pulldowns together (W4, W5).** 54 plans, 40 in the selection; biceps +0.47 and +0.70. Adding the vertical pulls to the rows adds no plan (the same 54), only volume.
* **Rows at 0.4 (W6).** The other direction: 100 plans, 40 with a different selection (dumbbell-curl enters 21 plans, hammer-curl 19). The generator reacts strongly to the rows; this is a reason to keep the value provisional, and says nothing about its truth.
* **Adductors (W7, W8).** **No plan changes** (0 and 1), because the generator does not choose exercises for the adductors; what changes is the **accounting**: +1.49 and +3.73 effective adductor sets per week per plan. Here the change would improve the *representation* of the volume without altering any decision, which is the opposite of the pulldowns. It is not applied: the evidence (adductors grow about as much as the quadriceps) supports "notable", not a ratio.

## 3. Biceps exercises

Across the pulling variants, the exercises that enter or leave the plans are only curls: `hammer-curl` leaves one plan when the pulling coefficients rise, and `dumbbell-curl` and `hammer-curl` enter 21 and 19 plans when the rows fall to 0.4. The weekly biceps volume moves by up to +0.70 sets with the largest family change. Plan diversity (mean distinct exercises per plan) stays at 17.7 and is not offered as a measure of quality.

## 4. Sensitivity of single relations

The one-tenth scan over the 102 relations with a sufficient foundation (135 variants) shows that 70 move no plan and 15 move thirty or more; the most sensitive are in the deltoids, rows, Romanian deadlift, chest and presses (see [research/SCALE-DIAGNOSTIC.md](research/SCALE-DIAGNOSTIC.md)). It is a map of where evidence is most valuable, **not** a reason to move a value.

## 5. Does the change improve the representation of the stimulus?

Edition 8 changes no number, so it cannot. What this round changes is how much is known about each number: Gentil 2013 and 2015 are no longer counted as two trials, the pulldown and the adductor relations carry the observation that decides what a future review should look at, and the classification no longer mixes the percentage with the role. The what-ifs show that the pulling family moves the generator by volume rather than by selection (one plan changes its exercises), whereas the rows below 0.5 and the adductors show the two ways a coefficient can matter: through the choice of exercises, or only through the accounting.

## 6. Limits and reproducibility

A simulation on synthetic scenarios; more volume is not demonstrated hypertrophy; no variant is approved; a recorded workout keeps the configuration it was made with. The evaluation and the scan are produced twice in independent processes and compared byte for byte; the set hashes and the report hash are in the last lines of the reports.

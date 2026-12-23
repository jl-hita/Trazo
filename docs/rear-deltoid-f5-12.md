# F5.12 - Direct work for the rear of the shoulder

Status: research and an inert, measured selection rule. Nothing here is published, activated or deployed. The pullover (`dumbbell-pullover`) stays inactive.

## 1. In plain words

A training block repeats exercises less than the one before it on purpose (accessories are renewed). For the rear of the shoulder this has a side effect: the exercise that trained it in one block is pushed down the list in the next, and in the plans where the week has room for only one shoulder isolation, or only one free slot, another exercise takes its place. The result is a pair of consecutive blocks in which the second one has no direct work for the rear of the shoulder (it still has the indirect work of rows and pulls, which is not the same thing).

The 2026-12-22 study (D-35) found 8 such pairs in the reference grid with the current catalog and 20 when the pullover was selectable, against an accepted ceiling of 8 (INC-112). This phase finds out why, tests a correction, and decides about the pullover.

## 2. The cases (reference grid: 2 materials x 3 goals x levels x 3-5 days x 3 seeds, two consecutive blocks)

Direct work means work the catalog classes as Direct for the muscle function; a row or a pulldown is Partial and is never counted as direct.

### 2.1 The 8 pairs of the current catalog (all in the gym)

| Pairs | What the generator did | Cause |
|---|---|---|
| Hypertrophy, beginner, 4 days, seeds 3/11/29 | Block 1 has `face-pull` in its last session. Block 2 puts a lateral raise and `incline-bench-y-raise` there. | One shoulder slot per week; the renewal pushes `face-pull` down and the side of the shoulder, which had no direct work in block 1, takes the slot. The parts alternate between blocks. |
| Strength, intermediate, 4 days, seed 29; general fitness beginner 3 and 4 days, intermediate 4 days, advanced 4 days, seed 29 | Same alternation (`face-pull` in block 1, `seated-dumbbell-lateral-raise` in block 2). | Same. |

Equivalent alternatives exist in the gym (`machine-reverse-fly`, `cable-reverse-fly`, `dumbbell-reverse-fly`), so this is not a lack of exercises: they are eligible but never reach the top of the slot. Why they do not (most likely the deficit filter, since the deltoid group is already at target) was not checked with a trace and is stated as an inference.

These 8 are the ones INC-112 reviewed and accepted as the only admitted direct loss: the alternation gives each part direct work in one of the two blocks and never leaves the side of the shoulder without it.

### 2.2 The 12 additional pairs with the pullover (all at home: dumbbell, bench, pull-up bar, band)

Strength and general fitness, intermediate and advanced, 3 days, seeds 3/11/29.

Without the pullover, block 2 of those plans has `dumbbell-reverse-fly` (direct rear work) in the slot that the pullover now takes (a lat isolation slot of the home plan). The only direct rear exercise left is `band-pull-apart` in block 1, which the renewal then pushes below a lateral raise and `incline-bench-y-raise` in block 2. Cause: **the pullover fills a slot that was carrying rear work, and the renewal removes the remaining one.** The pullover is not the root cause: it exposes that the rear of the shoulder has no requirement of its own, it only appears when a slot happens to be free.

## 3. Alternatives for the rear of the shoulder

| Exercise (in the catalog unless noted) | Class | Reason (biomechanical reasoning; no new trial was consulted) |
|---|---|---|
| `dumbbell-reverse-fly`, `cable-reverse-fly`, `machine-reverse-fly` | Equivalent among themselves for the function | Horizontal abduction of the shoulder with the arm out, the position the rear fibres of the deltoid work in. Dumbbell version has a resistance curve that falls at the end; cable and machine keep tension. |
| `face-pull` | Functional | Rear deltoid plus external rotation and scapular retraction; less pure than a reverse fly. |
| `band-pull-apart` | Functional | Same movement as a reverse fly with a band: resistance rises with range, little load progression. |
| Rows (`chest-supported-db-row`, `single-arm-db-row`, ...) | Complementary (Partial) | The rear deltoid works but the lats and back set the load; never counted as direct. |
| Prone or supported reverse fly on a bench (not in the catalog) | Equivalent to `dumbbell-reverse-fly` | A support instead of a hinged torso. Not added: no incompatibility with the current catalog was shown and the model cannot tell it apart from the existing one. |
| `dumbbell-pullover` | Not valid | Not a rear deltoid exercise. |

## 4. Biomechanical attributes (trunk posture, shoulder position, back support, ...)

Decision: **none is implemented in F5.12.** The cause of the losses is a selection rule, not an exercise the model confuses with another; no consumer of a new attribute was demonstrated for this problem, and the project rule is not to add attributes without a consumer. The minimal design, for when one exists (INC-130 keeps it open), is: one categorical value per attribute (supported / unsupported trunk; shoulder position at the point of the greatest load), `unknown` as an explicit value that never counts as zero, no effect on coefficients or on priority, and a validator that rejects values outside the list. Existing exercises keep `unknown`.

## 5. The rule that was evaluated

`KeepsDirectRearWork` (in the generation request and in `MesocycleGenerator.Generate`, `false` by default; nothing in production sets it):

> At the renewal of accessories, an exercise that gives direct work to the rear of the shoulder is not pushed down for having been used by the previous block, **provided that the week already has direct work for the side of the shoulder** (this session or an earlier one).

The proviso matters. A first version without it kept the rear exercise in the single shoulder slot and took the lateral raise away in 5 gym pairs; the side of the shoulder has no other direct work and INC-112 never admitted losing it. With the proviso the rule changes nothing where the slot is shared (the 8 admitted pairs stay) and acts only where the week already covers the side.

The fingerprint of a request hashes the flag only when it is true, so no existing fingerprint changes.

A second rule (a weekly requirement that gives the last session's first accessory to the rear when the week has none) was tried and produced exactly the same results as the first one; it was removed because it had no demonstrable effect.

## 6. Results

Reports, deterministic (two separate processes, same SHA-256):

* `evaluacion-cuatro-configuraciones.txt`: 42f9dcf2c16cae402a6f5b2ea95a4ac5957c0994d984a885648646b6101e09d4
* `evaluacion-bateria-cuatro-bloques.txt`: 3ae3a461b3f329adaf8badac6dfc94c685aabe9ceaa08c4a1b61d850b0b15337

(SHA-256 of the report text as written on Windows; the test compares two runs of the same process, it does not pin the hashes, because line endings differ between platforms.)

### 6.1 Reference grid (108 pairs, two consecutive blocks)

| Configuration | Pairs losing all direct rear work | Ceiling |
|---|---|---|
| 1 Current catalog | 8 | 8 |
| 2 Pullover selectable, no correction | 20 | exceeded |
| 3 Rule, no pullover | 8 | 8 |
| 4 Rule, pullover selectable (experimental) | 8 | 8 |

Configuration 3 changes the second block in 6 to 9 of the 18 gym pairs of each goal but never the number of losses; at home it changes nothing. Configuration 4 removes the 12 additional pairs.

### 6.2 What configuration 4 still does wrong

In 6 pairs (home strength, intermediate and advanced, 4 days, 3 seeds) the pullover takes the slot of `dumbbell-reverse-fly`: the plan goes from direct to no direct rear work in block 2 against the current catalog. It is not counted by the ceiling (block 1 has none either) but it is exactly "direct work replaced by indirect work". Home strength falls from 1.67 to 1.00 direct rear sets a week on average.

### 6.3 The F5.9 battery, four chained blocks (134 scenarios, 402 steps)

| Configuration | Steps losing rear | Steps losing the side | Blocks that differ from 1 |
|---|---|---|---|
| 1 | 6 | 10 | 0 |
| 2 | 6 | 10 | 216 |
| 3 | 6 | 6 | 70 |
| 4 | 6 | 6 | 238 |

The rule neither adds nor removes rear losses in the battery and removes 4 losses of the side of the shoulder (it frees the shoulder part that was being alternated). The pullover changes 216 of 536 blocks, so it is a broad change of selection, not a local one. The battery walks use the generator without the hierarchical rule's steering (the A walk of F5.9); the steered variants were not re-run with the flag.

## 7. Decision on the pullover

It stays inactive. The ceiling of 8 is met with the rule (8) but the other acceptance conditions are not: it replaces direct rear work with indirect work in 6 home pairs, and it changes 216 blocks of the battery. What is missing before it can be reconsidered: a way for the rear of the shoulder to be a requirement of its own (so that a lat isolation cannot take its only slot), evaluated again against the same grid, plus the owner's decision on whether to switch on `KeepsDirectRearWork` for real plans. Neither is done here.

## 8. Limits

* Two block pairs of the reference grid and the battery are the only populations measured; real users have other histories.
* The cause "the deficit filter hides the reverse fly" is inferred, not traced.
* The sensitivity of the proviso (side of the shoulder covered) was checked against its absence only; other thresholds were not explored.
* No literature search was made in this phase; the classification in section 3 is reasoning, not evidence.
* The translations of the two exercises added in D-35 still await native review.

## 9. Maintenance

* The rule is switched on only by passing `keepsDirectRearWork: true`; to change the default, change the caller and re-measure with `RearDiagnosisTests`.
* If the catalog gains a rear exercise, run `RearDiagnosisTests`; the counts it pins (8, 20, 8, 8) are expected to move and the new numbers must be justified in this document.
* A new biomechanical attribute needs a consumer, an explicit `unknown` and a validator before it enters the seed.
